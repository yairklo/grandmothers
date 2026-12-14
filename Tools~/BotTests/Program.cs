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
