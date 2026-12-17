using System;
using System.Collections.Generic;

// One frame of the world as the bot granny sees it. BotGrannyInput fills it
// from the scene; Tools~/BotTests fills it from a simulation.
internal sealed class BotView
{
    public bool Playing;      // a round is on and she may move
    public bool Recovering;   // knocked back, or held at the start of a round
    public bool CanFire;
    public float X, Y;        // centre of her body
    public float HalfWidth, HalfHeight;
    public float OriginX, OriginY; // where throws leave from (the aim arrow's pivot)
    public float AimDegrees;
    public float StepDistance, StepTime;
    public float NextHop;     // how far the very next step goes, when it isn't StepDistance (a charged cane)
    public float Hop => NextHop > 0 ? NextHop : StepDistance;
    // Extended rules. Speeds in a view are what a player sees: during Slow-Mo
    // everything moves slower, but a step is still a key press away.
    public float WorldSpeed = 1;
    public bool Frozen, Reversed;
    public LaneCar[] Cars = new LaneCar[16];
    public int CarCount;
    public BotTarget[] Targets = new BotTarget[8];
    public int TargetCount;
    public BotShot[] Shots = new BotShot[64];
    public int ShotCount;
}

internal struct BotTarget { public float X, Y; public bool Recovering; }
internal struct BotShot { public int Key; public float X, Y, VX, VY; }

// The bot's decisions. It returns only the buttons a player could press.
internal sealed class BotBrain
{
    private const float ThrowSpeed = 20f;     // BombManager.Speed
    private const float AlignWindow = 0.25f;  // only plan throws that are this close
    private const int Ahead = 45, Behind = 10;

    private readonly BotSettings s;
    private readonly BotNavField nav;
    private readonly Random random;
    private readonly HashSet<int> noticedShots = new HashSet<int>();
    private readonly Dictionary<long, int> bumps = new Dictionary<long, int>();
    private readonly bool[] open = new bool[Ahead + Behind + 1];
    private LaneCar[] seen = new LaneCar[16];
    private float[] misjudge = new float[16];
    private float misjudgeUntil;
    private int seenCount;

    private bool playing, wasRecovering;
    private float shaken, shakenAt; // extra caution after being knocked back, fading
    private float nextDecision, lastDecision, freezeUntil;
    private bool waiting = true;
    private float fireAt = -1, nextThrow;
    private float dodgeAt = -1;
    private BotStep dodgeStep;
    private int dodgeSteps;

    private bool pressed;
    private float pressedX, pressedY, pressedToX, pressedToY;

    private float bestDistance = float.PositiveInfinity, lastProgress;
    private bool bold;

    private bool hasAim;
    private float lastAim, turnRate;
    private int trackedTarget = -1;
    private float trackedX, trackedY, trackedVX, trackedVY;

    private bool sawReversed, pressesReversed;
    private float reversalAt;

    public Action<string> Log;
    public static bool DebugTrace { get; set; } // log every walking decision (tests)
    public int Throws { get; private set; }
    public BotNavField Nav => nav; // tests

    public BotBrain(BotSettings settings, BotNavField nav, int seed)
    {
        s = settings;
        this.nav = nav;
        random = new Random(seed);
    }

    private float Shaken(float now) => Math.Min(0.3f, Math.Max(0, shaken - (now - shakenAt) * 0.02f));

    private float Value() => (float)random.NextDouble();
    private float Range(float min, float max) => min + (max - min) * Value();

    private float Reaction() =>
        Math.Max(0.02f, s.ReactionDelay + Range(-s.ReactionJitter, s.ReactionJitter));

    // A steady pace: the crossing plan counts on stepping exactly this often.
    private const float Frame = 1 / 60f;
    private float StepTime(BotView v) => Math.Max(s.StepInterval, v.StepTime + 0.02f);

    public GrannyButtons Think(BotView v, float now, float dt)
    {
        if (v.Playing && v.Recovering && playing && !wasRecovering)
        {
            // Knocked back mid-round: be more careful for a while.
            shaken = Shaken(now) + 0.12f;
            shakenAt = now;
            Log?.Invoke($"knocked back, caution +{shaken:0.00}s");
        }
        wasRecovering = v.Recovering;
        if (!v.Playing || v.Recovering)
        {
            if (!v.Playing)
            {
                playing = false;
                shaken = 0;
            }
            // Knocked back or held: forget plans and look again once she can move.
            hasAim = false;
            fireAt = dodgeAt = -1;
            pressed = false;
            waiting = true;
            bestDistance = float.PositiveInfinity;
            lastProgress = now;
            nextDecision = Math.Max(nextDecision, now + Reaction());
            return GrannyButtons.None;
        }
        if (!playing)
        {
            playing = true;
            freezeUntil = 0;
            noticedShots.Clear();
            nextThrow = now + s.ThrowGap * Range(0.5f, 1f);
            lastDecision = now;
        }

        if (v.Frozen)
        {
            // Nothing she presses does anything. Start over once she thaws.
            hasAim = false;
            fireAt = dodgeAt = -1;
            pressed = false;
            waiting = true;
            lastProgress = lastDecision = now;
            nextDecision = Math.Max(nextDecision, now + Reaction());
            return GrannyButtons.None;
        }

        TrackAim(v, dt);
        int target = PickTarget(v);
        TrackTarget(v, target, dt);

        GrannyButtons keys = Throw(v, now, target);
        ForgetGoneShots(v);
        keys |= Dodge(v, now);
        if ((keys & ~GrannyButtons.Fire) == 0 && now >= nextDecision) keys |= Walk(v, now);
        return Confuse(v, now, keys);
    }

    // Reversed controls: press the usual keys until it notices, then the
    // opposite ones, now and then forgetting to. When the curse ends it takes
    // as long to switch back.
    private GrannyButtons Confuse(BotView v, float now, GrannyButtons keys)
    {
        if (v.Reversed != sawReversed)
        {
            sawReversed = v.Reversed;
            reversalAt = now + s.ReversalTime;
        }
        if (now >= reversalAt) pressesReversed = sawReversed;
        if (!v.Reversed && !pressesReversed) return keys;
        pressed = false; // a step the wrong way is no sign of a wall
        bool flip = pressesReversed && (keys == GrannyButtons.None || Value() >= s.ReversalSlip);
        return flip ? ReversedKeys.Flip(keys) : keys;
    }

    // ---- Crossing -------------------------------------------------------

    private static GrannyButtons Key(BotStep step)
    {
        switch (step)
        {
            case BotStep.Up: return GrannyButtons.Up;
            case BotStep.Down: return GrannyButtons.Down;
            case BotStep.Left: return GrannyButtons.Left;
            case BotStep.Right: return GrannyButtons.Right;
            default: return GrannyButtons.None;
        }
    }

    private GrannyButtons Press(BotView v, BotStep step, float now, float stepTime)
    {
        float d = v.Hop;
        pressed = true;
        pressedX = v.X;
        pressedY = v.Y;
        pressedToX = v.X + (step == BotStep.Right ? d : step == BotStep.Left ? -d : 0);
        pressedToY = v.Y + (step == BotStep.Up ? d : step == BotStep.Down ? -d : 0);
        nextDecision = now + stepTime - Frame * 0.5f;
        return Key(step);
    }

    private GrannyButtons Walk(BotView v, float now)
    {
        float sinceLast = now - lastDecision;
        lastDecision = now;
        CheckBump(v);
        if (now < freezeUntil) return GrannyButtons.None;

        float step = Math.Max(0.01f, v.StepDistance), hop = Math.Max(0.01f, v.Hop);
        float stepTime = StepTime(v);
        float distance = nav.Distance(v.X, v.Y);
        if (distance < bestDistance - 0.5f)
        {
            bestDistance = distance;
            lastProgress = now;
            if (bold) Log?.Invoke("moving again");
            bold = false;
        }
        float stuckFor = now - lastProgress;
        if (!bold && stuckFor > s.StuckTime)
        {
            bold = true;
            Log?.Invoke($"no progress for {stuckFor:0.0}s at ({v.X:0.0}, {v.Y:0.0}): taking risks");
        }

        // An occasional slip: misjudge how fast the cars are, or freeze.
        float speedScale = 1;
        if (Value() < s.MistakeRate * Math.Min(sinceLast, 0.5f))
        {
            if (Value() < 0.6f) speedScale = 0.55f;
            else
            {
                freezeUntil = now + Range(0.4f, 1.1f);
                return GrannyButtons.None;
            }
        }
        See(v, now, Reaction(), speedScale);
        var body = new BotBody { Y = v.Y, HalfWidth = v.HalfWidth, HalfHeight = v.HalfHeight };
        bool inLane = BotPlanner.InLane(seen, seenCount, v.X, v.HalfWidth);

        BotStep want = nav.BestMove(v.X, v.Y, hop);
        if (want == BotStep.None)
        {
            // Cut off from the goal on the map (or at it): fall back to straight ahead.
            if (distance == 0) return GrannyButtons.None;
            want = nav.Forward > 0 ? BotStep.Right : BotStep.Left;
        }

        if (want == BotStep.Up || want == BotStep.Down)
        {
            // Change rows on the grass, or in a lane only while no car is near.
            var moved = body;
            moved.Y += want == BotStep.Up ? hop : -hop;
            if (!inLane || BotPlanner.SpotHit(seen, seenCount, moved, v.X, 0, stepTime * 3 + s.SafetyMargin,
                    s.PredictRespawn) == BotPlanner.Never)
                return Press(v, want, now, stepTime);
            nextDecision = now + 0.05f;
            return GrannyButtons.None;
        }

        int direction = want == BotStep.Right ? 1 : -1;
        for (int o = -Behind; o <= Ahead; o++)
            open[o + Behind] = nav.Passable(v.X + direction * o * step, v.Y);
        float margin = bold || speedScale < 1 ? 0 : s.SafetyMargin + Shaken(now);
        float tick = stepTime + Frame;
        int firstHop = Math.Max(1, (int)Math.Round(hop / step));
        BotMove move = BotPlanner.PlanAlong(seen, seenCount, body, v.X, direction, step, tick,
            margin, s.PredictRespawn && !bold, open, Behind, s.PlanHorizon, out int progress, out float survived, firstHop);
        if (survived != BotPlanner.Never && margin > 0)
        {
            // Nothing safe with room to spare: look again without the spare room.
            move = BotPlanner.PlanAlong(seen, seenCount, body, v.X, direction, step, tick, 0,
                s.PredictRespawn && !bold, open, Behind, s.PlanHorizon, out progress, out survived, firstHop);
        }

        if (DebugTrace)
        {
            string cars = "";
            for (int i = 0; i < seenCount; i++)
                if (Math.Abs(seen[i].X - v.X) < 8) cars += $" [{i} x{seen[i].X:0.0} y{seen[i].Y:0.0} v{seen[i].VelocityY:0} {(seen[i].Visible ? "" : "hidden")}]";
            Log?.Invoke($"x={v.X:0.0} y={v.Y:0.0} want={want} move={move} prog={progress} surv={survived:0.00} waiting={waiting}{cars}");
        }
        if (move == BotMove.Wait && bold && stuckFor > s.StuckTime * 2 && !inLane)
        {
            // Long stuck on the grass: try another row, then give the road another look.
            BotStep side = Value() < 0.5f ? BotStep.Up : BotStep.Down;
            float sideY = v.Y + (side == BotStep.Up ? hop : -hop);
            if (!nav.Passable(v.X, sideY)) side = side == BotStep.Up ? BotStep.Down : BotStep.Up;
            if (nav.Passable(v.X, v.Y + (side == BotStep.Up ? hop : -hop)))
            {
                lastProgress = now - s.StuckTime;
                Log?.Invoke("sidestep");
                return Press(v, side, now, stepTime);
            }
        }

        if (move == BotMove.Forward && !inLane && !bold && Value() < s.PauseRate * Math.Min(sinceLast, 0.5f))
        {
            freezeUntil = now + Range(0.5f, 1.5f); // dawdle on the grass
            waiting = true;
            return GrannyButtons.None;
        }

        switch (move)
        {
            case BotMove.Forward when waiting:
                // It just saw a gap: take a moment before going for it.
                waiting = false;
                nextDecision = now + Reaction() * Range(0.3f, 0.7f);
                return GrannyButtons.None;
            case BotMove.Forward:
                return Press(v, want, now, stepTime);
            case BotMove.Back:
                waiting = true;
                return Press(v, direction > 0 ? BotStep.Left : BotStep.Right, now, stepTime);
            default:
                waiting = true;
                nextDecision = now + 0.05f;
                return GrannyButtons.None;
        }
    }

    // A step that didn't move her ran into something the map missed: after
    // twice on the same spot, mark it and re-route. Ignored near other grannies.
    private void CheckBump(BotView v)
    {
        if (!pressed) return;
        pressed = false;
        float moved = Math.Abs(v.X - pressedX) + Math.Abs(v.Y - pressedY);
        if (moved >= v.StepDistance * 0.4f) return;
        for (int i = 0; i < v.TargetCount; i++)
            if (Math.Abs(v.Targets[i].X - pressedToX) < 4 && Math.Abs(v.Targets[i].Y - pressedToY) < 5) return;
        long cell = ((long)Math.Round(pressedToX * 2) << 32) ^ (uint)Math.Round(pressedToY * 2);
        bumps.TryGetValue(cell, out int count);
        bumps[cell] = ++count;
        if (count < 2) return;
        Log?.Invoke($"blocked at ({pressedToX:0.0}, {pressedToY:0.0}): re-routing");
        nav.Block(pressedToX, pressedToY);
    }

    // Cars as the bot perceives them: each one's timing a little off, and a car
    // that came back onto the road less than `lag` seconds ago not noticed yet.
    private void See(BotView v, float now, float lag, float speedScale)
    {
        if (seen.Length < v.CarCount)
        {
            seen = new LaneCar[v.CarCount];
            misjudge = new float[v.CarCount];
        }
        if (now >= misjudgeUntil)
        {
            misjudgeUntil = now + Range(0.7f, 1.3f);
            for (int i = 0; i < misjudge.Length; i++) misjudge[i] = Gaussian() * s.JudgementError;
        }
        seenCount = v.CarCount;
        for (int i = 0; i < v.CarCount; i++)
        {
            LaneCar car = v.Cars[i];
            float limit = car.WrapLimit;
            float before = car.Y - car.VelocityY * lag;
            car.Visible = car.Visible && (limit <= 0 || Math.Abs(before) <= limit + car.HalfHeight);
            car.Y -= car.VelocityY * misjudge[i];
            car.VelocityY *= speedScale;
            car.RespawnSpeed *= speedScale;
            seen[i] = car;
        }
    }

    // ---- Throwing -------------------------------------------------------

    private int PickTarget(BotView v)
    {
        int best = -1;
        float bestDistance2 = float.MaxValue;
        for (int i = 0; i < v.TargetCount; i++)
        {
            float dx = v.Targets[i].X - v.X, dy = v.Targets[i].Y - v.Y, d = dx * dx + dy * dy;
            if (d < bestDistance2)
            {
                bestDistance2 = d;
                best = i;
            }
        }
        return best;
    }

    private void TrackAim(BotView v, float dt)
    {
        if (hasAim && dt > 0)
        {
            float delta = ((v.AimDegrees - lastAim) % 360f + 540f) % 360f - 180f;
            float rate = delta / dt;
            turnRate = turnRate == 0 ? rate : turnRate + (rate - turnRate) * 0.3f;
        }
        hasAim = true;
        lastAim = v.AimDegrees;
    }

    private void TrackTarget(BotView v, int target, float dt)
    {
        if (target < 0) return;
        BotTarget t = v.Targets[target];
        float dx = t.X - trackedX, dy = t.Y - trackedY;
        if (trackedTarget != target || dt <= 0 || dx * dx + dy * dy > 25)
        {
            trackedTarget = target;
            trackedVX = trackedVY = 0;
        }
        else
        {
            trackedVX += (dx / dt - trackedVX) * 0.1f;
            trackedVY += (dy / dt - trackedVY) * 0.1f;
        }
        trackedX = t.X;
        trackedY = t.Y;
    }

    private GrannyButtons Throw(BotView v, float now, int target)
    {
        if (fireAt >= 0)
        {
            // The arrow turns once more before this frame's throw leaves.
            if (now < fireAt - 0.008f) return GrannyButtons.None;
            fireAt = -1;
            nextThrow = now + s.ThrowGap * Range(0.8f, 1.25f);
            if (!v.CanFire) return GrannyButtons.None;
            Throws++;
            Log?.Invoke("throw");
            return GrannyButtons.Fire;
        }
        if (target < 0 || v.Targets[target].Recovering || now < nextThrow || !v.CanFire || !hasAim)
            return GrannyButtons.None;

        BotTarget t = v.Targets[target];
        float ax = t.X - v.OriginX, ay = t.Y - v.OriginY;
        float flight = (float)Math.Sqrt(ax * ax + ay * ay) / (ThrowSpeed * v.WorldSpeed) * s.LeadFactor;
        ax += trackedVX * flight;
        ay += trackedVY * flight;
        if (ax * ax + ay * ay > s.ThrowRange * s.ThrowRange) return GrannyButtons.None;

        float targetAngle = (float)(Math.Atan2(ay, ax) * 180 / Math.PI);
        float wait = BotPlanner.TimeToAlign(v.AimDegrees, targetAngle, turnRate);
        if (wait > AlignWindow) return GrannyButtons.None;

        if (Value() > s.ThrowChance)
        {
            nextThrow = now + 0.6f; // let this chance go by
            return GrannyButtons.None;
        }
        fireAt = now + Math.Max(0, wait + Gaussian() * s.AimTimingError);
        return GrannyButtons.None;
    }

    private float Gaussian()
    {
        float u = Math.Max(1e-6f, 1f - Value()), w = Value();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * w));
    }

    // ---- Dodging --------------------------------------------------------

    private GrannyButtons Dodge(BotView v, float now)
    {
        if (dodgeAt >= 0 && now >= dodgeAt)
        {
            float d = v.Hop;
            float toY = v.Y + (dodgeStep == BotStep.Up ? d : -d);
            if (dodgeSteps-- <= 0 || !nav.Passable(v.X, toY))
            {
                dodgeAt = -1;
                return GrannyButtons.None;
            }
            float stepTime = StepTime(v);
            dodgeAt = now + stepTime;
            GrannyButtons key = Press(v, dodgeStep, now, stepTime);
            nextDecision = Math.Max(nextDecision, dodgeAt);
            return key;
        }
        if (s.DodgeChance <= 0 || dodgeAt >= 0) return GrannyButtons.None;
        if (BotPlanner.InLane(v.Cars, v.CarCount, v.X, v.HalfWidth)) return GrannyButtons.None;

        for (int i = 0; i < v.ShotCount; i++)
        {
            BotShot shot = v.Shots[i];
            if (noticedShots.Contains(shot.Key)) continue;
            float t = BotPlanner.ClosestApproach(shot.X, shot.Y, shot.VX, shot.VY, v.X, v.Y, out float miss);
            if (t <= 0 || t > 1.2f || miss > v.HalfHeight + 0.8f || Math.Abs(shot.VX) < Math.Abs(shot.VY)) continue;
            noticedShots.Add(shot.Key);
            if (Value() >= s.DodgeChance) continue;

            // Step off the throw's line, away from where it will pass.
            float side = (v.Y - shot.Y) - shot.VY * t;
            dodgeStep = side >= 0 ? BotStep.Up : BotStep.Down;
            dodgeSteps = 2;
            dodgeAt = now + Reaction() * Range(0.4f, 0.8f);
            return GrannyButtons.None;
        }
        return GrannyButtons.None;
    }

    // Shots that are gone can be noticed again when they come back from the pool.
    private void ForgetGoneShots(BotView v)
    {
        if (noticedShots.Count == 0) return;
        noticedShots.RemoveWhere(key =>
        {
            for (int i = 0; i < v.ShotCount; i++) if (v.Shots[i].Key == key) return false;
            return true;
        });
    }
}
