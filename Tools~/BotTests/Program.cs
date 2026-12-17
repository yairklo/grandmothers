// dotnet run --project Tools~/BotTests
// Exercise the bot's planning, walking map and difficulty presets without Unity,
// then let it play rounds on a model of the real field.
using System;
using System.Collections.Generic;
using System.Linq;

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
}

// One lane at x = 10: a 4-wide, 8-tall car. The granny is 2 x 3.5 and steps 1 unit.
static LaneCar Car(float y, float vy, float x = 10) => new LaneCar {
    Visible = true, X = x, HalfWidth = 2, Y = y, HalfHeight = 4, VelocityY = vy,
    WrapLimit = 30, RespawnY = vy > 0 ? -30 : 30, RespawnSpeed = Math.Abs(vy)
};
var body = new BotBody { Y = 0, HalfWidth = 1, HalfHeight = 1.75f };
const float Step = 1, StepTime = 0.15f, Margin = 0.1f;
var allOpen = Enumerable.Repeat(true, 56).ToArray();

BotMove Plan(float x, LaneCar[] cars, out int progress, bool[] open = null) =>
    BotPlanner.PlanAlong(cars, cars.Length, body, x, 1, Step, StepTime, Margin, true, open ?? allOpen, 10, 4f,
        out progress, out _);

// Time to collision for a car coming up from below at 15 u/s: reach = 5.75.
float hit = BotPlanner.HitTime(Car(-25, 15), body, 0, 10, false);
Check(Math.Abs(hit - (25 - 5.75f) / 15) < 1e-4, "time to collision");
Check(BotPlanner.HitTime(Car(-25, 15), body, 0, 1, false) == BotPlanner.Never, "outside the window");
Check(BotPlanner.HitTime(Car(10, 15), body, 0, 10, false) == BotPlanner.Never, "car already past");
Check(BotPlanner.HitTime(Car(2, 15), body, 0, 10, false) == 0, "overlapping now");
float again = BotPlanner.HitTime(Car(20, 15), body, 0, 10, true);
Check(Math.Abs(again - (10f / 15 + 24.25f / 15)) < 1e-4, "respawn predicted");
Check(BotPlanner.HitTime(Car(20, 15), body, 0, 10, false) == BotPlanner.Never, "respawn ignored when careless");
Console.WriteLine("PASS time to collision and respawn prediction");

Check(Plan(6.5f, new[] { Car(-28, 8) }, out _) == BotMove.Forward, "far car: go");
Check(Plan(6.5f, new[] { Car(-8, 15) }, out _) == BotMove.Wait, "car about to pass: wait on the kerb");
Check(Plan(9f, new[] { Car(-12, 15) }, out _) == BotMove.Back, "car close mid-lane: step back");
Check(Plan(11.5f, new[] { Car(-12, 15) }, out _) == BotMove.Forward, "almost across: finish");
// The old bug: four lanes closer together than a car is wide, never all clear at
// once. She must work across them, standing between cars as they pass.
var road = new[] { Car(-20, 14, 10), Car(12, -16, 15.3f), Car(-2, 13, 20.6f), Car(25, -17, 25.9f) };
Check(Plan(6.5f, road, out int progress) != BotMove.Back && progress > 0, "a busy road still has a way across");
// A wall two steps ahead stops the plan there.
var walled = (bool[])allOpen.Clone();
walled[12] = false;
Plan(0, new LaneCar[0], out progress, walled);
Check(progress == 1, "plans stop at walls");
Console.WriteLine("PASS crossing plans");

// Arrow timing.
Check(Math.Abs(BotPlanner.TimeToAlign(0, 30, 150) - 0.2f) < 1e-4, "align ahead");
Check(Math.Abs(BotPlanner.TimeToAlign(30, 0, 150) - 2.2f) < 1e-4, "just missed: a full turn");
Check(Math.Abs(BotPlanner.TimeToAlign(30, 0, -150) - 0.2f) < 1e-4, "clockwise");
Check(Math.Abs(BotPlanner.TimeToAlign(170, -170, 150) - 20f / 150) < 1e-4, "wraps at 180");
float t = BotPlanner.ClosestApproach(0, 0, 20, 0, 10, 1, out float miss);
Check(Math.Abs(t - 0.5f) < 1e-4 && Math.Abs(miss - 1) < 1e-4, "closest approach");
Console.WriteLine("PASS aim timing");

// The walking map routes the yellow granny through the bridge gap.
BotNavField Map(int id) => new BotNavField(id == 2 ? 45.5f : -45.4f, id == 2 ? -9.7f : -9.1f, 1, -52, 52, -32, 32,
    FieldSim.Goal(id), id == 2 ? -1 : 1, (x, y) => FieldSim.Blocked(x, y, 0.2f),
    x => FieldSim.LaneX.Any(l => Math.Abs(x - (l - 0.477f)) < 2.297f + 1));
var map = Map(2);
Check(!map.Passable(0, -9.7f) && map.Passable(0, -0.7f), "river walled, bridge open");
float sx = 45.5f, sy = -9.7f;
var route = new List<(float, float)>();
for (int i = 0; i < 300 && map.Distance(sx, sy) > 0; i++)
{
    BotStep s = map.BestMove(sx, sy);
    Check(s != BotStep.None, "route continues");
    if (s == BotStep.Left) sx -= 1; else if (s == BotStep.Right) sx += 1; else if (s == BotStep.Up) sy += 1; else sy -= 1;
    Check(!FieldSim.Blocked(sx, sy), "route stays off scenery");
    route.Add((sx, sy));
}
Check(map.Distance(sx, sy) == 0 && route.Any(p => p.Item1 > -4.7f && p.Item1 < 3.1f), "route reaches the flag over the bridge");
Check(route.Where(p => FieldSim.LaneX.Any(l => Math.Abs(p.Item1 - (l - 0.477f)) < 3.3f)).Select(p => p.Item2).Distinct().Count() <= 2,
    "rows change on the grass, not in the lanes");
map.Block(10.5f, -0.7f);
Check(!map.Passable(10.5f, -0.7f) && map.Distance(11.5f, -0.7f) < BotNavField.Unreachable, "re-routes around a bump");
Console.WriteLine($"PASS walking map: {route.Count} steps from start to flag via the bridge");

if (args.Length > 0 && args[0] == "brawl")
{
    foreach (int each in new[] { 1, 2, 4 })
    foreach (float gap in each == 1 ? new[] { 0f } : new[] { 1f, 3f })
    foreach (float error in each == 1 ? new[] { 0f } : new[] { 0f, .02f, .04f })
    foreach (float dodge in new[] { 0f, .6f })
        Duel.Brawl(Enum.Parse<BotLevel>(args[1]), each, each, int.Parse(args[2]), gap, error, dodge, Map);
    return;
}
if (args.Length > 0 && args[0] == "balance")
{
    foreach (BotLevel level in args.Length > 1 ? new[] { Enum.Parse<BotLevel>(args[1]) } : new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard })
        Duel.Balance(level, args.Length > 2 ? int.Parse(args[2]) : 100, Map);
    return;
}

BotSettings easy = BotSettings.For(BotLevel.Easy), medium = BotSettings.For(BotLevel.Medium),
    hard = BotSettings.For(BotLevel.Hard);
Check(easy.ReactionDelay > medium.ReactionDelay && medium.ReactionDelay > hard.ReactionDelay, "reaction");
Check(easy.JudgementError > medium.JudgementError && medium.JudgementError > hard.JudgementError, "judgement");
Check(easy.MistakeRate > medium.MistakeRate && medium.MistakeRate > hard.MistakeRate, "mistakes");
Check(easy.PauseRate > medium.PauseRate && medium.PauseRate > hard.PauseRate, "dawdling");
Check(easy.AimTimingError > medium.AimTimingError && medium.AimTimingError > hard.AimTimingError, "accuracy");
Check(easy.SafetyMargin < medium.SafetyMargin && medium.SafetyMargin < hard.SafetyMargin, "caution");
Check(BotSettings.TryParse("Hard", out BotLevel parsed) && parsed == BotLevel.Hard && !BotSettings.TryParse("x", out _), "parse");
Console.WriteLine("PASS difficulty presets");

// Throwing: an opponent in range gets a throw once the arrow comes round.
{
    var brain = new BotBrain(medium, Map(2), 3);
    var view = new BotView { Playing = true, CanFire = true, X = 20, Y = -1, OriginX = 20, OriginY = -0.7f,
        HalfWidth = 1, HalfHeight = 1.75f, StepDistance = 1, TargetCount = 1 };
    view.Targets[0] = new BotTarget { X = -5, Y = -1 };
    int fired = 0;
    for (int frame = 0; frame < 60 * 20; frame++)
    {
        view.AimDegrees = (frame * 150f / 60) % 360;
        if ((brain.Think(view, frame / 60f, 1 / 60f) & GrannyButtons.Fire) == 0) continue;
        fired++;
        float aim = view.AimDegrees * (float)Math.PI / 180;
        Check(Math.Cos(aim) < 0, "throws towards the target");
    }
    Check(fired >= 4, "throws at an opponent in range: " + fired);
    Console.WriteLine($"PASS throws: {fired} in 20 s at an opponent 25 units away");
}

// If the map misses the scenery entirely, bumping into it still finds the bridge.
{
    var blind = new BotNavField(45.5f, -9.7f, 1, -52, 52, -32, 32, FieldSim.Goal(2), -1, (x, y) => false, null);
    var times = new List<float>();
    for (int round = 0; round < 5; round++)
    {
        var sim = new FieldSim(2, 77 + round);
        var brain = new BotBrain(BotSettings.For(BotLevel.Hard), round == 0 ? blind :
            new BotNavField(45.5f, -9.7f, 1, -52, 52, -32, 32, FieldSim.Goal(2), -1, (x, y) => false, null), round);
        var view = new BotView();
        while (!sim.Won && sim.Time < 300)
        {
            sim.Fill(view);
            sim.Step(brain.Think(view, sim.Time, 1 / 60f), 1 / 60f);
        }
        Check(sim.Won, "crosses with a blind map");
        times.Add(sim.Time);
    }
    Console.WriteLine($"PASS blind map: finds the bridge by bumping, {times.Average():0}s on average");
}

// ---- Extended rules: extra cars, powers and curses ------------------------

// A car that was blown up is no obstacle, though its lane is still a lane.
{
    var gone = Car(-12, 15);
    gone.Visible = false;
    Check(Plan(9f, new[] { gone }, out _) == BotMove.Forward, "exploded cars are ignored");
    Check(BotPlanner.InLane(new[] { gone }, 1, 9f, 1), "its lane is still a lane");
}

// Turbo Hops: a map of single steps routes 1.7-unit hops over the bridge too.
{
    var hopMap = Map(2);
    float hx = 45.5f, hy = -9.7f;
    int hops = 0;
    while (hopMap.Distance(hx, hy) > 0 && hops < 200)
    {
        BotStep s = hopMap.BestMove(hx, hy, 1.7f);
        Check(s != BotStep.None, $"hops continue from ({hx:0.0}, {hy:0.0})");
        if (s == BotStep.Left) hx -= 1.7f; else if (s == BotStep.Right) hx += 1.7f; else if (s == BotStep.Up) hy += 1.7f; else hy -= 1.7f;
        Check(hopMap.Passable(hx, hy), "lands on open ground");
        hops++;
    }
    Check(hops < route.Count, "hops are quicker than steps");
    Console.WriteLine($"PASS exploded cars and Turbo Hops: {hops} hops to the flag");
}

// Frozen: no presses, and no wall "found" on the spot she couldn't leave.
// Reversed: the wrong way at first, then mostly the right one, and the same again when it ends.
{
    var brain = new BotBrain(hard, Map(2), 5);
    var view = new BotView { Playing = true, X = 45.5f, Y = -9.7f, HalfWidth = 1, HalfHeight = 1.75f, StepDistance = 1 };
    float now = 0;
    (int right, int wrong) Press(float seconds)
    {
        int right = 0, wrong = 0;
        for (float end = now + seconds; now < end; now += 1 / 60f)
        {
            // Her best step from here is up towards the bridge row, or left.
            GrannyButtons keys = brain.Think(view, now, 1 / 60f) & ~GrannyButtons.Fire;
            if (keys == GrannyButtons.None) continue;
            BotStep best = brain.Nav.BestMove(view.X, view.Y);
            GrannyButtons want = best == BotStep.Up ? GrannyButtons.Up : best == BotStep.Down ? GrannyButtons.Down
                : best == BotStep.Left ? GrannyButtons.Left : GrannyButtons.Right;
            if ((view.Reversed ? ReversedKeys.Flip(keys) : keys) == want) right++; else wrong++;
            view.X = view.X > 45.5f ? 45 : 46; // moved, so no bump
        }
        return (right, wrong);
    }
    view.Frozen = true;
    Check(Press(3) == (0, 0), "frozen: no presses");
    view.Frozen = false;
    var (free, strayed) = Press(5);
    Check(free > 10 && strayed == 0, $"thawed: walks on ({free} right, {strayed} wrong)");
    view.Reversed = true;
    var early = Press(hard.ReversalTime - 0.1f);
    Check(early.right == 0 && early.wrong > 0, $"cursed: the wrong way at first ({early})");
    Press(0.2f);
    var late = Press(6);
    Check(late.right > late.wrong * 4 && late.wrong >= 0, $"cursed: learns the opposite keys ({late})");
    view.Reversed = false;
    var after = Press(hard.ReversalTime - 0.1f);
    Check(after.right == 0 && after.wrong > 0, $"curse over: still pressing the opposite keys ({after})");
    Press(0.2f);
    var (well, badly) = Press(5);
    Check(well > 10 && badly == 0, $"back to normal ({well} right, {badly} wrong)");
    Console.WriteLine($"PASS freeze and reversed controls: {early.wrong} wrong steps before adapting, {late.right}/{late.right + late.wrong} right after");
}
Check(easy.ReversalTime > medium.ReversalTime && medium.ReversalTime > hard.ReversalTime &&
      easy.ReversalSlip > medium.ReversalSlip && medium.ReversalSlip > hard.ReversalSlip, "reversal presets");

// Rounds under Extended conditions. Without a limit for the median, a round
// may also be a draw after ten minutes.
void PlayExtended(string name, int extraCars, float traffic, Action<FieldSim> each, float? slowest)
{
    foreach (BotLevel level in new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard })
    {
        var times = new List<float>();
        int hits = 0, unfinished = 0;
        for (int round = 0; round < 20; round++)
        {
            var sim = new FieldSim(round % 2 + 1, 5000 * round + (int)level, extraCars) { TrafficSpeed = traffic };
            var brain = new BotBrain(BotSettings.For(level), Map(sim.Id), round * 11 + 3);
            var view = new BotView();
            while (!sim.Won && sim.Time < 600)
            {
                each?.Invoke(sim);
                sim.Fill(view);
                sim.Step(brain.Think(view, sim.Time, 1 / 60f), 1 / 60f);
            }
            if (!sim.Won) unfinished++;
            times.Add(sim.Time);
            hits += sim.Hits;
        }
        times.Sort();
        Console.WriteLine($"extended, {name}, {level,-6}: median {times[10]:0}s, slowest {times[19]:0}s, {hits / 20f:0.0} hits per round, {unfinished} unfinished");
        if (slowest == null) continue;
        Check(unfinished == 0, $"{name}: {level} always finishes");
        Check(times[10] < slowest, $"{name}: {level} median below {slowest}s");
    }
}
// How hard the road is over one whole wave: crossings that begin at every half minute.
foreach (BotLevel level in new[] { BotLevel.Medium, BotLevel.Hard })
{
    string line = $"crossing time by start of the crossing, {level}:";
    for (int start = 0; start < 240; start += 30)
    {
        var took = new List<float>();
        for (int round = 0; round < 20; round++)
        {
            var sim = new FieldSim(round % 2 + 1, 7000 + round, 6);
            var brain = new BotBrain(BotSettings.For(level), Map(sim.Id), round + 5);
            var view = new BotView();
            while (!sim.Won && sim.Time < start + 400)
            {
                sim.BuildUp();
                sim.Fill(view);
                sim.Step(sim.Time < start + 4 ? GrannyButtons.None : brain.Think(view, sim.Time, 1 / 60f), 1 / 60f);
            }
            took.Add(sim.Time - start - 4);
        }
        took.Sort();
        line += $"  {start}s (level {FieldSim.Level(start + 4):0.0}): {took[10]:0}s/{took[18]:0}s";
    }
    Console.WriteLine(line + "  (median/worst tenth)");
}
PlayExtended("no powers", 0, 1, null, 120);
PlayExtended("traffic build-up", 6, 1, sim => sim.BuildUp(), 120);
PlayExtended("turbo hops", 6, 1, sim => { sim.BuildUp(); sim.Hop = sim.Time % 20 < 8 ? 1.7f : 1; }, 100);
PlayExtended("slow-mo", 6, 1, sim => { sim.BuildUp(); sim.WorldSpeed = sim.Time % 15 < 5 ? 0.5f : 1; }, 100);
// A freeze and a reversal by turns, one every 30 s: more than the pickup table gives even late in a round.
PlayExtended("a curse every 30 s", 6, 1, sim =>
{
    sim.BuildUp();
    float phase = sim.Time % 60;
    sim.Frozen = phase >= 15 && phase < 18;
    sim.Reversed = phase >= 45 && phase < 51;
}, 200);
PlayExtended("car buster", 6, 1, sim => { sim.BuildUp(); if (sim.Time % 3 < 1 / 60f) sim.Explode((int)(sim.Time / 3) % 10); }, 120);
{
    // Forty minutes of traffic waves with cars blown up now and then: no car ever on top of another.
    float closest = float.PositiveInfinity;
    for (int seed = 0; seed < 4; seed++)
    {
        var sim = new FieldSim(1, 900 + seed, 6);
        while (sim.Time < 600)
        {
            sim.BuildUp();
            if (sim.Time % 7 < 1 / 60f) sim.Explode((int)(sim.Time / 7) % 10);
            sim.Step(GrannyButtons.None, 1 / 60f);
            closest = Math.Min(closest, sim.Closest());
        }
    }
    Console.WriteLine($"traffic waves: cars of one lane are never closer than {closest:0.00} from middle to middle");
    Check(closest >= 9.2f, "cars never overlap");
}
Console.WriteLine("PASS simulated Extended rounds");
// For information: the peak from the first second on, which the game only reaches after 6 minutes.
PlayExtended("constant peak traffic", 6, 1.4f, null, null);

// Paired 10-minute stress samples. Simulated peak traffic from launch isolates
// movement effects. These schedules measure sensitivity, not pickup frequency.
foreach (BotLevel level in new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard })
foreach (int side in new[] { 1, 2 })
foreach (bool combo in new[] { false, true })
{
    int wins = 0, bridges = 0, hits = 0;
    float distance = 0;
    const int samples = 4;
    for (int seed = 0; seed < samples; seed++)
    {
        var sim = new FieldSim(side, 3109 + seed, 6) { TrafficSpeed = 1.4f };
        var brain = new BotBrain(BotSettings.For(level), Map(side), seed + 7);
        var view = new BotView();
        float sign = side == 1 ? 1 : -1;
        bool across = false;
        while (!sim.Won && sim.Time < 600)
        {
            float phase = sim.Time % 60;
            if (combo)
            {
                sim.Hop = phase < 8 ? 1.7f : 1f;
                sim.WorldSpeed = phase < 5 ? .5f : 1f;
                sim.Frozen = phase >= 30 && phase < 33;
                sim.Reversed = phase >= 30 && phase < 36;
            }
            sim.Fill(view);
            sim.Step(brain.Think(view, sim.Time, 1 / 60f), 1 / 60f);
            if (!across && sign * sim.X >= 5) { bridges++; across = true; }
            if (sign * sim.X <= -5) across = false;
        }
        hits += sim.Hits;
        if (sim.Won) wins++;
        else distance += Math.Abs(FieldSim.Goal(side) - sim.X);
    }
    Console.WriteLine($"PEAK {level} P{side} combo={combo} wins={wins}/{samples} crossings={bridges} hits={hits} remainingX={distance:0.0}");
}

// Play rounds on the model field with the human idle, as reported.
int rounds = args.Length > 0 ? int.Parse(args[0]) : 60;
var targets = new Dictionary<BotLevel, (float, float)> {
    [BotLevel.Easy] = (60, 90), [BotLevel.Medium] = (40, 60), [BotLevel.Hard] = (25, 40) };
foreach (int id in new[] { 2, 1 })
foreach (BotLevel level in (Environment.GetEnvironmentVariable("BOT_LEVEL") is string only ? new[] { Enum.Parse<BotLevel>(only) } : new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard }))
{
    var times = new List<float>();
    int hits = 0, unfinished = 0;
    for (int round = 0; round < rounds; round++)
    {
        if (Environment.GetEnvironmentVariable("BOT_ROUND") is string pick && int.Parse(pick) != round) continue;
        var sim = new FieldSim(id, 1000 * round + (int)level);
        var settings = BotSettings.For(level);
        if (Environment.GetEnvironmentVariable("BOT_PERFECT") == "1") { settings.JudgementError = 0; settings.MistakeRate = 0; }
        var brain = new BotBrain(settings, Map(id), round * 7 + 1);
        var view = new BotView();
        const float dt = 1 / 60f;
        BotBrain.DebugTrace = FieldSim.Trace; if (FieldSim.Trace) brain.Log = m => Console.WriteLine($"  [{sim.Time:0.0}] {m}");
        float nextPrint = 0;
        while (!sim.Won && sim.Time < 300)
        {
            if (FieldSim.Trace && sim.Time >= nextPrint) { Console.WriteLine($"  t={sim.Time:0} x={sim.X:0.0} y={sim.Y:0.0}"); nextPrint += 5; }
            sim.Fill(view);
            sim.Step(brain.Think(view, sim.Time, dt), dt);
        }
        if (sim.Won) times.Add(sim.Time); else { unfinished++; Console.WriteLine($"  unfinished: round {round} at x={sim.X:0.0} y={sim.Y:0.0}"); }
        hits += sim.Hits;
    }
    times.Sort();
    float Q(float q) => times.Count == 0 ? float.NaN : times[(int)Math.Min(times.Count - 1, q * times.Count)];
    var (lo, hi) = targets[level];
    Console.WriteLine($"{(id == 2 ? "yellow" : "purple")} {level,-6}: median {Q(.5f):0}s (p10 {Q(.1f):0}, p90 {Q(.9f):0}), " +
                      $"{(float)hits / rounds:0.0} hits per round, {unfinished} unfinished; target {lo}-{hi}s");
    Check(unfinished == 0, $"{level} always finishes");
    Check(Q(.5f) >= lo * 0.85f && Q(.5f) <= hi * 1.1f, $"{level} median crossing time in range");
    Check(hits > 0, $"{level} gets hit now and then");
}
Console.WriteLine("PASS simulated rounds");

// The charged cane: a plan whose next move covers two spots.
{
    var kerb = new[] { Car(-9.3f, 15, 9) };
    BotMove one = BotPlanner.PlanAlong(kerb, 1, body, 5.4f, 1, 1, .2f, 0, true, allOpen, 10, 1f, out int far1, out _);
    BotMove two = BotPlanner.PlanAlong(new LaneCar[0], 0, body, 5.4f, 1, 1, .2f, 0, true, allOpen, 10, 1f, out int far2, out _, 2);
    BotPlanner.PlanAlong(new LaneCar[0], 0, body, 5.4f, 1, 1, .2f, 0, true, allOpen, 10, 1f, out int plain, out _);
    Check(two == BotMove.Forward && far2 == plain + 1, $"a long first hop gets one spot further: {far2} and {plain}");
    Check(one != BotMove.Back || far1 <= 0, "plans stay consistent");
}
// A few duels between characters. The full table: -- balance
Duel.Balance(BotLevel.Medium, 4, Map);
Console.WriteLine("PASS duels between characters");
