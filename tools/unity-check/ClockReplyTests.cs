using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Dse.Stride.Tests
{
    public class ClockReplyTests
    {
        // Use the framework's actual WebSocket framing, independent of TCP packet boundaries.
        private static async Task<long> Reply(string first, string last, WebSocketMessageType type = WebSocketMessageType.Text)
        {
            using var bytes = new MemoryStream();
            using var server = WebSocket.CreateFromStream(bytes, true, null, Timeout.InfiniteTimeSpan);
            await server.SendAsync(new ArraySegment<byte>(Encoding.ASCII.GetBytes(first)), type, false, CancellationToken.None);
            await server.SendAsync(new ArraySegment<byte>(Encoding.ASCII.GetBytes(last)), type, true, CancellationToken.None);
            bytes.Position = 0;
            using var client = WebSocket.CreateFromStream(bytes, false, null, Timeout.InfiniteTimeSpan);
            return await StrideClient.ReadClockReplyAsync(client, CancellationToken.None);
        }

        [Test]
        public async Task FragmentedClockIsParsedOnlyAfterTheFinalFragment()
        {
            Assert.AreEqual(123456789, await Reply("1234", "56789"));
            Assert.AreEqual(1234567890123456L, await Reply("1234567890123456", ""));
        }

        [Test]
        public void RejectsOversizedBinaryAndInvalidReplies()
        {
            Assert.ThrowsAsync<InvalidDataException>(() => Reply("1234567890123456", "7"));
            Assert.ThrowsAsync<InvalidDataException>(() => Reply("12", "34", WebSocketMessageType.Binary));
            Assert.ThrowsAsync<InvalidDataException>(() => Reply("123", "x"));
            Assert.ThrowsAsync<InvalidDataException>(() => Reply("0", "0"));
        }
    }
}
