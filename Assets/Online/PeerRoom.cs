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
    public Grandmother.Step GuestStep { get; private set; }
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
        GuestStep = Grandmother.Step.None;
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
                if (IsHost ? AcceptInput(data) : snapshots.Add(data))
                    deadline = now + SilenceTimeout;
            }
        }

        if (now > deadline)
            Error = connected ? "Lost contact with the other player." : "Connection timed out. Try another room.";
    }

    // The guest may send a single direction or heartbeat, never a transform or clock.
    private bool AcceptInput(string data)
    {
        switch (data)
        {
            case ".": return true;
            case "Up": GuestStep = Grandmother.Step.Up; break;
            case "Down": GuestStep = Grandmother.Step.Down; break;
            case "Left": GuestStep = Grandmother.Step.Left; break;
            case "Right": GuestStep = Grandmother.Step.Right; break;
            default: return false;
        }
        return true;
    }

    public void SendInput(Grandmother.Step step)
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (step == Grandmother.Step.None && now < nextSend) return;
        Granny_Send(step == Grandmother.Step.None ? "." : step.ToString());
        nextSend = now + 1;
    }

    public void Publish(float elapsed, Vector3 first, Vector3 second)
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (now < nextSend) return;
        var frame = new WorldSnapshot { elapsed = elapsed, first = first, second = second };
        Granny_Send(JsonUtility.ToJson(frame));
        nextSend = now + SnapshotInterval;
    }

    public WorldSnapshot Sample(float deltaTime) => snapshots.Sample(deltaTime);
    public void Close() => Granny_Close();
}
