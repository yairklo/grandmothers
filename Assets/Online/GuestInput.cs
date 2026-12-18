using System;
using System.Collections.Generic;

[Flags]
internal enum GrannyButtons { None = 0, Up = 1, Down = 2, Right = 4, Left = 8, Fire = 16 }

// A key takes one press at a time, but a phone's buttons take as many fingers as there are: a shaking
// hand on the touch buttons moved a granny far faster than anyone can on a keyboard. Every player
// steps at most once per Gap, on every device. A press that comes too soon is kept and taken when
// the gap ends, only the latest one, so a fast player loses nothing and a burst leaves no trail.
internal sealed class StepGate
{
    public const float Gap = 0.1f; // 10 steps a second. The bots step every 0.15 s or more.
    private const float Slack = 0.004f; // frames come a little early or late: 60 fps still gives every sixth frame
    private const GrannyButtons Steps = GrannyButtons.Up | GrannyButtons.Down | GrannyButtons.Right | GrannyButtons.Left;
    private float next = float.NegativeInfinity;
    private GrannyButtons waiting;

    public GrannyButtons Pass(GrannyButtons keys, float now)
    {
        GrannyButtons step = keys & Steps;
        if (step != GrannyButtons.None) waiting = step;
        keys &= ~Steps;
        if (waiting == GrannyButtons.None || now < next - Slack) return keys;
        keys |= waiting;
        waiting = GrannyButtons.None;
        next = now + Gap;
        return keys;
    }

    public void Clear() => waiting = GrannyButtons.None;
}

// One entry per key-down frame, including simultaneous movement and fire.
// Draining a burst in Poll must not collapse two separate presses into one.
internal sealed class GuestInput
{
    private readonly Queue<GrannyButtons> pending = new Queue<GrannyButtons>();
    public bool Start { get; private set; }
    public bool Restart { get; private set; }
    public int Character { get; private set; } = -1; // who they want to play, -1 until they say
    public string Name { get; private set; } // sanitized player name, null until they say
    public int Pick { get; private set; } // team rooms: 1 purple, 2 yellow, 0 none this frame

    public static string Encode(GrannyButtons keys)
    {
        if (keys == GrannyButtons.None) return ".";
        return ((keys & GrannyButtons.Up) != 0 ? "U" : "") +
               ((keys & GrannyButtons.Down) != 0 ? "D" : "") +
               ((keys & GrannyButtons.Right) != 0 ? "R" : "") +
               ((keys & GrannyButtons.Left) != 0 ? "L" : "") +
               ((keys & GrannyButtons.Fire) != 0 ? "Fire" : "");
    }

    public bool Accept(string data)
    {
        if (data == ".") return true;
        if (data == "Start") { Start = true; return true; }
        if (data == "Restart") { Restart = true; return true; }
        if (data == "Pick1" || data == "Pick2") { Pick = data[4] - '0'; return true; }
        if (data.Length == 5 && data.StartsWith("Char", StringComparison.Ordinal))
        {
            int wish = data[4] - '0';
            if (wish < 0 || wish >= CharacterPower.Count) return false;
            Character = wish;
            return true;
        }
        if (data.StartsWith(PlayerNames.RequestPrefix, StringComparison.Ordinal))
        {
            if (data.Length > PlayerNames.MaxRequestLength) return false;
            string clean = PlayerNames.Sanitize(data.Substring(PlayerNames.RequestPrefix.Length));
            if (clean.Length == 0) return false;
            Name = clean;
            return true;
        }
        if (data.Length > 8 || pending.Count >= 32) return false;
        GrannyButtons keys = GrannyButtons.None;
        if (data.Contains("U")) keys |= GrannyButtons.Up;
        if (data.Contains("D")) keys |= GrannyButtons.Down;
        if (data.Contains("R")) keys |= GrannyButtons.Right;
        if (data.Contains("L")) keys |= GrannyButtons.Left;
        if (data.EndsWith("Fire", StringComparison.Ordinal)) keys |= GrannyButtons.Fire;
        if (Encode(keys) != data) return false;
        pending.Enqueue(keys);
        return true;
    }

    public GrannyButtons Take() => pending.Count == 0 ? GrannyButtons.None : pending.Dequeue();
    public void BeginFrame() { Start = Restart = false; Pick = 0; }
    public void Clear() { BeginFrame(); pending.Clear(); }
}
