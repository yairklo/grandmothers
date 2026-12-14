using System.Runtime.InteropServices;
using UnityEngine;

// One room per WebGL instance. The browser owns signaling and the data channel.
// Poll on Unity's main loop so an old channel can never call into a new game.
internal sealed class PeerRoom
{
#if UNITY_WEBGL && !UNITY_EDITOR
    public static bool Supported => true;
    [DllImport("__Internal")] private static extern void Granny_Connect(string code);
    [DllImport("__Internal")] private static extern string Granny_Receive();
    [DllImport("__Internal")] private static extern void Granny_Send(string data);
    [DllImport("__Internal")] private static extern void Granny_Close();
#else
    public static bool Supported => false;
    private static void Granny_Connect(string code) { }
    private static string Granny_Receive() => null;
    private static void Granny_Send(string data) { }
    private static void Granny_Close() { }
#endif

    private const double ConnectTimeout = 20;
    private const double SilenceTimeout = 10;
    private const double SnapshotInterval = 1.0 / 20;

    public bool IsHost { get; }
    public string Code { get; private set; }
    public string Error { get; private set; }
    private readonly GuestInput input = new GuestInput();
    public GrannyButtons GuestStep => input.Take();
    public bool StartRequested => input.Start;
    public bool RestartRequested => input.Restart;
    public bool Ready => connected && (IsHost || snapshots.HasFrames);

    private readonly SnapshotBuffer snapshots = new SnapshotBuffer();
    private bool connected;
    private double deadline;
    private double nextSend;

    public PeerRoom(string code)
    {
        IsHost = string.IsNullOrEmpty(code);
        deadline = Time.realtimeSinceStartupAsDouble + ConnectTimeout;
        Granny_Connect(code);
    }

    public void Poll()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        input.BeginFrame();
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
                if (IsHost ? input.Accept(data) :
                    snapshots.Add(data, GameController.NumCarsTypes, Grandmother.BombTypes.Length))
                    deadline = now + SilenceTimeout;
            }
        }

        if (now > deadline)
            Error = connected ? "Lost contact with the other player." : "Connection timed out. Try another room.";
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
        if (transition) input.Clear();
        previous = game.Phase;
        var state = new WorldSnapshot {
            time = Time.unscaledTime, phase = game.Phase,
            purpleWins = purpleWins, yellowWins = yellowWins
        };
        game.CaptureScreens(state.screens);
        for (int i = 0; i < game.Players.Length; i++) game.Players[i].Capture(state, i);
        for (int i = 0; i < game.Cars.Length; i++)
        {
            Car car = game.Cars[i];
            Vector3 pos = car.transform.position;
            var sprite = car.GetComponent<SpriteRenderer>().sprite;
            state.cars[i] = new WorldSnapshot.Entity {
                position = new WorldSnapshot.Point(pos.x, pos.y),
                sprite = System.Array.IndexOf(GameController.CarsTypes, sprite)
            };
        }
        Granny_Send(state.Encode(transition));
        nextSend = transition || now - nextSend >= SnapshotInterval
            ? now + SnapshotInterval : nextSend + SnapshotInterval;
    }

    public void Sample(out WorldSnapshot a, out WorldSnapshot b, out float blend) =>
        snapshots.Sample(Time.unscaledDeltaTime, out a, out b, out blend);

    public void Close() => Granny_Close();
}

internal sealed class RemoteGrannyInput : IGrannyInput
{
    private readonly PeerRoom room;
    public RemoteGrannyInput(PeerRoom room) { this.room = room; }
    public GrannyButtons Poll() => room.GuestStep;
}
