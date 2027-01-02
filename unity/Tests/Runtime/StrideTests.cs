using System.Diagnostics;
using NUnit.Framework;

namespace Dse.Stride.Tests
{
    public class StrideTests
    {
        private const long Epoch = 1798189479582;
        private const long RelayStart = 4000;
        private StrideStream stream;
        private StrideInputSettings settings;

        private const string Sample = "{\"state\":\"walking\",\"speed\":1.4,\"cadence\":120,\"person\":1," +
            "\"source\":\"camera\",\"time\":3.416,\"provisional\":false,\"held\":false,\"seq\":2,\"sentAt\":1798189479582}";
        private const string Offline = "{\"state\":\"offline\",\"speed\":0,\"cadence\":0,\"person\":null," +
            "\"source\":null,\"seq\":1,\"sentAt\":1798189479582}";

        private static long Ticks(int ms) => Stopwatch.Frequency * ms / 1000;
        private static string Next(int seq, int ms, string json = Sample) =>
            json.Replace("\"seq\":2", "\"seq\":" + seq).Replace(Epoch.ToString(), (Epoch + ms).ToString());
        private static string Held(int seq, int ms) => Next(seq, ms).Replace("\"held\":false", "\"held\":true");
        private static string Synced(int seq, int ms, int? wallMs = null, string json = Sample) =>
            Next(seq, wallMs ?? ms, json).Replace("}", ",\"monoMs\":" + (RelayStart + ms) + "}");
        private void Receive(string json, int ms = 0) => stream.Receive(json, Epoch + ms, Ticks(ms));
        private StrideReading Read(int ms = 0) => stream.Read(settings, Epoch + ms, Ticks(ms));

        [SetUp]
        public void Start()
        {
            stream = new StrideStream();
            settings = new StrideInputSettings();
            stream.Reset(true);
            Receive(Offline);
        }

        [TestCase(120000)]
        [TestCase(-120000)]
        public void HeadsetClockSkewDoesNotChangeTheStopDeadline(int skew)
        {
            var local = Epoch + skew;
            stream.Reset(true, RelayStart, Ticks(1000));
            stream.Receive(Synced(2, 0), local, Ticks(1010));
            Assert.Zero(stream.Read(settings, local, Ticks(1010)).Speed, "Cached sample");
            stream.Receive(Synced(3, 20), local, Ticks(1030));
            var moving = stream.Read(settings, local, Ticks(1030));
            Assert.AreEqual(1.4f, moving.Speed);
            Assert.AreEqual(11, moving.AgeMilliseconds, "Transport and timestamp rounding");
            Assert.AreEqual(StrideStatus.Stale, stream.Read(settings, local, Ticks(1220)).Status);

            stream.Receive(Synced(4, 260), local, Ticks(1270));
            Assert.AreEqual(StrideStatus.Walking, stream.Read(settings, local, Ticks(1270)).Status);
            var idle = Sample.Replace("walking", "idle").Replace("1.4", "0").Replace("120", "0");
            stream.Receive(Synced(5, 270, json: idle), local, Ticks(1280));
            Assert.AreEqual(StrideStatus.Idle, stream.Read(settings, local, Ticks(1280)).Status);
            Assert.Zero(stream.Read(settings, local, Ticks(1280)).Speed);

            stream.Reset(true);
            stream.Receive(Offline, local, Ticks(1300));
            stream.Receive(Sample, local, Ticks(1320));
            Assert.AreEqual(StrideStatus.Stale, stream.Read(settings, local, Ticks(1320)).Status);
        }

        [Test]
        public void WallClockStepsDoNotHideTransportDelayOrRejectFreshInput()
        {
            stream.Reset(true, RelayStart);
            Receive(Synced(2, -1500)); // Old cached snapshot.
            Receive(Synced(3, 10, 1010), 20);
            Assert.AreEqual(1.4f, Read(20).Speed);
            Receive(Synced(4, 30, -970), 40);
            Assert.AreEqual(1.4f, Read(40).Speed);
            // A one-second forward wall clock step exactly masks the network delay in sentAt.
            Receive(Synced(5, 50, 1050), 1050);
            Assert.AreEqual(StrideStatus.Stale, Read(1050).Status);
            Assert.Zero(Read(1050).Speed);
            Assert.IsTrue(stream.ClockFault);
        }

        [Test]
        public void ExpiredSyncStopsEvenBeforeTheNetworkTimerRuns()
        {
            const int expiry = StrideStream.ClockLifetimeMs;
            stream.Reset(true, RelayStart);
            Receive(Synced(2, 0));
            Receive(Synced(3, expiry - 20), expiry - 10);
            Assert.Greater(Read(expiry - 1).Speed, 0);
            Assert.Zero(Read(expiry).Speed);
            Receive(Synced(4, expiry + 1), expiry + 1);
            Assert.IsTrue(stream.ClockFault);
            Assert.Zero(Read(expiry + 1).Speed);
        }

        [TestCase("missing")]
        [TestCase("future")]
        [TestCase("backward")]
        public void InvalidSyncStaysStoppedUntilAHandshakeAndANewLiveFrame(string problem)
        {
            stream.Reset(true, RelayStart);
            Receive(Synced(2, 0));
            Receive(Synced(3, 5), 10);
            Assert.Greater(Read(10).Speed, 0);
            Receive(problem == "missing" ? Next(4, 20) : Synced(4, problem == "future" ? 40 : 3), 20);
            Assert.IsTrue(stream.ClockFault);
            Assert.Zero(Read(20).Speed);
            Receive(Synced(5, 30), 30);
            Assert.Zero(Read(30).Speed);
            stream.Reset(true, RelayStart + 40, Ticks(40));
            Receive(Synced(5, 30), 45);
            Assert.IsFalse(stream.ClockFault);
            Assert.Zero(Read(45).Speed);
            Receive(Synced(6, 50), 55);
            Assert.AreEqual(1.4f, Read(55).Speed);
        }

        [Test]
        public void HeldStepUsesMonotonicMeasurementEvenAcrossWallClockCorrections()
        {
            stream.Reset(true, RelayStart);
            Receive(Synced(2, 0));
            Receive(Synced(3, 10), 10);
            var hold = Sample.Replace("\"held\":false", "\"held\":true");
            Receive(Synced(4, 150, 1150, hold), 150);
            Receive(Synced(5, 250, -750, hold), 250);
            Assert.Greater(Read(308).Speed, 0);
            Assert.Zero(Read(310).Speed);
        }

        [Test]
        public void FirstStepAndFlags()
        {
            Assert.AreEqual(StrideStatus.Offline, Read().Status);
            Receive(Sample.Replace("\"provisional\":false", "\"provisional\":true"));
            Assert.AreEqual(1.4f, Read().Speed);
            Assert.AreEqual(120, Read().Frame.Cadence);
            Assert.AreEqual(3.416, Read().Frame.InputSeconds);
            Assert.AreEqual(1, Read().Frame.Person);
            Assert.AreEqual(Epoch, Read().Frame.SentAt);
            settings.AllowProvisional = false;
            Assert.AreEqual(StrideStatus.ProvisionalBlocked, Read().Status);
            Assert.Zero(Read().Speed);
        }

        [TestCase("idle", StrideStatus.Idle)]
        [TestCase("lost", StrideStatus.Lost)]
        [TestCase("paused", StrideStatus.Paused)]
        [TestCase("offline", StrideStatus.Offline)]
        public void StopsOnNextRead(string state, StrideStatus status)
        {
            Receive(Sample);
            Assert.Greater(Read().Speed, 0);
            string stop = state == "offline" ? Offline.Replace("\"seq\":1", "\"seq\":3") :
                Next(3, 10).Replace("walking", state).Replace("1.4", "0").Replace("120", "0");
            Receive(stop, 10);
            Assert.AreEqual(status, Read(10).Status);
            Assert.Zero(StrideStep.Calculate(Read(10), 0, 1, 0.01f).Z);
        }

        [Test]
        public void DisconnectAndRestartDoNotReuseVelocityOrSequence()
        {
            Receive(Next(30, 0));
            stream.Reset(false);
            Assert.Zero(Read().Speed);
            Assert.IsFalse(Read().Connected);
            stream.Reset(true);
            Receive(Sample);
            Assert.AreEqual(StrideStatus.Waiting, Read().Status);
            Assert.Zero(Read().Speed, "The cached first walking snapshot must not move a new subscriber.");
            Receive(Next(3, 20), 20);
            Assert.AreEqual(1.4f, Read(20).Speed);
        }

        [TestCase("file")]
        [TestCase("demo")]
        public void PlaybackAndPersonAreExplicit(string source)
        {
            Receive(Sample.Replace("camera", source));
            Assert.AreEqual(StrideStatus.PlaybackBlocked, Read().Status);
            Assert.Zero(Read().Speed);
            settings.AllowPlayback = true;
            Assert.AreEqual(1.4f, Read().Speed);
            settings.RequiredPerson = 2;
            Assert.AreEqual(StrideStatus.PersonMismatch, Read().Status);
            Assert.Zero(Read().Speed);
            settings.RequiredPerson = 1;
            Assert.AreEqual(1.4f, Read().Speed);
        }

        [TestCase("1.4", "-0.1")]
        [TestCase("1.4", "\"1.4\"")]
        [TestCase("1.4", "NaN")]
        [TestCase("1.4", "9")]
        [TestCase("120", "361")]
        [TestCase("camera", "external")]
        [TestCase("walking", "idle")]
        [TestCase("walking", "flying")]
        [TestCase("\"held\":false,", "")]
        [TestCase("\"held\":false", "\"held\":0")]
        [TestCase("\"person\":1", "\"person\":null")]
        [TestCase("\"speed\":1.4", "\"speed\":2,\"speed\":1.4")]
        [TestCase("\"sentAt\"", "\"timeStamp\"")]
        [TestCase("1798189479582", "9999999999999999999999999999999999")]
        [TestCase("}", "")]
        [TestCase("}", "}{}")]
        public void RejectsInvalidFrameAndClearsPrevious(string before, string after)
        {
            Receive(Sample);
            Receive(Next(3, 0).Replace(before, after));
            Assert.AreEqual(StrideStatus.InvalidPacket, Read().Status);
            Assert.Zero(Read().Speed);
        }

        [Test]
        public void DuplicateOrEarlierPacketCannotRefreshTheWatchdog()
        {
            Receive(Next(12, 0));
            Receive(Next(12, 150), 150);
            Assert.AreEqual(StrideStatus.OutOfOrder, Read(150).Status);
            Receive(Next(11, 170), 170);
            Assert.Zero(Read(170).Speed);
            Receive(Next(13, 180), 180);
            Assert.Greater(Read(180).Speed, 0);
        }

        [Test]
        public void TimeoutIncludesTransportTimeAndDoesNotDependOnTimeScale()
        {
            Receive(Sample, 120);
            Assert.AreEqual(1.4f, Read(199).Speed);
            Assert.AreEqual(StrideStatus.Stale, stream.Read(settings, Epoch + 120, Ticks(200)).Status);
            Assert.Zero(Read(150).Speed, "Clock rollback must not revive a stale step.");
            Receive(Next(3, 0), 250);
            Assert.Zero(Read(250).Speed);
            Receive(Next(4, 1000), 250);
            Assert.Zero(Read(250).Speed);
        }

        [Test]
        public void HoldsOnlyContinueFreshMeasuredStepsForTheSamePerson()
        {
            Receive(Held(2, 0));
            Assert.Zero(Read().Speed);
            Receive(Next(3, 10), 10);
            Receive(Held(4, 70), 70);
            Assert.AreEqual(1.4f, Read(70).Speed);
            settings.AllowHeld = false;
            Assert.Zero(Read(70).Speed);
            settings.AllowHeld = true;
            Receive(Held(5, 150), 150);
            Receive(Held(6, 250), 250);
            Assert.Greater(Read(309).Speed, 0);
            Assert.Zero(Read(310).Speed, "A stream of repeated held values may not keep movement alive.");
            Receive(Next(7, 320), 320);
            Receive(Held(8, 350).Replace("\"person\":1", "\"person\":2"), 350);
            Assert.Zero(Read(350).Speed);
        }

        [TestCase("camera", "file")]
        [TestCase("1.4", "1.7")]
        [TestCase("\"seq\":3", "\"seq\":4")]
        public void HoldsCannotChangeSourceSpeedOrSkipAFrame(string key, string replacement)
        {
            settings.AllowPlayback = true;
            Receive(Sample);
            Receive(Held(3, 30).Replace(key, replacement), 30);
            Assert.AreEqual(StrideStatus.HeldBlocked, Read(30).Status);
            Assert.Zero(Read(30).Speed);
        }

        [Test]
        public void DiscardsBackloggedAndFuturePackets()
        {
            Receive(Sample);
            Receive(Next(3, 0), 220);
            Assert.AreEqual(StrideStatus.Stale, Read(220).Status);
            Receive(Next(4, 300), 220);
            Assert.Zero(Read(300).Speed);
            Receive(Next(5, 315), 320);
            Assert.AreEqual(1.4f, Read(320).Speed);
        }

        [Test]
        public void HorizontalMotionUsesMetresAndDiscardsPitch()
        {
            Receive(Sample);
            var sample = Read();
            var forward = StrideStep.Calculate(sample, 0, 0.5f, 0.02f);
            Assert.AreEqual(0.028f, forward.Z, 0.000001f);
            Assert.Zero(forward.X);
            var turn = StrideStep.Calculate(sample, -1, 0, 0.02f, 3, 1.75f);
            Assert.AreEqual(-0.035f, turn.X, 0.000001f);
            Assert.Zero(turn.Z);
            Assert.AreEqual(1.75f, turn.Speed);
            Assert.Zero(StrideStep.Calculate(sample, 0, 0.01f, 0.02f).Speed);
            Assert.Zero(StrideStep.Calculate(sample, float.NaN, 0, 0.02f).Speed);
            Assert.Zero(StrideStep.Calculate(sample, 0, 1, 0.3f).Speed);
            Assert.Zero(StrideStep.Calculate(sample, 0, 1, 0).Speed);
            Assert.Zero(StrideStep.Calculate(sample, 0, 1, 0.01f, float.PositiveInfinity).Speed);
        }

        [TestCase(30)]
        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void SameDistanceAtDifferentRefreshRates(int rate)
        {
            Receive(Sample);
            float distance = 0;
            for (int i = 0; i < rate; i++)
                distance += StrideStep.Calculate(Read(), 0.6f, 0.8f, 1f / rate).Z;
            Assert.AreEqual(1.12f, distance, 0.00001f);
        }
    }
}
