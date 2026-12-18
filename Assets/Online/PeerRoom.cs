using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

// One room per WebGL instance. The browser owns signaling and the data channel.
// Poll on Unity's main loop so an old channel can never call into a new game.
// A team room's host accepts several guests, each with its own input queue.
internal sealed class PeerRoom
{
#if UNITY_WEBGL && !UNITY_EDITOR
    public static bool Supported => true;
    [DllImport("__Internal")] private static extern void Granny_Connect(string code, int capacity);
    [DllImport("__Internal")] private static extern string Granny_Receive();
    [DllImport("__Internal")] private static extern void Granny_Send(string data);
    [DllImport("__Internal")] private static extern void Granny_SendTo(int member, string data);
    [DllImport("__Internal")] private static extern void Granny_Drop(int member);
    [DllImport("__Internal")] private static extern void Granny_Close();
#else
    public static bool Supported => false;
    private static void Granny_Connect(string code, int capacity) { }
    private static string Granny_Receive() => null;
    private static void Granny_Send(string data) { }
    private static void Granny_SendTo(int member, string data) { }
    private static void Granny_Drop(int member) { }
    private static void Granny_Close() { }
#endif

    private const double ConnectTimeout = 20;
    private const double SilenceTimeout = 10;
    private const double SnapshotInterval = 1.0 / 20;

    public bool IsHost { get; }
    public string Code { get; private set; }
    public string Error { get; private set; }
    private readonly GuestInput input = new GuestInput();
    public GuestInput Guest => input;
    public bool StartRequested => input.Start;
    public bool RestartRequested => input.Restart;
    public bool Ready => connected && (IsHost || snapshots.HasFrames);

    private readonly SnapshotBuffer snapshots = new SnapshotBuffer();
    private bool connected;
    private double deadline;
    private double nextSend;

    // Team host: guests by bridge id. Joined and Left list this frame's changes.
    private sealed class Member { public readonly GuestInput input = new GuestInput(); public double deadline; }
    private readonly Dictionary<int, Member> members = new Dictionary<int, Member>();
    private readonly List<int> silent = new List<int>();
    public bool TeamHost { get; }
    public readonly List<int> Joined = new List<int>(), Left = new List<int>();
    public IEnumerable<int> Members => members.Keys;
    public GuestInput InputOf(int member) => members.TryGetValue(member, out var m) ? m.input : null;

    // Team guest: the host's last "Seat:" message.
    public TeamPick? Teams { get; private set; }
    public int Seat { get; private set; } = TeamRoster.Free;

    // Guest: names and end-of-round stats from the host (not in every snapshot).
    public readonly string[] Names = new string[WorldSnapshot.MaxPlayers];
    public int NamesVersion { get; private set; }
    public MatchStatsSnapshot LatestStats { get; private set; }
    public int StatsVersion { get; private set; }

    // guests > 1 opens a team room for that many guests. Guests ignore it.
    public PeerRoom(string code, int guests = 1)
    {
        IsHost = string.IsNullOrEmpty(code);
        TeamHost = IsHost && guests > 1;
        deadline = Time.realtimeSinceStartupAsDouble + ConnectTimeout;
        Granny_Connect(code, IsHost ? guests : 1);
    }

    public void SendTo(int member, string data) => Granny_SendTo(member, data);
    public void Broadcast(string data) => Granny_Send(data);

    public void Poll()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        input.BeginFrame();
        foreach (var member in members.Values) member.input.BeginFrame();
        Joined.Clear();
        Left.Clear();
        string message;
        while (!string.IsNullOrEmpty(message = Granny_Receive()))
        {
            if (message.StartsWith("error:"))
            {
                Error = message.Substring(6);
                return;
            }
            if (message.StartsWith("room:"))
            {
                Code = message.Substring(5);
                deadline = double.PositiveInfinity; // Wait for someone to enter the code.
                if (TeamHost) connected = true; // the host plays while guests come and go
            }
            else if (TeamHost)
            {
                PollMember(message, now);
            }
            else if (message == "connecting")
            {
                Code = null;
                deadline = now + ConnectTimeout;
            }
            else if (message == "open")
            {
                connected = true;
                deadline = now + SilenceTimeout;
            }
            else if (connected && message.StartsWith("data:"))
            {
                string data = message.Substring(5);
                if (!IsHost && TeamRoster.TryParseSeat(data, out TeamPick mode, out int seat))
                {
                    Teams = mode;
                    Seat = seat;
                    deadline = now + SilenceTimeout;
                }
                else if (!IsHost && PlayerNames.TryDecode(data, Names))
                {
                    NamesVersion++;
                    deadline = now + SilenceTimeout;
                }
                else if (!IsHost && MatchStatsSnapshot.TryDecode(data, out var stats))
                {
                    LatestStats = stats;
                    StatsVersion++;
                    deadline = now + SilenceTimeout;
                }
                else if (IsHost ? input.Accept(data) :
                    snapshots.Add(data, GameController.NumCarsTypes, Grandmother.BombTypes.Length))
                    deadline = now + SilenceTimeout;
            }
        }

        silent.Clear();
        foreach (var member in members)
            if (now > member.Value.deadline) silent.Add(member.Key);
        foreach (int id in silent)
        {
            members.Remove(id);
            Left.Add(id);
            Granny_Drop(id);
        }

        if (now > deadline)
            Error = connected ? "Lost contact with the other player." : "Connection timed out. Try another room.";
    }

    // "join:3", "data:3:UFire", "left:3"
    private void PollMember(string message, double now)
    {
        int colon = message.IndexOf(':'), end = message.IndexOf(':', colon + 1);
        if (colon < 0 || !int.TryParse(end < 0 ? message.Substring(colon + 1) :
                message.Substring(colon + 1, end - colon - 1), out int id)) return;
        string kind = message.Substring(0, colon);
        if (kind == "join" && !members.ContainsKey(id))
        {
            members[id] = new Member { deadline = now + SilenceTimeout };
            Joined.Add(id);
        }
        else if (kind == "left" && members.Remove(id))
        {
            Joined.Remove(id);
            Left.Add(id);
        }
        else if (kind == "data" && end > 0 && members.TryGetValue(id, out var member) &&
                 member.input.Accept(message.Substring(end + 1)))
        {
            member.deadline = now + SilenceTimeout;
        }
    }

    public void SendInput(GrannyButtons keys, string request)
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (request == null && keys == GrannyButtons.None && now < nextSend) return;
        Granny_Send(request ?? GuestInput.Encode(keys));
        nextSend = now + 1;
    }

    private MatchPhase? previous;

    public void Publish(GameController game, int purpleWins, int yellowWins)
    {
        double now = Time.realtimeSinceStartupAsDouble;
        bool transition = previous != game.Phase;
        if (!transition && now < nextSend) return;

        // Match events go out immediately with a full baseline. Subsequent
        // position ticks also carry the phase and scores.
        if (transition)
        {
            input.Clear();
            foreach (var member in members.Values) member.input.Clear();
        }
        previous = game.Phase;
        var state = new WorldSnapshot {
            time = Time.unscaledTime, phase = game.Phase,
            purpleWins = purpleWins, yellowWins = yellowWins
        };
        game.CaptureScreens(state.screens);
        var players = game.TeamSlots ?? game.Players;
        state.mask = 0;
        for (int i = 0; i < players.Length; i++)
        {
            if (!game.InPlay(players[i])) continue;
            players[i].Capture(state, i);
            state.mask |= 1 << i;
        }
        for (int i = 0; i < game.Cars.Length; i++)
            state.cars[i] = game.Cars[i].Capture();
        game.Director?.Capture(state);
        Granny_Send(state.Encode(transition));
        nextSend = transition || now - nextSend >= SnapshotInterval
            ? now + SnapshotInterval : nextSend + SnapshotInterval;
    }

    public void Sample(out WorldSnapshot a, out WorldSnapshot b, out float blend) =>
        snapshots.Sample(Time.unscaledDeltaTime, out a, out b, out blend);

    // Extended rounds: effects and sounds that playback has reached, each one once.
    public bool TakeEvent(out RoundEvent item) => snapshots.TakeEvent(out item);

    public void Close() => Granny_Close();
}

internal sealed class RemoteGrannyInput : IGrannyInput
{
    private readonly GuestInput input;
    public RemoteGrannyInput(GuestInput input) { this.input = input; }
    public GrannyButtons Poll() => input.Take();
}
