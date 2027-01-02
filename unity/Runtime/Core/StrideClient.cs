using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Dse.Stride
{
    // No Unity APIs on the network thread. A client owns exactly one reconnect loop.
    internal sealed class StrideClient : IDisposable
    {
        private const int MaxMessageBytes = 8192;
        private const int MaxClockBytes = 16;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly StrideStream stream = new StrideStream();
        private readonly CancellationTokenSource shutdown = new CancellationTokenSource();
        private readonly Uri endpoint;
        private readonly bool syncClock;
        private volatile string error;
        private int disposed;
        internal string LastError => error;
        internal Task Completion { get; }

        internal StrideClient(int port, bool syncClock = false)
        {
            if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port));
            this.syncClock = syncClock;
            endpoint = new Uri($"ws://127.0.0.1:{port}/ws" + (syncClock ? "?clock=1" : ""));
            Completion = Task.Run(() => RunAsync(shutdown.Token));
        }

        internal StrideReading Read(StrideInputSettings settings) =>
            Volatile.Read(ref disposed) != 0 ? default : stream.Read(settings, StrideStream.Now, StrideStream.Ticks);

        private async Task RunAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
                try
                {
                    using var socket = new ClientWebSocket();
                    using var stop = lifetime.Token.Register(socket.Abort);
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        timeout.CancelAfter(3000);
                        await socket.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
                        if (syncClock)
                        {
                            // Expiry also interrupts a silent or partially read socket. A new connection
                            // orders the clock reply before the snapshot and discards any queued motion.
                            lifetime.CancelAfter(StrideStream.ClockLifetimeMs);
                            await SyncClock(socket, timeout.Token).ConfigureAwait(false);
                        }
                        else stream.Reset(true);
                    }

                    error = null;
                    await ReceiveAsync(socket, lifetime.Token).ConfigureAwait(false);
                }
                catch (Exception) when (lifetime.IsCancellationRequested) { continue; }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                finally { stream.Reset(false); }

                if (lifetime.IsCancellationRequested) continue;
                try { await Task.Delay(750, token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task SyncClock(ClientWebSocket socket, CancellationToken token)
        {
            var request = new ArraySegment<byte>(Encoding.ASCII.GetBytes("clock"));
            long startTicks = StrideStream.Ticks;
            await socket.SendAsync(request, WebSocketMessageType.Text, true, token).ConfigureAwait(false);
            long time = await ReadClockReplyAsync(socket, token).ConfigureAwait(false);
            if (StrideStream.Ticks - startTicks > Stopwatch.Frequency / 10)
                throw new IOException("Clock response exceeded 100 ms. Retrying.");
            stream.Reset(true, time, startTicks);
        }

        internal static async Task<long> ReadClockReplyAsync(WebSocket socket, CancellationToken token)
        {
            var reply = await ReadTextAsync(socket, new byte[MaxClockBytes + 1], token).ConfigureAwait(false);
            if (!long.TryParse(reply, NumberStyles.None, CultureInfo.InvariantCulture, out long time) || time <= 0)
                throw new InvalidDataException("Expected relay time. Update the Stride server.");
            return time;
        }

        // Reserve one byte beyond the limit so a final empty fragment is legal at exactly the limit.
        private static async Task<string> ReadTextAsync(WebSocket socket, byte[] bytes, CancellationToken token)
        {
            int offset = 0;
            WebSocketReceiveResult part;
            do
            {
                part = await socket.ReceiveAsync(
                    new ArraySegment<byte>(bytes, offset, bytes.Length - offset), token).ConfigureAwait(false);
                if (part.MessageType == WebSocketMessageType.Close) return null;
                if (part.MessageType != WebSocketMessageType.Text)
                    throw new InvalidDataException("Expected a Stride text packet.");
                offset += part.Count;
                if (offset >= bytes.Length) throw new InvalidDataException("Stride packet too large.");
            } while (!part.EndOfMessage);
            return Utf8.GetString(bytes, 0, offset);
        }

        private async Task ReceiveAsync(ClientWebSocket socket, CancellationToken token)
        {
            var bytes = new byte[MaxMessageBytes + 1];
            while (!token.IsCancellationRequested)
            {
                var json = await ReadTextAsync(socket, bytes, token).ConfigureAwait(false);
                if (json == null) return;
                stream.Receive(json, StrideStream.Now, StrideStream.Ticks);
                if (syncClock && stream.ClockFault)
                    throw new IOException("Relay clock out of sync. Stopping and resynchronizing.");
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            shutdown.Cancel();
            stream.Reset(false);
            _ = Completion.ContinueWith(_ => shutdown.Dispose(), CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }
}
