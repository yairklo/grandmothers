// dotnet run --project Tools~/BotTests
// Exercise the bot's time-to-collision planning and difficulty presets without Unity.
using System;

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
}

// One lane at x = 10: a 4-wide, 8-tall car. The granny is 2 x 3.5 and steps 1 unit.
static LaneCar Car(float y, float vy, bool visible = true) => new LaneCar {
    Visible = visible, X = 10, HalfWidth = 2, Y = y, HalfHeight = 4, VelocityY = vy,
    WrapLimit = 30, RespawnY = vy > 0 ? -30 : 30, RespawnSpeed = Math.Abs(vy)
};
var body = new BotBody { Y = 0, HalfWidth = 1, HalfHeight = 1.75f };
const float Step = 1, StepTime = 0.15f, Margin = 0.2f;

BotMove Decide(float x, LaneCar car, out bool blocked, bool respawn = true) =>
    BotPlanner.Decide(new[] { car }, 1, body, x, 1, Step, StepTime, Margin, respawn, out blocked);

// Lane membership and the steps needed to get through it.
var lane = new[] { Car(-25, 15) };
Check(!BotPlanner.InLane(lane, 1, 6.9f, 1) && BotPlanner.InLane(lane, 1, 7.1f, 1), "lane edge");
Check(BotPlanner.StepsToClear(lane, 1, 6.5f, 1, Step, 1) == 7, "steps across one lane");
Check(BotPlanner.StepsToClear(lane, 1, 11.5f, -1, Step, 1) == 5, "steps back out");
Console.WriteLine("PASS lane geometry");

// Time to collision for a car coming up from below at 15 u/s: reach = 5.75.
float hit = BotPlanner.HitTime(Car(-25, 15), body, 0, 10, false);
Check(Math.Abs(hit - (25 - 5.75f) / 15) < 1e-4, "time to collision");
Check(BotPlanner.HitTime(Car(-25, 15), body, 0, 1, false) == BotPlanner.Never, "outside the window");
Check(BotPlanner.HitTime(Car(10, 15), body, 0, 10, false) == BotPlanner.Never, "car already past");
Check(BotPlanner.HitTime(Car(2, 15), body, 0, 10, false) == 0, "overlapping now");
Check(BotPlanner.HitTime(Car(-25, 15, visible: false), body, 0, 10, false) == BotPlanner.Never, "unseen car");
// Past y = 30 the car comes back at -30: (30-20)/15 + (30-5.75)/15.
float again = BotPlanner.HitTime(Car(20, 15), body, 0, 10, true);
Check(Math.Abs(again - (10f / 15 + 24.25f / 15)) < 1e-4, "respawn predicted");
Check(BotPlanner.HitTime(Car(20, 15), body, 0, 10, false) == BotPlanner.Never, "respawn ignored when careless");
Console.WriteLine("PASS time to collision and respawn prediction");

// Crossing decisions from the kerb at x = 6.5.
Check(Decide(6.5f, Car(-28, 8), out bool blocked) == BotMove.Forward && !blocked, "far car: go");
Check(Decide(6.5f, Car(-10, 15), out blocked) == BotMove.Wait && blocked, "car coming: wait on the kerb");
Check(Decide(6.5f, Car(6, 15), out blocked) == BotMove.Forward, "car passing away: go");
Check(Decide(4.5f, Car(-10, 15), out blocked) == BotMove.Forward && !blocked, "kerb is not yet the lane");
// Halfway across with a car close: two steps back are safe, four forward are not.
Check(Decide(9f, Car(-12, 15), out blocked) == BotMove.Back && blocked, "car close: step back");
// Nearly across: finishing is the way out.
Check(Decide(11.5f, Car(-12, 15), out blocked) == BotMove.Forward, "almost across: finish");
// Car far enough that standing still in the lane is fine for now, but not crossing.
var slow = Car(-14, 4);
Check(Decide(8f, slow, out blocked) == BotMove.Forward || !blocked, "slow car: crossing is fine");
Check(Decide(8f, Car(-11, 7), out blocked) != BotMove.Forward || !blocked, "never walks into a known hit");
Console.WriteLine("PASS wait, step back and go decisions");

// Two overlapping lanes are crossed as one stretch.
var pair = new[] { Car(-28, 8), Car(-12, 15) };
pair[1].X = 15;
Check(BotPlanner.StepsToClear(pair, 2, 6.5f, 1, Step, 1) == 12, "adjacent lanes chain");
Check(BotPlanner.Decide(pair, 2, body, 6.5f, 1, Step, StepTime, Margin, true, out blocked) == BotMove.Wait && blocked,
    "second lane's car blocks the first step");
Console.WriteLine("PASS adjacent lanes");

// The aim arrow: 150 deg/s counter-clockwise.
Check(Math.Abs(BotPlanner.TimeToAlign(0, 30, 150) - 0.2f) < 1e-4, "align ahead");
Check(Math.Abs(BotPlanner.TimeToAlign(30, 0, 150) - 2.2f) < 1e-4, "just missed: a full turn");
Check(Math.Abs(BotPlanner.TimeToAlign(30, 0, -150) - 0.2f) < 1e-4, "clockwise");
Check(Math.Abs(BotPlanner.TimeToAlign(170, -170, 150) - 20f / 150) < 1e-4, "wraps at 180");
Check(BotPlanner.TimeToAlign(0, 10, 0) == BotPlanner.Never, "arrow not turning");
float t = BotPlanner.ClosestApproach(0, 0, 20, 0, 10, 1, out float miss);
Check(Math.Abs(t - 0.5f) < 1e-4 && Math.Abs(miss - 1) < 1e-4, "closest approach");
Console.WriteLine("PASS aim timing");

// Harder bots react faster, err less, aim tighter and are more careful.
BotSettings easy = BotSettings.For(BotLevel.Easy), medium = BotSettings.For(BotLevel.Medium),
    hard = BotSettings.For(BotLevel.Hard);
Check(easy.ReactionDelay > medium.ReactionDelay && medium.ReactionDelay > hard.ReactionDelay, "reaction");
Check(easy.MistakeChance > medium.MistakeChance && medium.MistakeChance > hard.MistakeChance, "mistakes");
Check(easy.AimTimingError > medium.AimTimingError && medium.AimTimingError > hard.AimTimingError, "accuracy");
Check(easy.SafetyMargin < medium.SafetyMargin && medium.SafetyMargin < hard.SafetyMargin, "caution");
Check(BotSettings.TryParse("Hard", out BotLevel level) && level == BotLevel.Hard &&
      !BotSettings.TryParse("insane", out _), "parse levels");
Console.WriteLine("PASS difficulty presets");

// Monte Carlo: a careful bot with perfect perception never steps into a car.
var random = new Random(7);
int crossings = 0, hits = 0;
for (int run = 0; run < 400; run++)
{
    var car = Car(-30 + (float)random.NextDouble() * 60, (random.Next(2) == 0 ? 1 : -1) * (12 + (float)random.NextDouble() * 6));
    float x = 4, clock = 0;
    while (x < 16 && clock < 20)
    {
        BotMove move = BotPlanner.Decide(new[] { car }, 1, body, x, 1, Step, StepTime, Margin, true, out _);
        float dt = move == BotMove.Wait ? 0.05f : StepTime;
        if (move == BotMove.Forward) x += Step;
        if (move == BotMove.Back) x -= Step;
        // Advance the car with wrap-around and check for contact at each frame.
        for (float s = 0; s < dt; s += 1 / 60f)
        {
            car.Y += car.VelocityY / 60f;
            if (Math.Abs(car.Y) > 30) car.Y = car.VelocityY > 0 ? -30 : 30;
            if (Math.Abs(x - car.X) < car.HalfWidth + body.HalfWidth && Math.Abs(car.Y - body.Y) < car.HalfHeight + body.HalfHeight)
            {
                hits++;
                x = 4;
                break;
            }
        }
        clock += dt;
    }
    if (x >= 16) crossings++;
}
Console.WriteLine($"PASS simulation: {crossings}/400 crossed, {hits} hits");
Check(hits == 0 && crossings == 400, "safe crossings");
