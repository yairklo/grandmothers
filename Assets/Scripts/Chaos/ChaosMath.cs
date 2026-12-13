using System;

namespace GrannyChaos
{
    /// <summary>
    /// Pure maths for the chaos ramp. No UnityEngine dependency on purpose, so it can be unit-tested
    /// outside the editor (see Tools~/LogicTests).
    /// </summary>
    public static class ChaosMath
    {
        /// <summary>Chaos level 0..1 for a match that has been running <paramref name="t"/> seconds.</summary>
        public static float Level(float t, float rampDuration, float exponent)
        {
            if (rampDuration <= 0.01f) return 1f;
            float x = t / rampDuration;
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            if (exponent < 0.05f) exponent = 0.05f;
            return (float)Math.Pow(x, exponent);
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

        /// <summary>Index of the stage a level falls in. thresholds are the ascending lower bounds of stages 1..n.</summary>
        public static int StageIndex(float level, float[] thresholds)
        {
            int stage = 0;
            if (thresholds == null) return 0;
            for (int i = 0; i < thresholds.Length; i++)
                if (level >= thresholds[i]) stage = i + 1;
            return stage;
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
        /// the chaos level, then applies +-<paramref name="jitter"/> (fraction) using roll01 in [0,1].
        /// </summary>
        public static float NextInterval(float atStart, float atMax, float level, float jitter, double roll01)
        {
            float baseInterval = Lerp(atStart, atMax, level);
            float j = 1f + jitter * (float)(roll01 * 2.0 - 1.0);
            float v = baseInterval * j;
            return v < 0.25f ? 0.25f : v;
        }

        /// <summary>Linear stagger helper: how many of <paramref name="max"/> extra items are active at this level.</summary>
        public static int CountForLevel(float level, int max)
        {
            if (max <= 0) return 0;
            int n = (int)Math.Round(level * max);
            return n < 0 ? 0 : (n > max ? max : n);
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
