using System.Collections.Generic;

// Things that happen at one moment of an Extended round and are only seen and
// heard: the state they leave behind (a missing pickup, a new power) travels in
// the snapshot itself. Host and guests play them in ChaosDirector.Play.
internal enum RoundEventKind : byte
{
    PickupAppeared, PickupFaded,
    PickupCollected, // low nibble = recipient slot + 1, bit 4 = refresh

    CurseLanded,   // detail: the victim's slot
    ShieldBlocked,
    PowerExpired,  // recipient slot + 1
    PoweredThrow,  // detail: how many items flew
    CarExploded    // detail: the car's sprite
}

internal struct RoundEvent
{
    public RoundEventKind kind;
    public byte power, detail;
    public WorldSnapshot.Point position;
    public float time; // on the host's clock, like WorldSnapshot.time
}

// Host: number the events of a room and repeat each one in a few snapshots, so
// that a guest who skips a frame still hears of it.
internal sealed class RoundEventLog
{
    public const int Capacity = 16;
    private const int Repeats = 5;
    private readonly List<RoundEvent> recent = new List<RoundEvent>(Capacity);
    private readonly List<int> sent = new List<int>(Capacity);
    private ushort last; // number of the newest event, wraps around

    public void Add(RoundEvent item)
    {
        if (recent.Count == Capacity)
        {
            recent.RemoveAt(0);
            sent.RemoveAt(0);
        }
        recent.Add(item);
        sent.Add(0);
        last++;
    }

    // Call once for every snapshot that goes out.
    public void CopyTo(ExtendedState state)
    {
        state.lastEvent = last;
        state.events.AddRange(recent);
        for (int i = recent.Count - 1; i >= 0; i--)
        {
            if (++sent[i] < Repeats) continue;
            recent.RemoveAt(i);
            sent.RemoveAt(i);
        }
    }
}

// Guest: each event once, when playback reaches it. Someone who joins during a
// round hears nothing of what happened before the first snapshot.
internal sealed class RoundEventQueue
{
    private const float Stale = 1.5f; // seconds; after a tab stall don't play them all at once
    private readonly Queue<RoundEvent> waiting = new Queue<RoundEvent>();
    private ushort last;
    private bool joined;

    public void Accept(ExtendedState state)
    {
        for (int i = 0; joined && i < state.events.Count; i++)
        {
            ushort number = (ushort)(state.lastEvent - state.events.Count + 1 + i);
            if (After(number)) waiting.Enqueue(state.events[i]);
        }
        if (!joined || After(state.lastEvent)) last = state.lastEvent;
        joined = true;
    }

    private bool After(ushort number) => (short)(number - last) > 0;

    public bool TryTake(float now, out RoundEvent item)
    {
        while (waiting.Count > 0 && waiting.Peek().time <= now)
        {
            item = waiting.Dequeue();
            if (now - item.time <= Stale) return true;
        }
        item = default;
        return false;
    }
}
