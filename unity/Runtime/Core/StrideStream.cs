using System;
using System.Diagnostics;

namespace Dse.Stride
{
    public enum StrideStatus
    {
        Disconnected, Waiting, InvalidPacket, OutOfOrder, Stale, Offline, Idle, Paused, Lost,
        PlaybackBlocked, PersonMismatch, ProvisionalBlocked, HeldBlocked, Walking
    }

    [Serializable]
    public sealed class StrideInputSettings
    {
        public int TimeoutMilliseconds = 200;
        public bool AllowPlayback;
        public bool AllowProvisional = true;
        public bool AllowHeld = true;
        public int RequiredPerson;
    }

    /// <summary>Use Speed for control, Frame only for diagnostics. Non-walking states always return zero.</summary>
    public readonly struct StrideReading
    {
        public readonly StrideStatus Status;
        public readonly StrideFrame Frame;
        public readonly long AgeMilliseconds;
        public float Speed => Status == StrideStatus.Walking ? Frame.Speed : 0;
        public bool Connected => Status != StrideStatus.Disconnected;

        internal StrideReading(StrideStatus status, StrideFrame frame = default, long age = 0)
        {
            Status = status;
            Frame = frame;
            AgeMilliseconds = age;
        }
    }

    // A single slot shared by the socket and the render thread. Never drain a queue of old steps.
    internal sealed class StrideStream
    {
        private readonly object gate = new object();
        private StrideStatus state;
        private StrideFrame latest;
        private long lastSequence, receivedAt, ageOnReceipt;
        private long measuredAt, measuredTicks;
        private long relayTime, connectTicks;
        private bool snapshot;
        internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        internal static long Ticks => Stopwatch.GetTimestamp();

        internal void Reset(bool connected, long relayTime = 0, long connectTicks = 0)
        {
            lock (gate)
            {
                lastSequence = 0;
                latest = default;
                snapshot = true;
                this.relayTime = relayTime;
                this.connectTicks = connectTicks;
                state = connected ? StrideStatus.Waiting : StrideStatus.Disconnected;
            }
        }

        // Count the entire handshake towards frame age. A delayed greeting cannot extend the timeout.
        private long RelayNow(long localTime, long ticks) => relayTime == 0 ? localTime :
            relayTime + (long)((ticks - connectTicks) * (1000.0 / Stopwatch.Frequency));

        internal void Receive(string json, long now, long ticks)
        {
            bool valid = StrideFrame.TryParse(json, out var frame);
            lock (gate)
            {
                bool initial = snapshot;
                var previous = latest;
                bool wasWalking = state == StrideStatus.Walking;
                snapshot = false;
                latest = default;
                if (!valid) { state = StrideStatus.InvalidPacket; return; }
                if (frame.Sequence <= lastSequence) { state = StrideStatus.OutOfOrder; return; }
                lastSequence = frame.Sequence;
                latest = frame;
                receivedAt = ticks;
                now = RelayNow(now, ticks);
                ageOnReceipt = now - frame.SentAt;
                // /ws sends its cached snapshot first, even if the camera has since stopped.
                state = initial && frame.State == "walking" ? StrideStatus.Waiting : Evaluate(frame);
                if (state != StrideStatus.Walking) return;
                if (ageOnReceipt < -50 || frame.SentAt < previous.SentAt)
                    state = StrideStatus.Stale;
                else if (!frame.Held)
                {
                    measuredAt = frame.SentAt;
                    measuredTicks = ticks;
                }
                // A hold may continue a measured step. It cannot start one or switch tracks.
                else if (!wasWalking || previous.Provisional || frame.Provisional ||
                         previous.Person != frame.Person || previous.Source != frame.Source ||
                         previous.Speed != frame.Speed || previous.Sequence + 1 != frame.Sequence)
                    state = StrideStatus.HeldBlocked;
            }
        }

        private static StrideStatus Evaluate(StrideFrame frame)
        {
            switch (frame.State)
            {
                case "walking": return StrideStatus.Walking;
                case "idle": return StrideStatus.Idle;
                case "lost": return StrideStatus.Lost;
                case "paused": return StrideStatus.Paused;
                default: return StrideStatus.Offline;
            }
        }

        internal StrideReading Read(StrideInputSettings settings, long now, long ticks)
        {
            lock (gate)
            {
                if (latest.Sequence == 0) return new StrideReading(state);
                now = RelayNow(now, ticks);
                long elapsed = (long)((ticks - receivedAt) * (1000.0 / Stopwatch.Frequency));
                // Either clock may jump while the application is suspended. Never extend the timeout.
                long age = Math.Max(now - latest.SentAt, Math.Max(0, ageOnReceipt) + elapsed);
                StrideStatus status = state;
                if (state == StrideStatus.Walking)
                {
                    int timeout = Math.Max(50, Math.Min(500, settings.TimeoutMilliseconds));
                    if (age >= timeout || now < latest.SentAt - 50)
                        status = state = StrideStatus.Stale;
                    else if (!settings.AllowPlayback && latest.Source != "camera")
                        status = StrideStatus.PlaybackBlocked;
                    else if (settings.RequiredPerson != 0 && settings.RequiredPerson != latest.Person)
                        status = StrideStatus.PersonMismatch;
                    else if (!settings.AllowProvisional && latest.Provisional)
                        status = StrideStatus.ProvisionalBlocked;
                    else if (latest.Held)
                    {
                        // Camera holds last at most 260 ms. Allow one frame of transport jitter.
                        if (now - measuredAt >= 300 || (ticks - measuredTicks) * 1000.0 / Stopwatch.Frequency >= 300)
                            status = state = StrideStatus.Stale;
                        else if (!settings.AllowHeld) status = StrideStatus.HeldBlocked;
                    }
                }
                return new StrideReading(status, latest, age);
            }
        }
    }
}
