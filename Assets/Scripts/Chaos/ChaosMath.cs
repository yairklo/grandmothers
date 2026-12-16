using System;

namespace GrannyChaos
{
    /// <summary>
    /// Pure maths for the traffic ramp, pickups and day/night. No UnityEngine dependency on purpose, so it can be unit-tested
    /// outside the editor (see Tools~/LogicTests).
    /// </summary>
    public static class ChaosMath
    {
        /// <summary>
        /// Traffic ramp 0..1 for a match that has been running <paramref name="t"/> seconds: flat (original traffic)
        /// for <paramref name="delay"/> seconds, then a smoothstep over <paramref name="rampSeconds"/>. Smoothstep has
        /// zero slope at both ends, so the build-up starts imperceptibly and eases into the peak - no visible steps.
        /// </summary>
        public static float TrafficRamp(float t, float delay, float rampSeconds)
        {
            float x = t - (delay > 0f ? delay : 0f);
            if (x <= 0f) return 0f;
            if (rampSeconds <= 0.01f) return 1f;
            x /= rampSeconds;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }

        /// <summary>
        /// Traffic level 0..1 of a round that has been running <paramref name="t"/> seconds, in waves: original traffic
        /// for <paramref name="delay"/> seconds, then up to the peak, a moment there, down again faster than it came, a calm
        /// stretch, and so on for as long as the round lasts. Squared smoothsteps: nothing changes at once, and only a short part
        /// of a wave is near the peak, where there is hardly a way across (measured with the bots in Tools~/BotTests).
        /// </summary>
        public static float TrafficWave(float t, float delay, float rise, float hold, float fall, float calm)
        {
            float x = t - (delay > 0f ? delay : 0f), period = rise + hold + fall + calm;
            if (x <= 0f) return 0f;
            if (period > 0.01f) x -= period * (float)Math.Floor(x / period);
            float level = x < rise + hold ? TrafficRamp(x, 0f, rise) : 1f - TrafficRamp(x - rise - hold, 0f, fall);
            return level * level;
        }

        /// <summary>
        /// Ramp level (0..1) at which extra car <paramref name="index"/> (0-based) joins the traffic. The first
        /// <paramref name="startCount"/> cars are there from the start (0); the rest are spread evenly over the ramp,
        /// each nudged by up to +-<paramref name="jitter"/> of a slot (roll01 in [0,1]) so arrivals feel random.
        /// Results never go below 0 or above 1.
        /// </summary>
        public static float ExtraCarThreshold(int index, int startCount, int peakCount, float jitter, double roll01)
        {
            if (index < startCount) return 0f;
            int ramped = peakCount - startCount;
            if (ramped <= 0) return 1f;
            float slot = 1f / ramped;
            float centre = (index - startCount + 0.5f) * slot;
            float v = centre + (float)(roll01 * 2.0 - 1.0) * jitter * slot;
            float lo = 0.02f, hi = 1f;
            return v < lo ? lo : (v > hi ? hi : v);
        }

        /// <summary>
        /// Speed of a car that wants to drive at <paramref name="own"/> with another car <paramref name="gap"/> units
        /// ahead in its lane (gap <= 0: not ahead): it matches that car's speed, and drops back if it is too close.
        /// </summary>
        public static float FollowSpeed(float own, float gap, float lead)
        {
            if (gap <= 0f || gap > FollowDistance) return own;
            float cap = gap < FollowDistance * 0.8f ? lead * 0.8f : lead;
            return cap < own ? cap : own;
        }

        private const float FollowDistance = 15f; // car sprites are 9 units long

        /// <summary>Two cars in one lane are never closer than this, from middle to middle: a car and a little road.</summary>
        public const float CarSpacing = 10.5f;

        /// <summary>
        /// How far beyond its edge a car starts over: as far as it likes, but behind a car that is
        /// <paramref name="other"/> units beyond the same edge (negative: already on the road).
        /// </summary>
        public static float EntryDistance(float wanted, float other)
        {
            return Math.Max(wanted, other + CarSpacing);
        }

        /// <summary>Smooth value noise in [-1, 1] (cosine-interpolated random knots, one per unit of x).</summary>
        public static float SmoothNoise(float x, int seed)
        {
            int i = (int)Math.Floor(x);
            float f = (float)(x - i);
            float a = Hash01(i, seed) * 2f - 1f, b = Hash01(i + 1, seed) * 2f - 1f;
            float w = (float)(0.5 - 0.5 * Math.Cos(f * Math.PI));
            return a + (b - a) * w;
        }

        private static float Hash01(int i, int seed)
        {
            unchecked
            {
                uint h = (uint)i * 374761393u + (uint)seed * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        public static float Lerp(float a, float b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return a + (b - a) * t;
        }

        public static float InverseLerp(float a, float b, float v)
        {
            if (Math.Abs(b - a) < 1e-6f) return 0f;
            float t = (v - a) / (b - a);
            return t < 0f ? 0f : (t > 1f ? 1f : t);
        }

        /// <summary>Weighted pick. roll01 in [0,1). Returns -1 when every weight is <= 0.</summary>
        public static int PickWeighted(float[] weights, double roll01)
        {
            double sum = 0;
            for (int i = 0; i < weights.Length; i++)
                if (weights[i] > 0) sum += weights[i];
            if (sum <= 0) return -1;
            double target = roll01 * sum;
            double acc = 0;
            int last = -1;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0) continue;
                acc += weights[i];
                last = i;
                if (target < acc) return i;
            }
            return last;
        }

        /// <summary>
        /// Seconds until the next pickup/event: blends from <paramref name="atStart"/> to <paramref name="atMax"/> with
        /// the ramp level, then applies +-<paramref name="jitter"/> (fraction) using roll01 in [0,1].
        /// </summary>
        public static float NextInterval(float atStart, float atMax, float level, float jitter, double roll01)
        {
            float baseInterval = Lerp(atStart, atMax, level);
            float j = 1f + jitter * (float)(roll01 * 2.0 - 1.0);
            float v = baseInterval * j;
            return v < 0.25f ? 0.25f : v;
        }

        /// <summary>
        /// Day/night: daylight 1 at noon, 0 at midnight. phase01 is the fraction of the cycle (0 = noon).
        /// </summary>
        public static float Daylight(float phase01)
        {
            double p = phase01 - Math.Floor(phase01);
            return (float)(0.5 + 0.5 * Math.Cos(p * 2.0 * Math.PI));
        }

        /// <summary>Smooth 0..1 darkness out of daylight, with a plateau at deep night and at full day.</summary>
        public static float Darkness(float daylight, float dayPlateau, float nightPlateau)
        {
            // daylight above dayPlateau -> 0 darkness; below nightPlateau -> 1 darkness.
            float x = InverseLerp(dayPlateau, nightPlateau, daylight);
            return x * x * (3f - 2f * x);
        }
    }
}
