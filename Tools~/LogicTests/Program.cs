using System;
using GrannyChaos;

// Tiny self-contained test runner (no NUnit needed). Exit code 1 on any failure.
internal static class Program
{
    private static int failures, checks;

    private static void Check(bool ok, string name)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL  " + name); }
    }

    private static bool Near(double a, double b, double eps = 1e-4) { return Math.Abs(a - b) <= eps; }

    private static int Main()
    {
        // --- ramp -----------------------------------------------------------------------------------------
        Check(ChaosMath.Level(-5f, 120f, 1.2f) == 0f, "level is 0 before the match clock starts");
        Check(ChaosMath.Level(0f, 120f, 1.2f) == 0f, "level is 0 at t=0");
        Check(ChaosMath.Level(120f, 120f, 1.2f) == 1f, "level hits 1 at rampDuration");
        Check(ChaosMath.Level(999f, 120f, 1.2f) == 1f, "level is clamped to 1");
        Check(ChaosMath.Level(10f, 0f, 1.2f) == 1f, "zero ramp duration = instant chaos");
        float prev = -1f; bool mono = true;
        for (float t = 0; t <= 130; t += 0.5f) { float l = ChaosMath.Level(t, 120f, 1.2f); if (l < prev) mono = false; prev = l; }
        Check(mono, "level never decreases over time");
        Check(Near(ChaosMath.Level(60f, 120f, 1f), 0.5), "exponent 1 is linear");
        Check(ChaosMath.Level(60f, 120f, 2f) < 0.5f, "exponent > 1 starts calmer than linear");
        Check(ChaosMath.Level(60f, 120f, 0.5f) > 0.5f, "exponent < 1 starts faster than linear");

        // --- stages ---------------------------------------------------------------------------------------
        float[] th = { 0.2f, 0.4f, 0.6f, 0.8f };
        Check(ChaosMath.StageIndex(0f, th) == 0, "stage 0 at level 0");
        Check(ChaosMath.StageIndex(0.199f, th) == 0, "stage 0 just below first threshold");
        Check(ChaosMath.StageIndex(0.2f, th) == 1, "stage 1 at first threshold");
        Check(ChaosMath.StageIndex(0.79f, th) == 3, "stage 3 below last threshold");
        Check(ChaosMath.StageIndex(1f, th) == 4, "stage 4 at full chaos");
        Check(ChaosMath.StageIndex(0.5f, null) == 0, "null thresholds are safe");

        // --- intervals / counts ---------------------------------------------------------------------------
        Check(Near(ChaosMath.NextInterval(10f, 2.5f, 0f, 0f, 0.5), 10), "interval at chaos 0 = start");
        Check(Near(ChaosMath.NextInterval(10f, 2.5f, 1f, 0f, 0.5), 2.5), "interval at chaos 1 = atMax");
        Check(ChaosMath.NextInterval(10f, 2.5f, 1f, 0.3f, 0.0) < ChaosMath.NextInterval(10f, 2.5f, 1f, 0.3f, 1.0), "jitter spreads the interval");
        Check(ChaosMath.NextInterval(0.1f, 0.1f, 0.5f, 0.9f, 0.0) >= 0.25f, "interval has a floor so spawns can't machine-gun");
        Check(ChaosMath.NextInterval(10f, 2.5f, 0.2f, 0f, 0.5) > ChaosMath.NextInterval(10f, 2.5f, 0.8f, 0f, 0.5), "later = more frequent");
        Check(ChaosMath.CountForLevel(0f, 8) == 0, "no extra cars at chaos 0");
        Check(ChaosMath.CountForLevel(1f, 8) == 8, "all extra cars at chaos 1");
        Check(ChaosMath.CountForLevel(0.5f, 8) == 4, "half the extra cars at chaos 0.5");
        Check(ChaosMath.CountForLevel(0.5f, 0) == 0, "max 0 is safe");

        // --- weighted pick --------------------------------------------------------------------------------
        float[] w = { 1f, 0f, 3f };
        Check(ChaosMath.PickWeighted(w, 0.0) == 0, "pick: low roll -> first positive weight");
        Check(ChaosMath.PickWeighted(w, 0.26) == 2, "pick: skips zero weight");
        Check(ChaosMath.PickWeighted(w, 0.999999) == 2, "pick: top of range -> last positive weight");
        Check(ChaosMath.PickWeighted(new float[] { 0f, 0f }, 0.5) == -1, "pick: all zero -> -1");
        Check(ChaosMath.PickWeighted(new float[0], 0.5) == -1, "pick: empty -> -1");
        int[] hist = new int[3]; Random rng = new Random(1);
        for (int i = 0; i < 40000; i++) hist[ChaosMath.PickWeighted(w, rng.NextDouble())]++;
        Check(hist[1] == 0 && Near(hist[2] / (double)hist[0], 3.0, 0.2), "pick: 3:1 weights give ~3:1 results");

        // --- day / night ----------------------------------------------------------------------------------
        Check(Near(ChaosMath.Daylight(0f), 1.0), "noon is full daylight");
        Check(Near(ChaosMath.Daylight(0.5f), 0.0), "midnight is dark");
        Check(Near(ChaosMath.Daylight(1f), 1.0), "cycle wraps");
        Check(Near(ChaosMath.Daylight(0.25f), 0.5), "dusk is half light");
        Check(ChaosMath.Darkness(1f, 0.78f, 0.22f) == 0f, "no darkness at noon");
        Check(ChaosMath.Darkness(0f, 0.78f, 0.22f) == 1f, "full darkness at midnight");
        Check(Near(ChaosMath.Darkness(0.5f, 0.78f, 0.22f), 0.5), "half darkness at dusk");

        Console.WriteLine(failures == 0 ? "ALL " + checks + " CHECKS PASSED" : failures + " of " + checks + " CHECKS FAILED");
        return failures == 0 ? 0 : 1;
    }
}
