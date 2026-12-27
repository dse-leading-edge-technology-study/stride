using System;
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
        private readonly StrideStream stream = new StrideStream();
        private readonly CancellationTokenSource shutdown = new CancellationTokenSource();
        private readonly Uri endpoint;
        private volatile string error;
        private int disposed;
        internal string LastError => error;
        internal Task Completion { get; }

        internal StrideClient(int port)
        {
            if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port));
            endpoint = new Uri($"ws://127.0.0.1:{port}/ws");
            Completion = Task.Run(() => RunAsync(shutdown.Token));
        }

        internal StrideReading Read(StrideInputSettings settings) =>
            Volatile.Read(ref disposed) != 0 ? default : stream.Read(settings, StrideStream.Now, StrideStream.Ticks);

        private async Task RunAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using var socket = new ClientWebSocket();
                    using var stop = token.Register(socket.Abort);
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        timeout.CancelAfter(3000);
                        await socket.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
                    }

                    error = null;
                    stream.Reset(true);
                    await ReceiveAsync(socket, token).ConfigureAwait(false);
                }
                catch (Exception ex) when (!token.IsCancellationRequested)
                {
                    error = ex.Message;
                }
                catch (Exception) when (token.IsCancellationRequested) { return; }
                finally { stream.Reset(false); }

                try { await Task.Delay(750, token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task ReceiveAsync(ClientWebSocket socket, CancellationToken token)
        {
            var bytes = new byte[MaxMessageBytes];
            var utf8 = new UTF8Encoding(false, true);
            while (!token.IsCancellationRequested)
            {
                int offset = 0;
                WebSocketReceiveResult part;
                do
                {
                    if (offset == bytes.Length) throw new InvalidDataException("Stride packet too large.");
                    part = await socket.ReceiveAsync(
                        new ArraySegment<byte>(bytes, offset, bytes.Length - offset), token).ConfigureAwait(false);
                    if (part.MessageType == WebSocketMessageType.Close) return;
                    if (part.MessageType != WebSocketMessageType.Text)
                        throw new InvalidDataException("Expected a Stride text packet.");
                    offset += part.Count;
                } while (!part.EndOfMessage);

                stream.Receive(utf8.GetString(bytes, 0, offset), StrideStream.Now, StrideStream.Ticks);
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
