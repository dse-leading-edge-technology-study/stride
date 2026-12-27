using System;

namespace Dse.Stride
{
    /// <summary>A single, horizontal world-space movement request. One Unity unit is one metre.</summary>
    public readonly struct StrideStep
    {
        public readonly float X, Z, Speed;

        private StrideStep(float x, float z, float speed)
        {
            X = x;
            Z = z;
            Speed = speed;
        }

        public static StrideStep Calculate(StrideReading reading, float forwardX, float forwardZ,
            float deltaSeconds, float multiplier = 1, float speedLimit = 2)
        {
            // Reject long stalls rather than replaying missed travel. Never interpolate a stop.
            if (!(reading.Speed > 0 && deltaSeconds > 0 && deltaSeconds <= 0.1f &&
                  multiplier > 0 && multiplier <= 5 && speedLimit > 0 && speedLimit <= 8)) return default;
            float lengthSquared = forwardX * forwardX + forwardZ * forwardZ;
            // Looking almost straight up/down has no reliable heading.
            if (!(lengthSquared >= 0.01f && lengthSquared <= 1.001f)) return default;

            float speed = Math.Min(reading.Speed * multiplier, speedLimit);
            float scale = speed * Math.Min(deltaSeconds, 0.05f) / (float)Math.Sqrt(lengthSquared);
            return new StrideStep(forwardX * scale, forwardZ * scale, speed);
        }
    }
}
