using System;
using GrannyChaos;
using GrannyChaos.InputCore;
using GrannyChaos.InputCore.Tests;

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
        // --- traffic ramp ---------------------------------------------------------------------------------
        Check(ChaosMath.TrafficRamp(-3f, 20f, 360f) == 0f, "ramp is 0 during the start countdown");
        Check(ChaosMath.TrafficRamp(0f, 20f, 360f) == 0f, "ramp is 0 at release (original traffic)");
        Check(ChaosMath.TrafficRamp(19.9f, 20f, 360f) == 0f, "ramp stays 0 during the delay");
        Check(Near(ChaosMath.TrafficRamp(200f, 20f, 360f), 0.5), "ramp is halfway in the middle of the build-up");
        Check(ChaosMath.TrafficRamp(380f, 20f, 360f) == 1f, "ramp peaks at delay + rampSeconds");
        Check(ChaosMath.TrafficRamp(9999f, 20f, 360f) == 1f, "ramp is clamped at the peak");
        Check(ChaosMath.TrafficRamp(5f, 0f, 0f) == 1f, "zero ramp time = instant peak");
        Check(ChaosMath.TrafficRamp(80f, 20f, 360f) < 0.08f, "one minute into the build-up traffic has barely changed");
        bool mono = true, smooth = true; float prev = 0f;
        for (float t = 0; t <= 400; t += 1f / 60f)
        {
            float l = ChaosMath.TrafficRamp(t, 20f, 360f);
            if (l < prev) mono = false;
            if (l - prev > 0.0001f) smooth = false; // per-frame change at 60 fps: no visible steps
            prev = l;
        }
        Check(mono, "ramp never goes down");
        Check(smooth, "ramp changes by < 0.0001 per frame (no steps)");

        // --- extra cars -----------------------------------------------------------------------------------
        Check(ChaosMath.ExtraCarThreshold(0, 0, 6, 0.4f, 0.5) > 0f, "with start 0 the first extra car waits for the ramp");
        Check(ChaosMath.ExtraCarThreshold(1, 2, 6, 0.4f, 0.5) == 0f, "cars within extraCarsStart are there from the start");
        Check(Near(ChaosMath.ExtraCarThreshold(0, 0, 4, 0f, 0.0), 0.125), "no jitter -> centred in its slot");
        Check(Near(ChaosMath.ExtraCarThreshold(3, 0, 4, 0f, 0.0), 0.875), "last car centred in the last slot");
        bool inRange = true;
        Random rng0 = new Random(7);
        for (int k = 0; k < 2000; k++)
        {
            float v = ChaosMath.ExtraCarThreshold(rng0.Next(0, 8), 0, 8, 0.5f, rng0.NextDouble());
            if (v <= 0f || v > 1f) inRange = false;
        }
        Check(inRange, "thresholds stay in (0, 1]");
        Check(ChaosMath.ExtraCarThreshold(0, 0, 0, 0.4f, 0.5) == 1f, "peak 0 is safe");
        Check(ChaosMath.ExtraCarThreshold(0, 0, 6, 0.4f, 0.0) < ChaosMath.ExtraCarThreshold(0, 0, 6, 0.4f, 1.0), "jitter moves arrivals");

        // --- speed wobble ---------------------------------------------------------------------------------
        bool bounded = true, continuous = true; float pn = ChaosMath.SmoothNoise(0f, 42);
        for (float x = 0; x < 50f; x += 0.001f)
        {
            float n = ChaosMath.SmoothNoise(x, 42);
            if (n < -1f || n > 1f) bounded = false;
            if (Math.Abs(n - pn) > 0.01f) continuous = false;
            pn = n;
        }
        Check(bounded, "noise stays in [-1, 1]");
        Check(continuous, "noise is continuous");
        Check(ChaosMath.SmoothNoise(3.3f, 1) != ChaosMath.SmoothNoise(3.3f, 2), "different seeds give different drift");

        // --- intervals ------------------------------------------------------------------------------------
        Check(Near(ChaosMath.NextInterval(10f, 2.5f, 0f, 0f, 0.5), 10), "interval at chaos 0 = start");
        Check(Near(ChaosMath.NextInterval(10f, 2.5f, 1f, 0f, 0.5), 2.5), "interval at chaos 1 = atMax");
        Check(ChaosMath.NextInterval(10f, 2.5f, 1f, 0.3f, 0.0) < ChaosMath.NextInterval(10f, 2.5f, 1f, 0.3f, 1.0), "jitter spreads the interval");
        Check(ChaosMath.NextInterval(0.1f, 0.1f, 0.5f, 0.9f, 0.0) >= 0.25f, "interval has a floor so spawns can't machine-gun");
        Check(ChaosMath.NextInterval(10f, 2.5f, 0.2f, 0f, 0.5) > ChaosMath.NextInterval(10f, 2.5f, 0.8f, 0f, 0.5), "later = more frequent");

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

        // --- input: keyboard and touch must step/throw identically --------------------------------------------
        foreach (var kv in InputParityScenarios.Patterns())
        {
            int frames = InputParityScenarios.FramesFor(kv.Value);
            var kb = InputParityScenarios.RunKeyboard(kv.Value, frames);
            var touch = InputParityScenarios.RunTouch(kv.Value, frames);
            bool same = kb.SameAs(touch);
            Console.WriteLine((same ? "  same  " : "  DIFF  ") + kv.Key + ": keyboard P1 " + kb.Steps(1) + " steps/" + kb.Throws(1) + " throws, P2 " + kb.Steps(2) + "/" + kb.Throws(2)
                              + " | touch P1 " + touch.Steps(1) + "/" + touch.Throws(1) + ", P2 " + touch.Steps(2) + "/" + touch.Throws(2));
            if (!same) Console.WriteLine("        keyboard: " + kb + "\n        touch:    " + touch);
            Check(same, "keyboard == touch (same frames): " + kv.Key);
        }
        var hold = new System.Collections.Generic.List<InputParityScenarios.Press> { InputParityScenarios.P(1, InputParityScenarios.Btn.Up, 5, 300) };
        Check(InputParityScenarios.RunTouch(hold, 320).Steps(1) == 1, "holding a touch button 300 frames = 1 step (like holding W)");

        // virtual keys behave like Unity keys
        var vk = new VirtualKeyState();
        vk.BeginFrame(new[] { Keys.W });
        bool d1 = vk.GetKeyDown(Keys.W);
        vk.BeginFrame(new[] { Keys.W });
        bool d2 = vk.GetKeyDown(Keys.W), h2 = vk.GetKey(Keys.W);
        vk.BeginFrame(null);
        Check(d1 && !d2 && h2 && !vk.GetKey(Keys.W), "virtual key: down once, held, then up");
        vk.Tap(Keys.G); vk.BeginFrame(null);
        bool t1 = vk.GetKeyDown(Keys.G); vk.BeginFrame(null);
        Check(t1 && !vk.GetKey(Keys.G), "virtual tap: one frame down");

        Console.WriteLine(failures == 0 ? "ALL " + checks + " CHECKS PASSED" : failures + " of " + checks + " CHECKS FAILED");
        return failures == 0 ? 0 : 1;
    }
}
