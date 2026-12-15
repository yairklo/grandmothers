using System;
using System.Collections.Generic;
using System.IO;

internal enum MatchPhase : byte { Title, Play, PurpleWon, YellowWon }

// Fixed slots match the original game's ten lanes and a pool of 15 throws per granny.
// A free-for-all frame (two grannies, all 30 throws in flight) stays under 512 bytes.
// Team rooms add up to six more grannies (slot mask); their largest frame fits PacketLimit.
// Positions use hundredths of a world unit. The simulation never uses quantized values.
internal sealed class WorldSnapshot
{
    public const int Lanes = 10, PoolSize = 15, MaxPlayers = 8, PacketLimit = 2048;

    public struct Point
    {
        public float x, y;
        public Point(float x, float y) { this.x = x; this.y = y; }

        public Point Towards(Point next, float t)
        {
            float dx = next.x - x, dy = next.y - y;
            // Don't interpolate a car wrap or a granny sent back to an island.
            if (dx * dx + dy * dy > 16f) return this;
            return new Point(x + dx * t, y + dy * t);
        }
    }

    public struct Player
    {
        public Point position, aim;
        public float angle, opacity;
        public bool flipped, shooting, recovering, pointerVisible, bombHit;
    }

    public struct Entity
    {
        public Point position;
        public int sprite;
        public float angle;
        public bool active;
    }

    public float time;
    public MatchPhase phase;
    public int purpleWins, yellowWins;
    public int mask = 3; // occupied player slots: free-for-all uses 0 (purple) and 1 (yellow)
    public readonly float[] screens = new float[4]; // title, countdown, purple win, yellow win. -1 = hidden
    public readonly Player[] players = new Player[MaxPlayers];
    public readonly Entity[] cars = new Entity[Lanes];
    public readonly Entity[] shots = new Entity[MaxPlayers * PoolSize];

    private static void WritePoint(BinaryWriter writer, Point p)
    {
        writer.Write((short)Math.Round(p.x * 100));
        writer.Write((short)Math.Round(p.y * 100));
    }

    private static Point ReadPoint(BinaryReader reader) =>
        new Point(reader.ReadInt16() / 100f, reader.ReadInt16() / 100f);

    public string Encode(bool transition)
    {
        using var bytes = new MemoryStream(384);
        using var writer = new BinaryWriter(bytes);
        writer.Write(time);
        writer.Write((byte)phase);
        writer.Write(purpleWins);
        writer.Write(yellowWins);
        writer.Write((byte)mask);
        foreach (float value in screens) writer.Write((sbyte)Math.Round(value * 100));
        for (int i = 0; i < players.Length; i++)
        {
            if ((mask & (1 << i)) == 0) continue;
            Player p = players[i];
            WritePoint(writer, p.position);
            WritePoint(writer, p.aim);
            writer.Write((ushort)Math.Round(p.angle * 100));
            writer.Write((byte)Math.Round(p.opacity * 255));
            writer.Write((byte)((p.flipped ? 1 : 0) | (p.shooting ? 2 : 0) |
                (p.recovering ? 4 : 0) | (p.pointerVisible ? 8 : 0) | (p.bombHit ? 16 : 0)));
        }
        foreach (Entity car in cars)
        {
            WritePoint(writer, car.position);
            writer.Write((byte)car.sprite);
        }
        for (int i = 0; i < shots.Length; i++)
        {
            Entity shot = shots[i];
            if (!shot.active || (mask & (1 << i / PoolSize)) == 0) continue;
            writer.Write((byte)i);
            writer.Write((byte)shot.sprite);
            WritePoint(writer, shot.position);
            writer.Write((ushort)Math.Round(shot.angle * 100));
        }
        return (transition ? "!" : "=") + Convert.ToBase64String(bytes.GetBuffer(), 0, (int)bytes.Length);
    }

    public static WorldSnapshot Decode(string packet, int carTypes, int bombTypes)
    {
        if (packet.Length < 2 || packet.Length > PacketLimit || (packet[0] != '!' && packet[0] != '=')) return null;
        try
        {
            using var bytes = new MemoryStream(Convert.FromBase64String(packet.Substring(1)));
            using var reader = new BinaryReader(bytes);
            var frame = new WorldSnapshot {
                time = reader.ReadSingle(), phase = (MatchPhase)reader.ReadByte(),
                purpleWins = reader.ReadInt32(), yellowWins = reader.ReadInt32(), mask = reader.ReadByte()
            };
            if (!(frame.time >= 0 && frame.time < 1e8f) || frame.phase > MatchPhase.YellowWon ||
                frame.purpleWins < 0 || frame.yellowWins < 0) return null;
            for (int i = 0; i < frame.screens.Length; i++)
            {
                sbyte alpha = reader.ReadSByte();
                if (alpha != -100 && (alpha < 0 || alpha > 100)) return null;
                frame.screens[i] = alpha / 100f;
            }
            for (int i = 0; i < frame.players.Length; i++)
            {
                if ((frame.mask & (1 << i)) == 0) continue;
                var p = new Player {
                    position = ReadPoint(reader), aim = ReadPoint(reader),
                    angle = reader.ReadUInt16() / 100f, opacity = reader.ReadByte() / 255f
                };
                byte flags = reader.ReadByte();
                p.flipped = (flags & 1) != 0;
                p.shooting = (flags & 2) != 0;
                p.recovering = (flags & 4) != 0;
                p.pointerVisible = (flags & 8) != 0;
                p.bombHit = (flags & 16) != 0;
                frame.players[i] = p;
            }
            for (int i = 0; i < Lanes; i++)
            {
                frame.cars[i] = new Entity { position = ReadPoint(reader), sprite = reader.ReadByte() };
                if (frame.cars[i].sprite >= carTypes) return null;
            }
            while (bytes.Position < bytes.Length)
            {
                int slot = reader.ReadByte(), sprite = reader.ReadByte();
                if (slot >= frame.shots.Length || (frame.mask & (1 << slot / PoolSize)) == 0 ||
                    frame.shots[slot].active || sprite >= bombTypes) return null;
                frame.shots[slot] = new Entity {
                    active = true, sprite = sprite, position = ReadPoint(reader), angle = reader.ReadUInt16() / 100f
                };
            }
            return frame;
        }
        catch (FormatException) { return null; }
        catch (EndOfStreamException) { return null; }
    }
}

// Play one tick behind the host. Freeze on missing frames and skip stale history
// after a tab stall. A phase event starts a fresh timeline immediately.
internal sealed class SnapshotBuffer
{
    private const float Delay = 0.055f;
    private readonly List<WorldSnapshot> frames = new List<WorldSnapshot>(8);
    private float cursor;
    public bool HasFrames => frames.Count > 0;

    public bool Add(string packet, int carTypes, int bombTypes)
    {
        var next = WorldSnapshot.Decode(packet, carTypes, bombTypes);
        if (next == null) return false;
        if (HasFrames)
        {
            var last = frames[frames.Count - 1];
            if (next.time <= last.time) return false;
            if (packet[0] == '!' || last.phase != next.phase) frames.Clear();
        }
        if (!HasFrames) cursor = next.time - Delay;
        if (frames.Count == 8) frames.RemoveAt(0);
        frames.Add(next);
        return true;
    }

    public void Sample(float dt, out WorldSnapshot a, out WorldSnapshot b, out float blend)
    {
        float newest = frames[frames.Count - 1].time;
        float rate = newest - cursor < Delay ? 0.9f : 1f;
        cursor = Math.Min(newest, Math.Max(cursor + dt * rate, newest - Delay * 1.5f));
        while (frames.Count > 1 && frames[1].time <= cursor) frames.RemoveAt(0);
        a = frames[0];
        b = frames.Count > 1 ? frames[1] : a;
        blend = a == b ? 0 : Math.Max(0, (cursor - a.time) / (b.time - a.time));
    }
}
