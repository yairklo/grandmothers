// dotnet run --project Tools~/OnlineTests
// Exercise the production wire format and playback clock without a Unity player.
using System;
using System.Text;
using static WorldSnapshot;

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
}

var input = new GuestInput();
for (int i = 1; i < 32; i++)
{
    var press = (GrannyButtons)i;
    Check(input.Accept(GuestInput.Encode(press)) && input.Take() == press, "button combination");
}
Check(input.Accept("L") && input.Accept("L") && input.Accept("UFire"), "queued presses");
input.BeginFrame();
Check(input.Take() == GrannyButtons.Left && input.Take() == GrannyButtons.Left &&
      input.Take() == (GrannyButtons.Up | GrannyButtons.Fire) && input.Take() == GrannyButtons.None, "one step per press");
Check(input.Accept("Start") && input.Start && input.Accept("Restart") && input.Restart, "round requests");
input.BeginFrame();
Check(!input.Start && !input.Restart && input.Accept(".") && !input.Accept("FireFire") &&
      !input.Accept("LL") && !input.Accept("=AAAA") && input.Take() == GrannyButtons.None, "input validation");
for (int i = 0; i < 32; i++) Check(input.Accept("U"), "burst");
Check(!input.Accept("U"), "bounded queue");
input.Clear();
Check(input.Take() == GrannyButtons.None, "no stale movement on restart");
Console.WriteLine("PASS controls, simultaneous fire, queued steps and start/restart requests");

var world = new WorldSnapshot { time = 1, phase = MatchPhase.Play, purpleWins = 7, yellowWins = 2 };
world.screens[0] = -1;
world.screens[1] = .45f;
world.players[1] = new Player {
    position = new Point(-45.4f, 2), aim = new Point(1, -2), angle = 357.65f, opacity = .5f,
    flipped = true, recovering = true, shooting = true, pointerVisible = true, bombHit = true
};
for (int i = 0; i < world.cars.Length; i++)
    world.cars[i] = new Entity { position = new Point(i, -30), sprite = i };
for (int i = 0; i < world.shots.Length; i++)
    world.shots[i] = new Entity { active = true, position = new Point(i, -i), sprite = i % 7, angle = 3 * i };

string packet = world.Encode(true);
int size = Encoding.ASCII.GetByteCount(packet);
Check(size < 512 && packet[0] == '!', "packet budget");
var frame = Decode(packet, 10, 7);
var player = frame.players[1];
Check(frame.screens[0] == -1 && frame.screens[1] == .45f && frame.purpleWins == 7 && frame.yellowWins == 2, "UI state");
Check(player.flipped && player.recovering && player.shooting && player.pointerVisible && player.bombHit &&
      player.position.x == -45.4f && player.aim.y == -2 && player.angle == 357.65f &&
      Math.Abs(player.opacity - .5f) < .002f, "granny pose");
for (int i = 0; i < frame.shots.Length; i++)
    Check(frame.shots[i].active && frame.shots[i].position.y == -i && frame.shots[i].angle == 3 * i &&
          frame.shots[i].sprite == i % 7, "projectile pool");
Check(Decode(packet, 9, 7) == null && Decode(packet, 10, 6) == null, "unknown sprite");
Check(Decode("=oops!", 10, 7) == null && Decode(packet[..^4], 10, 7) == null, "invalid or truncated data");
world.time = float.NaN;
Check(Decode(world.Encode(false), 10, 7) == null, "invalid time");
Console.WriteLine($"PASS both players, 10 lanes and 30 active throws in {size} bytes");

var buffer = new SnapshotBuffer();
var host = new WorldSnapshot();
int interpolated = 0;
for (int tick = 0; tick < 62 * 20; tick++)
{
    var previous = host.phase;
    host.time = tick / 20f;
    host.phase = tick switch {
        < 20 => MatchPhase.Title, < 600 => MatchPhase.Play, < 620 => MatchPhase.PurpleWon,
        < 640 => MatchPhase.Title, < 1200 => MatchPhase.Play, _ => MatchPhase.YellowWon
    };
    host.purpleWins = tick >= 600 ? 1 : 0;
    host.yellowWins = tick >= 1200 ? 1 : 0;
    for (int lane = 0; lane < Lanes; lane++)
        host.cars[lane] = new Entity { position = new Point(lane, tick % 120 * .5f - 30), sprite = lane };
    bool transition = previous != host.phase;
    packet = host.Encode(transition);
    Check(buffer.Add(packet, 10, 7) && !buffer.Add(packet, 10, 7), "accept each frame once");
    for (int sample = 0; sample < 3; sample++)
    {
        buffer.Sample(1f / 60, out var a, out var b, out float blend);
        Check(a.phase == host.phase && b.phase == host.phase && a.purpleWins == host.purpleWins &&
              a.yellowWins == host.yellowWins, "immediate phase and score changes");
        Check(blend >= 0 && blend <= 1 && host.time - a.time < .16f, "bounded playback delay");
        if (blend > 0 && blend < 1) interpolated++;
        for (int lane = 0; lane < Lanes; lane++)
        {
            var car = a.cars[lane];
            Point p = car.position.Towards(b.cars[lane].position, blend);
            float y = a.time * 10 % 60 - 30;
            if (b.cars[lane].position.y >= car.position.y) y += (b.time - a.time) * 10 * blend;
            Check(car.sprite == lane && p.x == lane && Math.Abs(p.y - y) < .001, "lane interpolation or wrap");
        }
    }
}
Check(interpolated > 3000, "smooth playback between ticks");
buffer.Sample(2, out var last, out var held, out _);
Check(last == held && held.time == host.time, "hold last frame on gaps");
Console.WriteLine("PASS 62 simulated seconds at 20 Hz, interpolation at 60 Hz, wraps, wins, restart and gaps");
