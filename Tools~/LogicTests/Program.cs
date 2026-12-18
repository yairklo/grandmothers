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

    private static void CheckRules(string sent, string command, GameRules rules)
    {
        string left = sent;
        GameRules taken = RulesCommand.Take(ref left);
        Check(left == command && taken == rules, "rules: \"" + sent + "\" gave \"" + left + "\", " + taken);
    }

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

        // --- the look of the night -------------------------------------------------------------------------
        NightLook look = new NightLook();
        look.Set(0.05f);
        bool original = look[NightLook.Night] == 0f && look[NightLook.LampsUp] == 0f && look[NightLook.Shadow + 2] == 0f;
        for (int i = NightLook.GroundW; i < NightLook.Haze; i++) original &= look[i] == 1f;
        for (int i = 0; i < 3; i++) original &= look[NightLook.Haze + i] == 0f && look[NightLook.Lift + i] == 0f && look[NightLook.Water + i] == 0f;
        Check(original, "look: full day changes nothing");
        Check(NightLook.IsDay(0f) && NightLook.IsDay(0.97f) && !NightLook.IsDay(0.2f) && !NightLook.IsDay(0.9f), "look: day is around noon");
        look.Set(0.5f);
        Check(look[NightLook.Night] == 1f && look[NightLook.Moon] == 1f && look[NightLook.Sun] == 0f, "look: a moon and every light at midnight");
        Check(look[NightLook.GroundW] < 0.3f && look[NightLook.ActorW] > 0.7f, "look: dark road, readable cars");
        float[] was = new float[NightLook.Count];
        float jump = 0f;
        look.Set(0f);
        for (int i = 0; i < was.Length; i++) was[i] = look[i];
        for (int step = 1; step <= 2000; step++)
        {
            look.Set(step / 2000f);
            for (int i = 0; i < NightLook.MoonY; i++)
            {
                if (i >= NightLook.Shadow && i < NightLook.Shadow + 2) continue; // its strength is zero where it turns
                jump = Math.Max(jump, Math.Abs(look[i] - was[i]));
                was[i] = look[i];
            }
        }
        Check(jump < 0.03f, "look: no sudden step all day (" + jump + ")");
        look.Set(1.5f);
        Check(look[NightLook.Night] == 1f, "look: positions wrap");

        NightPace pace = new NightPace();
        for (int i = 0; i < 200; i++) pace.Count(0.016f, false);
        for (int i = 0; i < 400; i++) pace.Count(0.017f, true);
        Check(!pace.Cheap, "pace: a quick night keeps everything");
        for (int i = 0; i < 400; i++) pace.Count(0.04f, true);
        Check(pace.Cheap, "pace: a slow night drops the extras");
        pace = new NightPace();
        for (int i = 0; i < 200; i++) pace.Count(0.05f, false);
        for (int i = 0; i < 400; i++) pace.Count(0.052f, true);
        Check(!pace.Cheap, "pace: not the night's fault when the day is as slow");

        // --- car following --------------------------------------------------------------------------------
        Check(ChaosMath.FollowSpeed(17f, -3f, 12f) == 17f && ChaosMath.FollowSpeed(17f, 0f, 12f) == 17f, "follow: a car behind doesn't matter");
        Check(ChaosMath.FollowSpeed(17f, 16f, 12f) == 17f, "follow: nor one far ahead");
        Check(ChaosMath.FollowSpeed(17f, 13f, 12f) == 12f, "follow: matches the car ahead");
        Check(Near(ChaosMath.FollowSpeed(17f, 5f, 12f), 9.6), "follow: drops back when too close");
        Check(ChaosMath.FollowSpeed(8f, 13f, 12f) == 8f, "follow: never speeds up");
        Check(ChaosMath.EntryDistance(0f, -40f) == 0f && ChaosMath.EntryDistance(3f, 0f) == 10.5f && ChaosMath.EntryDistance(0f, 12f) == 22.5f,
            "entry: never on top of a car that just drove in or waits outside");

        // --- traffic in waves ---------------------------------------------------------------------------------
        Func<float, float> wave = t => ChaosMath.TrafficWave(t, 20f, 140f, 8f, 40f, 42f);
        Check(wave(-3f) == 0f && wave(20f) == 0f && Near(wave(90f), 0.25) && wave(160f) == 1f && wave(167f) == 1f, "wave: up to the peak");
        Check(Near(wave(188f), 0.25) && wave(208.5f) == 0f && wave(249f) == 0f, "wave: down again and calm");
        Check(Near(wave(320f), 0.25) && Near(wave(395f), 1) && Near(wave(470f), 0, 1e-3), "wave: again and again");
        bool gentle = true;
        for (float t = 0; t < 1200; t += 1f / 60f) if (Math.Abs(wave(t + 1f / 60f) - wave(t)) > 0.0015f) gentle = false;
        Check(gentle, "wave: no steps anywhere, also between two waves");

        // --- rules: the "+x" suffix -------------------------------------------------------------------------
        CheckRules("local", "local", GameRules.Classic);
        CheckRules("local+x", "local", GameRules.Extended);
        CheckRules("bot:easy", "bot:easy", GameRules.Classic);
        foreach (string level in new[] { "easy", "medium", "hard" }) CheckRules("bot:" + level + "+x", "bot:" + level, GameRules.Extended);
        foreach (string room in new[] { "create", "team:random", "team:choose", "team:random:easy", "team:choose:hard", "team:solo", "team:solo:medium" })
        {
            CheckRules(room, room, GameRules.Classic);
            CheckRules(room + "+x", room, GameRules.Extended);
        }
        // the host decides for whoever joins
        CheckRules("join:AB12CD", "join:AB12CD", GameRules.Classic);
        CheckRules("join:AB12CD+x", "join:AB12CD", GameRules.Classic);
        CheckRules("leave", "leave", GameRules.Classic);
        CheckRules("+x", "", GameRules.Classic);
        CheckRules("local+X", "local+X", GameRules.Classic);
        CheckRules(null, null, GameRules.Classic);

        // --- curses: the nearest granny of another side -----------------------------------------------------
        int[] side = { 1, 2, 1, 2, 1, 2 };
        float[] px = { 0f, 40f, 1f, -10f, 2f, 5f }, py = { 0f, 0f, 0f, 0f, 0f, 30f };
        Check(CurseTarget.NearestOpponent(0, 2, side, px, py) == 1, "curse: two players - always the other one");
        Check(CurseTarget.NearestOpponent(1, 2, side, px, py) == 0, "curse: and the other way round");
        Check(CurseTarget.NearestOpponent(0, 6, side, px, py) == 3, "curse: nearest opponent, not a closer teammate");
        Check(CurseTarget.NearestOpponent(5, 6, side, px, py) == 4, "curse: distance counts both axes");
        Check(CurseTarget.NearestOpponent(0, 1, side, px, py) == -1, "curse: nobody else in play");
        Check(CurseTarget.NearestOpponent(0, 3, new[] { 1, 1, 1 }, px, py) == -1, "curse: only teammates - nobody is hit");

        // --- curses: reversed controls ----------------------------------------------------------------------
        bool twice = true;
        for (int i = 0; i < 32; i++)
            if (ReversedKeys.Flip(ReversedKeys.Flip((GrannyButtons)i)) != (GrannyButtons)i) twice = false;
        Check(twice, "reversed twice is normal, for every combination");
        Check(ReversedKeys.Flip(GrannyButtons.Up | GrannyButtons.Left | GrannyButtons.Fire) ==
              (GrannyButtons.Down | GrannyButtons.Right | GrannyButtons.Fire), "reversed: directions flip, throws don't");

        // --- characters -----------------------------------------------------------------------------------
        {
            foreach (GrannyCharacter who in Enum.GetValues(typeof(GrannyCharacter)))
            {
                var p = new CharacterPower(who);
                Check(p.PickupFactor == (who == GrannyCharacter.Shoshana ? CharacterPower.ShoshanaPickups : 1f) &&
                      p.ArrowFactor(5f) == (who == GrannyCharacter.Rosa ? CharacterPower.RosaArrow : 1f) && p.ArrowFactor(90f) == 1f &&
                      p.RecoveryFactor == (who == GrannyCharacter.Tzipora ? CharacterPower.TziporaRecovery : 1f) &&
                      p.CooldownFactor == (who == GrannyCharacter.Pnina ? CharacterPower.PninaCooldown : 1f), who + " has only her own power");
                Check(p.Ready == (who == GrannyCharacter.Mazal), who + ": only the helmet is ready from the start");
                Check(CharacterByte.Who(CharacterByte.Pack(who, true)) == who && CharacterByte.Ready(CharacterByte.Pack(who, true)) &&
                      CharacterByte.Who(CharacterByte.Pack(who, false)) == who && !CharacterByte.Ready(CharacterByte.Pack(who, false)), who + " fits her byte");
                Check(CharacterByte.Who(CharacterByte.Pack(who, true, true)) == who && CharacterByte.Bot(CharacterByte.Pack(who, true, true)) &&
                      CharacterByte.Ready(CharacterByte.Pack(who, true, true)) && !CharacterByte.Bot(CharacterByte.Pack(who, true)), who + " played by a bot");
            }
            Check(Enum.GetValues(typeof(GrannyCharacter)).Length == CharacterPower.Count, "character count");
            Check(CharacterByte.Valid(-1) == GrannyCharacter.Shoshana && CharacterByte.Valid(6) == GrannyCharacter.Shoshana &&
                  CharacterByte.Who(7) == GrannyCharacter.Shoshana, "unknown characters are the original granny");

            var zelda = new CharacterPower(GrannyCharacter.Zelda);
            zelda.Tick(7.9f);
            Check(zelda.Hop(1f) == 1f, "cane: not before 8 seconds");
            zelda.Tick(0.2f);
            Check(zelda.Ready && zelda.Hop(1f) == 2f && zelda.Hop(1.7f) == 2f && zelda.Hop(3f) == 3f, "cane: the longer hop counts, never both");
            zelda.Hopped(3f);
            Check(zelda.Ready, "cane: kept when the pickup did the work");
            zelda.Hopped(1f);
            Check(!zelda.Ready && zelda.Hop(1f) == 1f, "cane: one hop only");
            zelda.Tick(8f);
            Check(zelda.Ready, "cane: again after 8 seconds");
            zelda.Reset(GrannyCharacter.Zelda);
            Check(!zelda.Ready, "cane: starts over with the round");

            var pnina = new CharacterPower(GrannyCharacter.Pnina);
            string thrown = "";
            foreach (int pickup in new[] { 1, 1, 5, 1, 1, 1, 1 }) { thrown += pnina.Throws(pickup); pnina.Threw(pickup); }
            Check(thrown == "1152112", "bag: every third throw is a pair, a fan stays a fan: " + thrown);

            var mazal = new CharacterPower(GrannyCharacter.Mazal);
            Check(mazal.TryHelmet() && !mazal.Ready && !mazal.TryHelmet(), "helmet: one car");
            mazal.Knocked();
            Check(mazal.Ready && mazal.TryHelmet() && !mazal.TryHelmet(), "helmet: a new one after she was sent back");
            mazal.Reset(GrannyCharacter.Mazal);
            Check(mazal.TryHelmet(), "helmet: new every round");
            Check(!new CharacterPower(GrannyCharacter.Rosa).TryHelmet(), "nobody else has a helmet");
            var rosa = new CharacterPower(GrannyCharacter.Rosa);
            rosa.Knocked();
            Check(!rosa.Ready && !rosa.TryHelmet(), "nor gets one by falling");

            GrannyCharacter S = GrannyCharacter.Shoshana, Z = GrannyCharacter.Zelda, R = GrannyCharacter.Rosa;
            var cast = new GrannyCharacter[8];
            cast[1] = Z;
            Check(CharacterPicks.Resolve(0, Z, cast, 3, true) == Z, "both sides may play the same one");
            Check(CharacterPicks.Resolve(2, S, cast, 7, true) == Z, "a teammate with the same one gets the first free one");
            cast[2] = R;
            Check(CharacterPicks.Resolve(2, S, cast, 7, true) == R, "taken: she stays who she was");
            Check(CharacterPicks.Resolve(2, S, cast, 6, true) == S, "free again once the teammate left");
            Check(CharacterPicks.Resolve(1, S, new GrannyCharacter[8], 3, false) == S, "outside teams anything goes");
            for (int slot = 2; slot < 8; slot += 2) cast[slot] = CharacterPicks.Resolve(slot, S, cast, 0x55, true);
            Check(cast[0] != cast[2] && cast[2] != cast[4] && cast[4] != cast[6] && cast[0] != cast[4] && cast[0] != cast[6] && cast[2] != cast[6],
                "four teammates who all want the same one end up different");

            var gate = new StepGate();
            const GrannyButtons Up = GrannyButtons.Up, Fire = GrannyButtons.Fire;
            Check(gate.Pass(Up, 0f) == Up, "the first step goes at once");
            Check(gate.Pass(Up, 0.02f) == 0 && gate.Pass(GrannyButtons.Left | Fire, 0.04f) == Fire, "steps too soon wait, a throw does not");
            Check(gate.Pass(0, 0.09f) == 0 && gate.Pass(0, 0.1f) == GrannyButtons.Left, "only the latest early step is taken, when the gap ends");
            Check(gate.Pass(0, 0.5f) == 0, "nothing left over after a burst");
            int steps = 0;
            for (int frame = 0; frame < 60; frame++) if (gate.Pass(Up, 1 + frame / 60f) != 0) steps++; // a step every frame for a second
            Check(steps == 10, "a press every frame gives ten steps a second, got " + steps);
            steps = 0;
            for (int tap = 0; tap < 8; tap++) if (gate.Pass(Up, 3 + tap * 0.125f) != 0) steps++;
            Check(steps == 8, "eight taps a second all count");

            var guest = new GuestInput();
            Check(guest.Character == -1 && guest.Accept("Char4") && guest.Character == 4 && guest.Take() == GrannyButtons.None, "a guest's wish");
            Check(!guest.Accept("Char6") && !guest.Accept("Char-") && guest.Character == 4, "no such character");
            guest.Clear();
            Check(guest.Character == 4, "the wish outlives a round");
        }

        Console.WriteLine(failures == 0 ? "ALL " + checks + " CHECKS PASSED" : failures + " of " + checks + " CHECKS FAILED");
        return failures == 0 ? 0 : 1;
    }
}
