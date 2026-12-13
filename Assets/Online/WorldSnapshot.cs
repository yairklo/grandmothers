using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
internal struct WorldSnapshot
{
    public float elapsed;
    public Vector3 first;
    public Vector3 second;
}

// Play just behind the host. Use one timeline for the two players and traffic,
// freeze on a missing update and skip old history after a long browser stall.
internal sealed class SnapshotBuffer
{
    private const float Delay = 0.1f;
    private const int Capacity = 8;
    private readonly List<WorldSnapshot> frames = new List<WorldSnapshot>(Capacity);
    private float cursor;

    public bool HasFrames => frames.Count > 0;

    public bool Add(string json)
    {
        WorldSnapshot next;
        try
        {
            next = JsonUtility.FromJson<WorldSnapshot>(json);
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (!(next.elapsed > 0 && next.elapsed < float.PositiveInfinity &&
              next.first.sqrMagnitude < float.PositiveInfinity && next.second.sqrMagnitude < float.PositiveInfinity))
            return false;

        if (HasFrames && next.elapsed <= frames[frames.Count - 1].elapsed) return false;
        if (!HasFrames) cursor = next.elapsed - Delay;
        if (frames.Count == Capacity) frames.RemoveAt(0);
        frames.Add(next);
        return true;
    }

    public WorldSnapshot Sample(float deltaTime)
    {
        float newest = frames[frames.Count - 1].elapsed;
        // Slightly slow playback to refill the buffer after a gap, without rewinding.
        float rate = newest - cursor < Delay ? 0.9f : 1f;
        cursor = Mathf.Clamp(cursor + deltaTime * rate, newest - Delay * 1.5f, newest);
        while (frames.Count > 1 && frames[1].elapsed <= cursor)
            frames.RemoveAt(0);

        var a = frames[0];
        if (frames.Count == 1 || cursor <= a.elapsed) return a;

        var b = frames[1];
        float t = Mathf.InverseLerp(a.elapsed, b.elapsed, cursor);
        return new WorldSnapshot
        {
            elapsed = cursor,
            first = Vector3.Lerp(a.first, b.first, t),
            second = Vector3.Lerp(a.second, b.second, t)
        };
    }
}
