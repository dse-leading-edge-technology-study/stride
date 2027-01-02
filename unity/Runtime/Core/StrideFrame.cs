using System;
using System.Buffers;
using System.IO;
using Newtonsoft.Json;

namespace Dse.Stride
{
    /// <summary>Raw relay data for diagnostics. Use StrideReading.Speed for locomotion.</summary>
    public readonly struct StrideFrame
    {
        public readonly string State, Source;
        public readonly int Person;
        public readonly float Speed, Cadence;
        public readonly bool Provisional, Held;
        public readonly long Sequence, SentAt;
        internal readonly long MonoMs;
        public readonly double? InputSeconds;

        private StrideFrame(string state, string source, int person, double speed, double cadence,
            bool provisional, bool held, long sequence, long sentAt, long monoMs, double? inputSeconds)
        {
            State = state;
            Source = source;
            Person = person;
            Speed = (float)speed;
            Cadence = (float)cadence;
            Sequence = sequence;
            SentAt = sentAt;
            MonoMs = monoMs;
            Provisional = provisional;
            Held = held;
            InputSeconds = inputSeconds;
        }

        // Avoid building an object tree or allocating a large read buffer on every camera frame.
        private sealed class CharPool : IArrayPool<char>
        {
            internal static readonly CharPool Instance = new CharPool();
            public char[] Rent(int length) => ArrayPool<char>.Shared.Rent(length);
            public void Return(char[] array) => ArrayPool<char>.Shared.Return(array);
        }

        private static readonly DefaultJsonNameTable Names = CreateNames();
        private static DefaultJsonNameTable CreateNames()
        {
            var names = new DefaultJsonNameTable();
            foreach (string key in new[] { "state", "source", "person", "speed", "cadence", "provisional",
                                           "held", "seq", "sentAt", "monoMs", "time" })
                names.Add(key);
            return names;
        }

        [Flags]
        private enum Field
        {
            State = 1, Source = 2, Person = 4, Speed = 8, Cadence = 16, Provisional = 32, Held = 64,
            Sequence = 128, SentAt = 256, Time = 512, MonoMs = 1024,
            Required = State | Source | Person | Speed | Cadence | Sequence | SentAt,
            Live = Required | Provisional | Held
        }

        private static double Number(JsonTextReader reader) =>
            reader.Value is double d ? d : reader.Value is long n ? n : double.NaN;

        internal static bool TryParse(string json, out StrideFrame frame)
        {
            frame = default;
            if (string.IsNullOrEmpty(json)) return false;
            string state = null, source = null;
            int person = 0;
            double speed = 0, cadence = 0;
            double? time = null;
            bool provisional = false, held = false;
            long sequence = 0, sentAt = 0, monoMs = 0;
            Field seen = 0;
            try
            {
                using var r = new JsonTextReader(new StringReader(json))
                {
                    MaxDepth = 4,
                    DateParseHandling = DateParseHandling.None,
                    PropertyNameTable = Names,
                    ArrayPool = CharPool.Instance
                };
                if (!r.Read() || r.TokenType != JsonToken.StartObject) return false;
                while (r.Read() && r.TokenType != JsonToken.EndObject)
                {
                    if (r.TokenType != JsonToken.PropertyName || r.QuoteChar != '"') return false;
                    string key = (string)r.Value;
                    if (!r.Read()) return false;
                    Field field;
                    switch (key)
                    {
                        case "state":
                            field = Field.State;
                            state = r.Value as string;
                            break;
                        case "source":
                            field = Field.Source;
                            if (r.TokenType != JsonToken.String && r.TokenType != JsonToken.Null) return false;
                            source = r.Value as string;
                            break;
                        case "person":
                            field = Field.Person;
                            if (r.TokenType == JsonToken.Null) break;
                            if (!(r.Value is long id) || id <= 0 || id > int.MaxValue) return false;
                            person = (int)id;
                            break;
                        case "speed": field = Field.Speed; speed = Number(r); break;
                        case "cadence": field = Field.Cadence; cadence = Number(r); break;
                        case "provisional":
                            field = Field.Provisional;
                            if (!(r.Value is bool first)) return false;
                            provisional = first;
                            break;
                        case "held":
                            field = Field.Held;
                            if (!(r.Value is bool hold)) return false;
                            held = hold;
                            break;
                        case "seq":
                            field = Field.Sequence;
                            if (!(r.Value is long seq)) return false;
                            sequence = seq;
                            break;
                        case "sentAt":
                            field = Field.SentAt;
                            if (!(r.Value is long timestamp)) return false;
                            sentAt = timestamp;
                            break;
                        case "monoMs":
                            field = Field.MonoMs;
                            if (!(r.Value is long monotonic) || monotonic <= 0) return false;
                            monoMs = monotonic;
                            break;
                        case "time":
                            field = Field.Time;
                            if (r.TokenType == JsonToken.Null) break;
                            time = Number(r);
                            if (!(time >= 0 && time <= double.MaxValue)) return false;
                            break;
                        default:
                            r.Skip();
                            continue;
                    }
                    if ((seen & field) != 0) return false;
                    seen |= field;
                }
                if (r.TokenType != JsonToken.EndObject || r.Read()) return false;
            }
            catch (JsonException) { return false; }

            bool offline = state == "offline";
            Field required = offline ? Field.Required : Field.Live;
            if ((seen & required) != required || sequence <= 0 || sentAt <= 0 ||
                !(speed >= 0 && speed <= 8 && cadence >= 0 && cadence <= 360)) return false;
            if (!offline && source != "camera" && source != "demo" && source != "file") return false;
            if (state == "walking")
            {
                if (person <= 0) return false;
            }
            else if (speed != 0 || cadence != 0 ||
                     (!offline && state != "idle" && state != "lost" && state != "paused")) return false;
            frame = new StrideFrame(state, source, person, speed, cadence, provisional, held, sequence, sentAt, monoMs, time);
            return true;
        }
    }
}
