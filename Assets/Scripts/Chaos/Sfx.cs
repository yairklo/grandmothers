using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>Tiny synthesizer so pickups, explosions and warnings have sound without new audio files.</summary>
    public static class Sfx
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        public static AudioClip Explosion() { return Get("boom", 0.95f, BuildExplosion); }
        public static AudioClip Pickup() { return Get("pickup", 0.28f, BuildPickup); }
        public static AudioClip Curse() { return Get("curse", 0.45f, BuildCurse); }
        public static AudioClip ShieldPop() { return Get("shield", 0.30f, BuildShieldPop); }
        public static AudioClip Expire() { return Get("expire", 0.18f, BuildExpire); }

        private static AudioClip Get(string key, float seconds, Action<float[]> fill)
        {
            AudioClip c;
            if (cache.TryGetValue(key, out c) && c != null) return c;
            int n = Mathf.Max(1, (int)(seconds * Rate));
            float[] data = new float[n];
            fill(data);
            c = AudioClip.Create("chaos_" + key, n, 1, Rate, false);
            c.SetData(data, 0);
            cache[key] = c;
            return c;
        }

        private static void BuildExplosion(float[] d)
        {
            System.Random r = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 4.2f);
                float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                float cutoff = Mathf.Lerp(0.55f, 0.04f, Mathf.Clamp01(t * 2.4f)); // darkens as it decays
                lp += (noise - lp) * cutoff;
                float thump = Mathf.Sin(2f * Mathf.PI * (70f - 40f * t) * t) * Mathf.Exp(-t * 7f);
                d[i] = Mathf.Clamp((lp * 1.6f * env + thump * 0.9f) * 0.9f, -1f, 1f);
            }
        }

        private static void BuildPickup(float[] d)
        {
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = t < 0.09f ? 660f : 990f;
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Clamp01(t * 80f) * Mathf.Exp(-t * 9f);
                d[i] = Mathf.Sign(Mathf.Sin(phase)) * 0.18f * env + Mathf.Sin(phase) * 0.35f * env;
            }
        }

        private static void BuildCurse(float[] d)
        {
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 420f * Mathf.Exp(-t * 2.2f) + 60f * Mathf.Sin(t * 38f);
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * 4f);
                d[i] = Mathf.Sign(Mathf.Sin(phase)) * 0.3f * env;
            }
        }

        private static void BuildShieldPop(float[] d)
        {
            System.Random r = new System.Random(11);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2f * Mathf.PI * (900f + 1400f * t) / Rate;
                float env = Mathf.Exp(-t * 14f);
                float noise = (float)(r.NextDouble() * 2.0 - 1.0) * 0.25f;
                d[i] = (Mathf.Sin(phase) * 0.5f + noise) * env;
            }
        }

        private static void BuildExpire(float[] d)
        {
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2f * Mathf.PI * (520f - 600f * t) / Rate;
                d[i] = Mathf.Sin(phase) * 0.25f * Mathf.Exp(-t * 14f);
            }
        }
    }
}
