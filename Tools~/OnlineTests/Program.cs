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
for (int i = 0; i < 2 * PoolSize; i++) // free-for-all: both grannies' pools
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
    Check(frame.shots[i].active == i < 2 * PoolSize && (i >= 2 * PoolSize || (frame.shots[i].position.y == -i && frame.shots[i].angle == 3 * i &&
          frame.shots[i].sprite == i % 7)), "projectile pool");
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

// Team rooms: side picks with balance limits, auto-balanced seats, seat messages.
var choose = new TeamRoster(TeamPick.Choose, n => 0);
Check(choose.SlotOf(TeamRoster.Host) == 0 && choose.Mask == 1 && !choose.CanStart, "host starts purple");
Check(choose.Join(1) == TeamRoster.Free && choose.Mask == 1, "choose leaves newcomers unseated");
Check(!TeamRoster.CanPick(choose.Mask, TeamRoster.Free, TeamRoster.Purple) &&
      choose.Pick(1, TeamRoster.Purple) == TeamRoster.Free, "no 2 v 0 pick");
Check(choose.Pick(1, TeamRoster.Yellow) == 1 && choose.CanStart, "first yellow takes the scene's yellow granny");
Check(choose.Pick(1, TeamRoster.Purple) == TeamRoster.Free && choose.Pick(TeamRoster.Host, TeamRoster.Yellow) == TeamRoster.Free,
      "no switch that leaves a side two behind");
for (int id = 2; id <= 7; id++)
    Check(choose.Pick(id, id % 2 == 0 ? TeamRoster.Purple : TeamRoster.Yellow) == id, "alternating picks fill slots in order");
Check(choose.Mask == 0xFF && TeamRoster.Count(choose.Mask, TeamRoster.Purple) == 4, "four a side");
Check(!TeamRoster.CanPick(choose.Mask, TeamRoster.Free, TeamRoster.Purple) &&
      !TeamRoster.CanPick(choose.Mask, TeamRoster.Free, TeamRoster.Yellow), "full room");
Check(choose.Leave(3) == 3 && choose.Leave(3) == TeamRoster.Free && choose.Mask == 0xF7, "leaving frees the slot once");
Check(choose.Pick(2, TeamRoster.Yellow) == 3 && choose.OwnerOf(2) == TeamRoster.Free, "4 v 3 lets a purple switch to yellow");
Check(choose.Pick(2, TeamRoster.Yellow) == TeamRoster.Free, "already on that side");
Check(TeamRoster.CanPick(0b0101, 0, TeamRoster.Yellow) && !TeamRoster.CanPick(0b0011, 0, TeamRoster.Yellow) &&
      !TeamRoster.CanPick(0b0001, TeamRoster.Free, 3), "balance after the move");

int tie = 0;
var random = new TeamRoster(TeamPick.Random, n => tie++ % n);
Check(random.Join(1) == 1 && random.Join(2) == 2 && random.Join(3) == 3, "smaller team first, tie to purple");
Check(random.Join(4) == 5 && random.Join(5) == 4 && tie == 2, "the next tie goes yellow, then purple catches up");
Check(random.Leave(2) == 2 && random.Leave(5) == 4 && random.Join(6) == 2, "mid-game joiner goes to the smaller team");
Check(random.Join(6) == 2 && random.Pick(6, TeamRoster.Yellow) == TeamRoster.Free, "random rooms stay as assigned");
for (int id = 7; id < 12; id++) random.Join(id);
Check(random.Mask == 0xFF && random.Join(20) == TeamRoster.Free, "random room capacity");
Check(TeamRoster.Name(0) == "P1" && TeamRoster.Name(7) == "Y4", "slot names");

foreach (var (mode, seat) in new[] { (TeamPick.Random, 0), (TeamPick.Choose, 7), (TeamPick.Choose, TeamRoster.Free) })
{
    string message = TeamRoster.SeatMessage(mode, seat);
    Check(TeamRoster.TryParseSeat(message, out var m, out int s) && m == mode && s == seat, "seat round trip " + message);
}
foreach (string bad in new[] { "Seat:R-1", "Seat:R8", "Seat:X1", "Seat:C", "Seat:C12", "seat:R1", "=Seat:R1" })
    Check(!TeamRoster.TryParseSeat(bad, out _, out _), "seat validation " + bad);
input.Clear();
Check(input.Accept("Pick1") && input.Pick == 1 && input.Accept("Pick2") && input.Pick == 2 && !input.Accept("Pick3"), "side pick requests");
input.BeginFrame();
Check(input.Pick == 0 && input.Take() == GrannyButtons.None, "picks last one frame and never move");
Console.WriteLine("PASS team picks with balance limits, auto-balance, mid-game seats and seat messages");

// The largest team frame: eight grannies, every throw in flight.
var teamWorld = new WorldSnapshot { time = 2, phase = MatchPhase.YellowWon, yellowWins = 1, mask = 0xFF };
for (int i = 0; i < MaxPlayers; i++)
    teamWorld.players[i] = new Player { position = new Point(i, -i), opacity = 1, flipped = i % 2 == 1 };
for (int i = 0; i < teamWorld.cars.Length; i++)
    teamWorld.cars[i] = new Entity { position = new Point(i, 30), sprite = i };
for (int i = 0; i < teamWorld.shots.Length; i++)
    teamWorld.shots[i] = new Entity { active = true, position = new Point(i / 10f, 1), sprite = i % 7, angle = i };
string teamPacket = teamWorld.Encode(true);
Check(teamPacket.Length <= PacketLimit, "team packet budget " + teamPacket.Length);
var teamFrame = Decode(teamPacket, 10, 7);
Check(teamFrame.mask == 0xFF && teamFrame.phase == MatchPhase.YellowWon, "team frame header");
for (int i = 0; i < MaxPlayers; i++)
    Check(teamFrame.players[i].position.x == i && teamFrame.players[i].flipped == (i % 2 == 1), "team granny " + i);
for (int i = 0; i < teamFrame.shots.Length; i++)
    Check(teamFrame.shots[i].active && teamFrame.shots[i].angle == i, "team throw " + i);

// Empty slots carry no granny and no throws: P1 and Y3 only.
teamWorld.mask = 0b0010_0001;
var sparse = Decode(teamWorld.Encode(false), 10, 7);
Check(sparse.mask == 0b0010_0001 && sparse.players[5].position.x == 5 && sparse.players[1].position.x == 0, "sparse slots");
for (int i = 0; i < sparse.shots.Length; i++)
    Check(sparse.shots[i].active == (i / PoolSize == 0 || i / PoolSize == 5), "throws only from occupied slots");
Check(Decode(packet, 10, 7).mask == 3, "free-for-all frames keep slots 0 and 1");
Console.WriteLine($"PASS 8 grannies and 120 throws in {teamPacket.Length} bytes, sparse team slots");
