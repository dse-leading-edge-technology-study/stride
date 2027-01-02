using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using NUnit.Framework;

namespace Dse.Stride.Tests
{
    // The test uses server.js as shipped, on an isolated loopback port. No camera is required.
    public class RelayTests
    {
        private Process server;
        private int port;
        private StrideClient receiver;
        private readonly StrideInputSettings settings = new StrideInputSettings();
        private const string Walking = "{\"state\":\"walking\",\"person\":1,\"speed\":1.6,\"cadence\":120,\"source\":\"camera\"}";

        private void StartServer()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "server.js"))) root = root.Parent;
            Assert.IsNotNull(root, "Run in the Stride repository after npm ci.");
            var start = new ProcessStartInfo("node", "server.js")
            {
                UseShellExecute = false,
                WorkingDirectory = root.FullName,
                RedirectStandardOutput = true
            };
            start.EnvironmentVariables["PORT"] = port.ToString();
            server = Process.Start(start);
            var ready = server.StandardOutput.ReadLineAsync();
            Assert.IsTrue(ready.Wait(5000) && ready.Result != null, "Stride relay failed to start.");
        }

        private void StopServer()
        {
            if (server == null) return;
            if (!server.HasExited) server.Kill();
            server.WaitForExit(3000);
            server.Dispose();
            server = null;
        }

        private ClientWebSocket Publish()
        {
            var publisher = new ClientWebSocket();
            using var deadline = new CancellationTokenSource(3000);
            publisher.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/publish"), deadline.Token)
                .GetAwaiter().GetResult();
            return publisher;
        }

        private static void Send(ClientWebSocket publisher, string data = Walking)
        {
            using var deadline = new CancellationTokenSource(3000);
            publisher.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(data)),
                WebSocketMessageType.Text, true, deadline.Token).GetAwaiter().GetResult();
        }

        private StrideReading Expect(StrideStatus status, int limit = 3000)
        {
            var watch = Stopwatch.StartNew();
            StrideReading current;
            do
            {
                current = receiver.Read(settings);
                if (current.Status == status) return current;
                Thread.Sleep(2);
            } while (watch.ElapsedMilliseconds < limit);
            Assert.Fail($"Expected {status}, received {current.Status}. {receiver.LastError}");
            return default;
        }

        [SetUp]
        public void Connect()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            StartServer();
            receiver = new StrideClient(port);
            Expect(StrideStatus.Offline);
        }

        [TearDown]
        public void Cleanup()
        {
            receiver?.Dispose();
            StopServer();
            if (receiver != null) Assert.IsTrue(receiver.Completion.Wait(2000));
        }

        [Test]
        public void CameraStartsAndStopsWithTheRealRelay()
        {
            using var sender = Publish();
            Send(sender, Walking.Replace("camera", "demo"));
            Assert.Zero(Expect(StrideStatus.PlaybackBlocked).Speed);
            Send(sender);
            Assert.AreEqual(1.6f, Expect(StrideStatus.Walking).Speed);
            Send(sender, Walking.Replace("walking", "idle"));
            Assert.Zero(Expect(StrideStatus.Idle).Speed);
            Send(sender);
            Expect(StrideStatus.Walking);
            Send(sender, Walking.Replace("walking", "lost"));
            Assert.Zero(Expect(StrideStatus.Lost).Speed);
            Send(sender);
            Expect(StrideStatus.Walking);
            sender.Abort();
            Assert.Zero(Expect(StrideStatus.Offline).Speed);
        }

        [Test]
        public void HeadsetClockHandshakeKeepsTheCachedSnapshotBlocked()
        {
            using var sender = Publish();
            Send(sender);
            Expect(StrideStatus.Walking);
            receiver.Dispose();
            Assert.IsTrue(receiver.Completion.Wait(2000));
            receiver = new StrideClient(port, syncClock: true);
            Assert.IsTrue(SpinWait.SpinUntil(() => receiver.Read(settings).Frame.Sequence > 0, 3000));
            var cached = receiver.Read(settings);
            Assert.Greater(cached.Frame.MonoMs, 0L);
            Assert.Zero(cached.Speed);
            Send(sender);
            Assert.AreEqual(1.6f, Expect(StrideStatus.Walking).Speed);
            Send(sender, Walking.Replace("walking", "idle"));
            Assert.Zero(Expect(StrideStatus.Idle).Speed);
        }

        [Test]
        public void SilenceTimesOutBeforeRelayAndServerRestartResetsSequence()
        {
            using (var sender = Publish())
            {
                Send(sender);
                var start = Expect(StrideStatus.Walking);
                var stale = Expect(StrideStatus.Stale);
                Assert.Zero(stale.Speed);
                Assert.GreaterOrEqual(stale.AgeMilliseconds, settings.TimeoutMilliseconds);
                Assert.AreEqual(start.Frame.Sequence, stale.Frame.Sequence);
                Assert.Zero(Expect(StrideStatus.Offline).Speed);
                Send(sender);
                Expect(StrideStatus.Walking);
                StopServer();
                Assert.Zero(Expect(StrideStatus.Disconnected).Speed);
            }

            StartServer();
            Assert.AreEqual(1, Expect(StrideStatus.Offline).Frame.Sequence);
            using var next = Publish();
            Send(next);
            Assert.AreEqual(1.6f, Expect(StrideStatus.Walking).Speed);
            receiver.Dispose();
            Assert.Zero(receiver.Read(settings).Speed);
        }
    }
}
