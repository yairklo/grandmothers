// dotnet run --project Tools~/OnlineTests
// Exercise the production wire format and playback clock without a Unity player.
using System;
using System.Collections.Generic;
using System.Text;
using GrannyChaos;
using static WorldSnapshot;

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
}

// Length of a packet: the transition mark and base64.
static int Characters(int bytes) => 1 + (bytes + 2) / 3 * 4;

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
// 18 bytes of header and screens, 12 per granny, 5 per car and 8 per throw, as before Extended existed.
Check(size == Characters(18 + 2 * 12 + 10 * 5 + 30 * 8) && size < 512 && packet[0] == '!', "Classic packet size " + size);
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

// Bots in team rooms: the host fills places, people take them over, and the bots come back.
{
    const int P = TeamRoster.Purple, Y = TeamRoster.Yellow, Free = TeamRoster.Free, Bot = TeamRoster.Bot;
    var alone = new TeamRoster(TeamPick.Choose, n => 0);
    alone.FillWithBots();
    Check(alone.Mask == 0xFF && alone.Bots == 0xFE && alone.CanStart && !alone.AddBot(P) && !alone.AddBot(Y), "one person and seven bots");
    Check(alone.Pick(TeamRoster.Host, Y) == 1 && alone.Mask == 0xFF && alone.Bots == 0xFD && alone.OwnerOf(0) == Bot, "changing sides swaps with a bot");
    Check(alone.Pick(TeamRoster.Host, P) == 0 && alone.Bots == 0xFE, "and back");
    Check(!alone.RemoveBot(0) && !alone.RemoveBot(8) && !alone.RemoveBot(-1) && alone.RemoveBot(5) && alone.Mask == 0xDF, "only bots can be removed");
    Check(alone.AddBot(Y) && alone.OwnerOf(5) == Bot && !alone.AddBot(3), "a bot takes the empty place");
    alone.RemoveBots();
    Check(alone.Mask == 1 && alone.Bots == 0 && !alone.CanStart, "all bots gone");

    var two = new TeamRoster(TeamPick.Choose, n => 0);
    two.FillWithBots();
    Check(two.Join(1) == Free && TeamRoster.CanPick(two.Mask, Free, P, two.Bots) && TeamRoster.CanPick(two.Mask, Free, Y, two.Bots) &&
          !TeamRoster.CanPick(two.Mask, Free, P), "a full side takes people while it has bots");
    Check(two.Pick(1, P) == 2 && two.Mask == 0xFF && two.Bots == 0xFA, "a friend on my side replaces a bot");
    Check(two.Pick(1, Y) == 1 && two.Mask == 0xFF && two.Bots == 0xFC, "then changes sides, still four a side");
    Check(two.Leave(1) == 1 && two.OwnerOf(1) == Bot && two.Bots == 0xFE, "the bot is back when the friend leaves");
    for (int id = 2; id <= 4; id++) two.Pick(id, P);
    Check(two.Bots == 0xAA && !TeamRoster.CanPick(two.Mask, Free, P, two.Bots) && two.Pick(5, P) == Free, "four people are a full side");

    var uneven = new TeamRoster(TeamPick.Random, n => 0);
    for (int i = 0; i < 4; i++) uneven.AddBot(Y);
    Check(uneven.CanStart && uneven.Mask == 0xAB && uneven.Bots == 0xAA, "one person against four bots");
    Check(uneven.Join(1) == 1 && uneven.Join(2) == 2 && uneven.Bots == 0xA8 && uneven.Mask == 0xAF, "random rooms count people, not bots");
    uneven.RemoveBots();
    Check(uneven.Leave(1) == 1 && uneven.OwnerOf(1) == Free, "no bot comes back after they were all removed");

    var crowd = new TeamRoster(TeamPick.Random, n => 0);
    crowd.FillWithBots();
    for (int id = 1; id <= 7; id++) Check(crowd.Join(id) != Free, "every bot makes way");
    Check(crowd.Bots == 0 && crowd.Mask == 0xFF && crowd.Join(8) == Free, "eight people");
    for (int id = 1; id <= 7; id++) crowd.Leave(id);
    Check(crowd.Bots == 0xFE, "seven bots again");
}
Console.WriteLine("PASS bots in team rooms");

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

// ---- Extended rounds ----------------------------------------------------------------------------

Check(ExtendedState.Powers == Enum.GetValues(typeof(PowerKind)).Length, "a bit for every power");
Check(Decode(packet, 10, 7).extended == null && teamFrame.extended == null, "Classic frames have no Extended part");

static RoundEvent Event(int i, float time) => new RoundEvent {
    kind = (RoundEventKind)(i % 8), power = (byte)(i % 9), detail = (byte)(i % 7), time = time, position = new Point(i, -i / 4f)
};

// A team frame with this much going on in it.
static WorldSnapshot Busy(int extraCars, int pickups, int events)
{
    var frame = new WorldSnapshot { time = 100, phase = MatchPhase.Play, mask = 0xFF, extended = new ExtendedState() };
    for (int i = 0; i < MaxPlayers; i++) frame.players[i] = new Player { position = new Point(i, -i), opacity = 1 };
    for (int i = 0; i < Lanes; i++) frame.cars[i] = new Entity { position = new Point(i, 30), sprite = i % 4 };
    for (int i = 0; i < frame.shots.Length; i++)
        frame.shots[i] = new Entity { active = true, position = new Point(i / 10f, 1), sprite = i % 7, angle = i };
    var state = frame.extended;
    state.dayPosition = .625f;
    state.exploded = 0b10_0000_0101;
    for (int i = 0; i < extraCars; i++)
        state.extraCars.Add(new ExtendedState.ExtraCar {
            lane = i % Lanes, active = true, exploded = i % 2 == 1,
            car = new Entity { position = new Point(-i, 45.5f), sprite = i % 4 }
        });
    for (int i = 0; i < pickups; i++)
        state.pickups.Add(new ExtendedState.Pickup {
            id = (byte)(250 + i), power = (byte)(i % 9), position = new Point(i, -20), age = i / 10f
        });
    for (int i = 0; i < state.powers.Length; i++) state.powers[i] = (i + 1) / 72f;
    for (int i = 0; i < MaxPlayers; i++) state.shieldHits[i] = i;
    var log = new RoundEventLog();
    for (int i = 0; i < events; i++) log.Add(Event(i, frame.time - i / 100f));
    log.CopyTo(state);
    return frame;
}

var busy = Busy(6, 6, 8);
var copy = Decode(busy.Encode(false), 4, 7);
Check(copy != null && copy.time == 100 && copy.phase == MatchPhase.Play && copy.mask == 0xFF, "Extended header");
Check(copy.extended.dayPosition == .625f && copy.extended.exploded == 0b10_0000_0101, "time of day and exploded cars");
Check(copy.extended.extraCars.Count == 6 && copy.extended.pickups.Count == 6 && copy.extended.events.Count == 8, "Extended counts");
for (int i = 0; i < 6; i++)
{
    var extra = copy.extended.extraCars[i];
    Check(extra.lane == i && extra.active && extra.exploded == (i % 2 == 1) && extra.car.sprite == i % 4 &&
          extra.car.position.x == -i && extra.car.position.y == 45.5f, "extra car " + i);
    var pickup = copy.extended.pickups[i];
    Check(pickup.id == (byte)(250 + i) && pickup.power == i && pickup.position.x == i && pickup.position.y == -20 &&
          Math.Abs(pickup.age - i / 10f) < .003f, "pickup " + i);
}
for (int i = 0; i < copy.extended.powers.Length; i++)
    Check(Math.Abs(copy.extended.powers[i] - (i + 1) / 72f) < .003f, "time left of power " + i);
for (int i = 0; i < MaxPlayers; i++) Check(copy.extended.shieldHits[i] == i, "shield hits " + i);
for (int i = 0; i < 8; i++)
{
    RoundEvent e = copy.extended.events[i], sent = busy.extended.events[i];
    Check(e.kind == sent.kind && e.power == sent.power && e.detail == sent.detail && e.position.x == sent.position.x &&
          e.position.y == sent.position.y && Math.Abs(e.time - sent.time) < .006f, "event " + i);
}
for (int i = 0; i < copy.shots.Length; i++) Check(copy.shots[i].active && copy.shots[i].angle == i, "throw after the Extended part " + i);

// A car that has not joined yet sends its lane only; an almost used up power is still there; empty slots send nothing.
var quiet = Busy(0, 0, 0);
quiet.mask = 0b11;
for (int i = 0; i < quiet.shots.Length; i++) quiet.shots[i].active = false;
Array.Clear(quiet.extended.powers, 0, quiet.extended.powers.Length);
Array.Clear(quiet.extended.shieldHits, 0, MaxPlayers);
int quietSize = quiet.Encode(false).Length;
quiet.extended.powers[ExtendedState.Powers + 5] = .0001f;
quiet.extended.extraCars.Add(new ExtendedState.ExtraCar { lane = 9 });
copy = Decode(quiet.Encode(false), 4, 7);
Check(copy.extended.powers[ExtendedState.Powers + 5] > 0 && copy.extended.powers[5] == 0, "a power's last moment");
Check(copy.extended.extraCars[0].lane == 9 && !copy.extended.extraCars[0].active, "an extra car that waits");

// Sizes. PacketLimit is also in GrannyPeer.jslib.
int classicQuiet = Characters(18 + 2 * 12 + 10 * 5);
int expected = Busy(6, 6, RoundEventLog.Capacity).Encode(true).Length;
var full = Busy(ExtendedState.MaxExtraCars, ExtendedState.MaxPickups, RoundEventLog.Capacity);
for (int i = 0; i < MaxPlayers; i++) full.players[i].character = (byte)(i + 1);
string fullPacket = full.Encode(true);
Check(fullPacket.Length <= PacketLimit && Decode(fullPacket, 4, 7) != null, "largest Extended packet " + fullPacket.Length);
for (int i = 0; i < MaxPlayers; i++) Check(Decode(fullPacket, 4, 7).players[i].character == i + 1, "character " + i);
full.extended = null;
Check(full.Encode(true).Length == Characters(18 + 8 * 13 + 10 * 5 + 120 * 8), "characters cost a byte per player");
Check(Decode(full.Encode(true), 4, 7).players[7].character == 8, "characters in Classic");
Console.WriteLine($"PASS Extended round trip. Characters per packet: 1v1 without throws {classicQuiet} Classic, {quietSize} Extended; " +
    $"8 grannies, 120 throws, 16 cars, 6 pickups, all powers, 16 events {expected}; every limit and characters {fullPacket.Length} of {PacketLimit}");

// Hostile packets: every truncation, every single changed byte and random noise give a frame or null, never an exception.
byte[] raw = Convert.FromBase64String(Busy(6, 6, 8).Encode(false).Substring(1));
string Packet(byte[] data, int length) => "=" + Convert.ToBase64String(data, 0, length);
int throwsAt = raw.Length - 120 * 8, rejected = 0, tried = 0;
for (int length = 0; length < throwsAt; length++) Check(Decode(Packet(raw, length), 4, 7) == null, "cut off after " + length);
void Try(byte[] data)
{
    tried++;
    var decoded = Decode(Packet(data, data.Length), 4, 7);
    if (decoded == null) { rejected++; return; }
    var state = decoded.extended;
    if (state == null) return;
    Check(state.extraCars.Count <= ExtendedState.MaxExtraCars && state.pickups.Count <= ExtendedState.MaxPickups &&
          state.events.Count <= RoundEventLog.Capacity && state.exploded < 1024 && state.dayPosition >= 0 && state.dayPosition < 1, "limits");
    foreach (var extra in state.extraCars) Check(extra.lane < Lanes && extra.car.sprite < 4, "extra car in range");
    foreach (var pickup in state.pickups) Check(pickup.power < ExtendedState.Powers, "pickup in range");
    foreach (var e in state.events) Check(e.power < ExtendedState.Powers && e.kind <= RoundEventKind.CarExploded &&
        (e.kind != RoundEventKind.CarExploded || e.detail < 4) && (e.kind != RoundEventKind.CurseLanded || e.detail < 8), "event in range");
}
for (int at = 0; at < throwsAt; at++)
    foreach (byte value in new byte[] { 0, 1, 15, 16, 64, 127, 128, 200, 255 })
    {
        byte[] changed = (byte[])raw.Clone();
        changed[at] = value;
        Try(changed);
    }
var noise = new Random(5);
for (int i = 0; i < 20000; i++)
{
    byte[] changed = (byte[])raw.Clone();
    for (int n = noise.Next(1, 30); n > 0; n--) changed[noise.Next(changed.Length)] = (byte)noise.Next(256);
    Try(changed);
}
raw[4] |= 16;
Check(Decode(Packet(raw, raw.Length), 4, 7) == null, "unknown header bit");
Check(rejected > 1000, "noise is noticed");
Console.WriteLine($"PASS {throwsAt} truncated and {tried} damaged Extended packets, {rejected} of them refused");

// Events: once each and in order, whatever happens to the frames on the way.
static WorldSnapshot Frame(float time, RoundEventLog log, MatchPhase phase = MatchPhase.Play)
{
    var frame = new WorldSnapshot { time = time, phase = phase, extended = new ExtendedState() };
    log.CopyTo(frame.extended);
    return frame;
}
for (int lost = 0; lost <= 4; lost++) // frames lost in a row after each one that arrives
{
    var log = new RoundEventLog();
    var guest = new SnapshotBuffer();
    var late = new SnapshotBuffer();
    var heard = new List<int>();
    var lateHeard = new List<int>();
    int raised = 0, lateFrom = -1;
    for (int tick = 1; tick <= 1400; tick++)
    {
        float time = tick / 20f;
        // A new one every 100 ms, sometimes three at once. Quiet until everyone is in and for the last second.
        if (tick % 2 == 0 && tick > 10 && tick < 1380)
            for (int n = tick % 20 == 0 ? 3 : 1; n > 0; n--)
                log.Add(new RoundEvent { kind = RoundEventKind.ShieldBlocked, time = time, position = new Point(raised++ % 300, 0) });
        string sent = Frame(time, log, tick % 400 < 20 ? MatchPhase.PurpleWon : MatchPhase.Play).Encode(tick % 400 == 0);
        if (tick % (lost + 1) == 0)
        {
            guest.Add(sent, 4, 7);
            guest.Add(sent, 4, 7); // and a repeated frame changes nothing
            if (tick >= 700)
            {
                if (lateFrom < 0) lateFrom = raised;
                late.Add(sent, 4, 7);
            }
        }
        for (int step = 0; step < 3; step++)
        {
            if (guest.HasFrames)
            {
                guest.Sample(1f / 60, out _, out _, out _);
                while (guest.TakeEvent(out var e)) { heard.Add((int)e.position.x); Check(e.time <= time, "not before it happens"); }
            }
            if (!late.HasFrames) continue;
            late.Sample(1f / 60, out _, out _, out _);
            while (late.TakeEvent(out var e)) lateHeard.Add((int)e.position.x);
        }
    }
    Check(heard.Count == raised, $"{lost} frames lost in a row: {heard.Count} of {raised} events");
    for (int i = 0; i < raised; i++) Check(heard[i] == i % 300, "events in order");
    Check(lateHeard.Count == raised - lateFrom, $"late joiner: {lateHeard.Count} events instead of {raised - lateFrom}");
    for (int i = 0; i < lateHeard.Count; i++) Check(lateHeard[i] == (lateFrom + i) % 300, "late joiner hears only what is new");
}
// Numbers wrap around.
{
    var log = new RoundEventLog();
    var guest = new SnapshotBuffer();
    int heard = 0;
    for (int i = 0; i < 70000; i++)
    {
        float time = 1 + i / 20f;
        log.Add(new RoundEvent { time = time });
        Check(guest.Add(Frame(time, log).Encode(false), 4, 7), "event frame");
        guest.Sample(1f / 20, out _, out _, out _);
        while (guest.TakeEvent(out _)) heard++;
    }
    Check(heard >= 69996 && heard <= 69999, "event numbers wrap around: " + heard); // the first frame's is not played, the last is still due
}
// After a long stall the old ones are dropped, not played at once.
{
    var log = new RoundEventLog();
    var guest = new SnapshotBuffer();
    for (int i = 0; i < 200; i++)
    {
        log.Add(new RoundEvent { time = 1 + i / 20f });
        guest.Add(Frame(1 + i / 20f, log).Encode(false), 4, 7);
    }
    int heard = 0;
    guest.Sample(10, out _, out _, out _);
    while (guest.TakeEvent(out _)) heard++;
    Check(heard > 0 && heard <= 31, "events after a stall: " + heard);
}
Console.WriteLine("PASS events play once and in order with up to 4 of 5 frames lost, for a late joiner, across the wrap and after a stall");

// A room never changes its rules.
{
    var guest = new SnapshotBuffer();
    Check(guest.Add(new WorldSnapshot { time = 1 }.Encode(false), 4, 7) &&
          !guest.Add(new WorldSnapshot { time = 2, extended = new ExtendedState() }.Encode(false), 4, 7), "rules stay");
}
Check(Math.Abs(ExtendedState.DayBetween(.98f, .02f, .25f) - .99f) < 1e-5 && Math.Abs(ExtendedState.DayBetween(.98f, .02f, .75f) - .01f) < 1e-5 &&
      Math.Abs(ExtendedState.DayBetween(.4f, .5f, .5f) - .45f) < 1e-5, "time of day goes the short way round midnight and noon");
Console.WriteLine("PASS time of day across the end of the cycle, rules fixed for a room");

// ---- Player names -------------------------------------------------------------------------------
Check(PlayerNames.MaxSlots == MaxPlayers && PlayerNames.WireLimit == PacketLimit, "PlayerNames matches WorldSnapshot limits");
Check(PlayerNames.Sanitize("  Savta\t\n  Bea  ") == "Savta Bea", "trim, collapse spaces and strip control chars");
Check(PlayerNames.Sanitize("ABCDEFGHIJKLMNO") == "ABCDEFGHIJKL", "max 12 characters");
Check(PlayerNames.Sanitize("12345678901   X") == "12345678901", "no trailing space after truncation");
Check(PlayerNames.Sanitize("\x00\x1F\x7F   ", "Fallback") == "Fallback", "empty after sanitization uses fallback");
foreach (GrannyCharacter ch in Enum.GetValues(typeof(GrannyCharacter)))
{
    string bn = PlayerNames.BotName(ch);
    Check(bn == "Bot " + ch && bn.Length <= PlayerNames.MaxLength && PlayerNames.Sanitize(bn) == bn, "bot name " + bn);
}
{
    var nameInput = new GuestInput();
    Check(nameInput.Name == null, "no name before guest sends one");
    Check(nameInput.Accept("Name:  Nana\nDot  ") && nameInput.Name == "Nana Dot", "guest name accepted and sanitized");
    nameInput.BeginFrame();
    Check(nameInput.Name == "Nana Dot", "guest name persists across frames");
    Check(nameInput.Accept("Name:Bibi Ruth") && nameInput.Name == "Bibi Ruth", "guest name updates on change");
    Check(!nameInput.Accept("Name:   \t\r\n") && nameInput.Name == "Bibi Ruth", "blank name rejected");
    Check(!nameInput.Accept("Name:" + new string('A', 100)) && nameInput.Name == "Bibi Ruth", "oversized request rejected");

    string[] sent = { "Savta Bea", "Bot Zelda", "Oma \"Ada\"", "Nonna\\Ida", "Mimi Fay", "Gigi Lou", "Yaya Mae", "Bot Shoshana" };
    string wire = PlayerNames.Encode(sent);
    Check(wire.Length < PacketLimit, "names wire packet stays tiny: " + wire.Length);
    var decoded = new string[MaxPlayers];
    Check(PlayerNames.TryDecode(wire, decoded), "names round trip");
    for (int i = 0; i < MaxPlayers; i++) Check(decoded[i] == sent[i], "decoded slot " + i);
    Check(!PlayerNames.TryDecode("Names:only\ttwo", decoded) && !PlayerNames.TryDecode("Bad:1\t2\t3\t4\t5\t6\t7\t8", decoded), "invalid names packets rejected");
    string json = PlayerNames.ToJsonArray(sent);
    Check(json.Contains("Oma \\\"Ada\\\"") && json.Contains("Nonna\\\\Ida"), "JSON escapes quotes and backslashes");
}
Console.WriteLine("PASS player names sanitization, GuestInput Name:, wire round-trip and JSON escaping");

// ---- Match stats, session totals, team totals, awards and wire format ---------------------------
{
    var tracker = new MatchStatsTracker();
    // Classic 1v1: pickups & curses ignored even if recorded.
    tracker.StartRound(0b11, extended: false, teams: false);
    tracker.RecordThrowKnockback(0, 1);
    tracker.RecordThrowKnockback(0, 1);
    tracker.RecordCarHit(1);
    tracker.RecordPickup(0);
    tracker.RecordCurseCast(0);
    var r1 = tracker.FinishRound(0, 1, 12.34f, new[] { GrannyCharacter.Shoshana, GrannyCharacter.Zelda });
    Check(!r1.extended && !r1.teams && r1.roundNumber == 1 && r1.winnerSlot == 0 && r1.winnerTeam == 1 && r1.crossTimeTenths == 123, "Classic round 1 header");
    Check(r1.round[0].throwHits == 2 && r1.round[0].knockedByThrow == 0 && r1.round[0].hitByCar == 0 &&
          r1.round[0].pickups == 0 && r1.round[0].curses == 0, "Classic ignores Extended counters");
    Check(r1.round[1].knockedByThrow == 2 && r1.round[1].hitByCar == 1, "victim stats");
    Check(r1.session[0].wins == 1 && r1.session[0].bestTimeTenths == 123 && r1.session[1].wins == 0 && r1.session[1].bestTimeTenths == 0, "session wins and best time");
    // Events after FinishRound are ignored.
    tracker.RecordCarHit(0);
    tracker.RecordThrowKnockback(1, 0);
    Check(r1.round[0].hitByCar == 0, "post-round events ignored");

    var awards1 = r1.ComputeAwards();
    Check(awards1.Count == 4 && awards1[0].title == "Speed Granny" && awards1[0].slot == 0 &&
          awards1[1].title == "Sharpshooter" && awards1[1].slot == 0 &&
          awards1[2].title == "Untouchable" && awards1[2].slot == 0 &&
          awards1[3].title == "Car Magnet" && awards1[3].slot == 1, "Classic 1v1 awards");

    // Round 2: Yellow wins faster; check session accumulation and ties suppressing awards.
    tracker.StartRound(0b11, extended: false, teams: false);
    tracker.RecordThrowKnockback(0, 1);
    tracker.RecordThrowKnockback(1, 0); // tied 1-1 -> no Sharpshooter, neither Untouchable!
    var r2 = tracker.FinishRound(1, 2, 9.8f, new[] { GrannyCharacter.Shoshana, GrannyCharacter.Rosa });
    Check(r2.roundNumber == 2 && r2.winnerSlot == 1 && r2.crossTimeTenths == 98, "round 2 winner");
    Check(r2.session[0].wins == 1 && r2.session[0].throwHits == 3 && r2.session[0].knockedByThrow == 1 &&
          r2.session[1].wins == 1 && r2.session[1].bestTimeTenths == 98 && r2.session[1].throwHits == 1 && r2.session[1].knockedByThrow == 3, "cumulative session totals");
    var awards2 = r2.ComputeAwards();
    Check(awards2.Count == 1 && awards2[0].title == "Speed Granny" && awards2[0].slot == 1, "unearned/tied awards are omitted");

    // Extended 8-player teams: team totals, pickups, curses, wire size & round-trip.
    var teamTracker = new MatchStatsTracker();
    teamTracker.StartRound(0xFF, extended: true, teams: true);
    teamTracker.RecordThrowKnockback(0, 1);
    teamTracker.RecordThrowKnockback(2, 3);
    teamTracker.RecordThrowKnockback(2, 5); // slot 2 has 2 hits -> Sharpshooter
    teamTracker.RecordCarHit(1);
    teamTracker.RecordCarHit(3);
    teamTracker.RecordCarHit(3); // slot 3 has 2 cars -> Car Magnet
    teamTracker.RecordPickup(4);
    teamTracker.RecordPickup(4);
    teamTracker.RecordCurseCast(4); // slot 4 has 2 pickups, 1 curse -> Curse Caster (if room)
    teamTracker.RecordPickup(7);
    var chars = new[] {
        GrannyCharacter.Shoshana, GrannyCharacter.Zelda, GrannyCharacter.Rosa, GrannyCharacter.Pnina,
        GrannyCharacter.Mazal, GrannyCharacter.Tzipora, GrannyCharacter.Shoshana, GrannyCharacter.Zelda
    };
    var tr1 = teamTracker.FinishRound(6, 1, 18.7f, chars);
    var pr = tr1.TeamRoundTotal(TeamRoster.Purple);
    var yr = tr1.TeamRoundTotal(TeamRoster.Yellow);
    Check(pr.throwHits == 3 && pr.pickups == 2 && pr.curses == 1 && pr.hitByCar == 0, "Purple team round totals");
    Check(yr.knockedByThrow == 3 && yr.hitByCar == 3 && yr.pickups == 1, "Yellow team round totals");
    var pt = tr1.TeamSessionTotal(TeamRoster.Purple);
    Check(pt.wins == 1 && pt.bestTimeTenths == 187 && pt.throwHits == 3, "Purple team session totals");

    string statsWire = tr1.Encode();
    Check(statsWire.Length < PacketLimit, "8P Extended stats wire fits PacketLimit: " + statsWire.Length);
    Check(MatchStatsSnapshot.TryDecode(statsWire, out var trCopy), "8P Extended stats round-trip");
    Check(trCopy.extended && trCopy.teams && trCopy.roundNumber == 1 && trCopy.winnerSlot == 6 &&
          trCopy.crossTimeTenths == 187 && trCopy.roundMask == 0xFF && trCopy.sessionMask == 0xFF, "decoded header");
    Check(trCopy.round[2].throwHits == 2 && trCopy.round[3].hitByCar == 2 &&
          trCopy.round[4].pickups == 2 && trCopy.round[4].curses == 1 &&
          trCopy.session[6].wins == 1 && trCopy.session[5].character == (byte)GrannyCharacter.Tzipora, "decoded per-slot values");

    string statsJson = trCopy.ToJson(new[] { "A", "B", "C", "D", "E", "F", "G", "H" }, 0);
    Check(statsJson.Contains("\"teamTotals\"") && statsJson.Contains("\"awards\"") && statsJson.Contains("\"purpleWins\":1"), "stats JSON export");

    // Hostile / malformed stats packets must never throw.
    foreach (string bad in new[] { "", "Stats:", "Stats:1,2,3", "Stats:9,0,1,0,1,10,3,3;;", statsWire[..^5], "Other:1;2;3" })
        Check(!MatchStatsSnapshot.TryDecode(bad, out _), "reject bad stats packet: " + bad);
    Console.WriteLine($"PASS match stats, session & team totals, awards and wire format ({statsWire.Length} bytes for 8P Extended)");
}

// ---- LabelLayout non-overlap --------------------------------------------------------------------
{
    // 8 grannies stacked at the exact same position and near the top/right screen edge.
    var boxes = new LabelBox[MaxPlayers];
    for (int i = 0; i < MaxPlayers; i++)
        boxes[i] = new LabelBox { active = true, x = 46f, y = 24f, width = 7.5f, height = 1.4f };
    LabelLayout.Resolve(boxes);
    for (int i = 0; i < MaxPlayers; i++)
    {
        Check(boxes[i].x - boxes[i].width * 0.5f >= LabelLayout.MinX - 0.01f &&
              boxes[i].x + boxes[i].width * 0.5f <= LabelLayout.MaxX + 0.01f &&
              boxes[i].y - boxes[i].height * 0.5f >= LabelLayout.MinY - 0.01f &&
              boxes[i].y + boxes[i].height * 0.5f <= LabelLayout.MaxY + 0.01f, "label inside playfield " + i);
        for (int j = i + 1; j < MaxPlayers; j++)
        {
            bool apartX = Math.Abs(boxes[i].x - boxes[j].x) >= (boxes[i].width + boxes[j].width) * 0.5f;
            bool apartY = Math.Abs(boxes[i].y - boxes[j].y) >= (boxes[i].height + boxes[j].height) * 0.5f;
            Check(apartX || apartY, $"labels {i} and {j} must not overlap");
        }
    }
    Console.WriteLine("PASS label layout separates 8 stacked tags inside playfield bounds");
}
