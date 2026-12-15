using System;
using System.Collections.Generic;
using System.IO;

// The part of a snapshot that only an Extended round has: time of day, extra and
// exploded cars, pickups, each granny's powers and the latest events. A Classic
// snapshot has none of it.
internal sealed class ExtendedState
{
    // Powers is the number of GrannyChaos.PowerKind values. The other limits leave
    // some room above today's ChaosSettings; the largest frame still fits PacketLimit.
    public const int Powers = 9, MaxExtraCars = 16, MaxPickups = 8, MaxShieldHits = 15;

    public struct ExtraCar
    {
        public int lane;
        public bool active, exploded;
        public WorldSnapshot.Entity car; // position and sprite, when active
    }

    public struct Pickup
    {
        public byte id, power;
        public WorldSnapshot.Point position;
        public float age; // 0..1 of its lifetime
    }

    public float dayPosition; // DayNightCycle.Position, 0..1
    public int exploded;      // the ten lanes' own cars, one bit each
    public readonly List<ExtraCar> extraCars = new List<ExtraCar>();
    public readonly List<Pickup> pickups = new List<Pickup>();
    public readonly float[] powers = new float[WorldSnapshot.MaxPlayers * Powers]; // time left, 0..1. 0 = not active
    public readonly int[] shieldHits = new int[WorldSnapshot.MaxPlayers];
    public ushort lastEvent; // number of the last entry in events
    public readonly List<RoundEvent> events = new List<RoundEvent>();

    // The shorter way round from one time of day to another.
    public static float DayBetween(float a, float b, float t)
    {
        float change = b - a;
        if (change > .5f) change -= 1;
        if (change < -.5f) change += 1;
        float position = a + change * t;
        return position - (float)Math.Floor(position);
    }

    private static byte Part(float value) => (byte)Math.Round(Math.Min(1, Math.Max(0, value)) * 255);

    public void Write(BinaryWriter writer, int mask, float time)
    {
        writer.Write((ushort)((int)Math.Round(dayPosition * 65536) & 0xFFFF));
        writer.Write((ushort)exploded);
        int count = Math.Min(extraCars.Count, MaxExtraCars);
        writer.Write((byte)count);
        for (int i = 0; i < count; i++)
        {
            ExtraCar extra = extraCars[i];
            writer.Write((byte)(extra.lane | (extra.active ? 16 : 0) | (extra.exploded ? 32 : 0)));
            if (!extra.active) continue;
            WorldSnapshot.WritePoint(writer, extra.car.position);
            writer.Write((byte)extra.car.sprite);
        }
        count = Math.Min(pickups.Count, MaxPickups);
        writer.Write((byte)count);
        for (int i = 0; i < count; i++)
        {
            Pickup pickup = pickups[i];
            writer.Write(pickup.id);
            writer.Write(pickup.power);
            WorldSnapshot.WritePoint(writer, pickup.position);
            writer.Write(Part(pickup.age));
        }
        for (int player = 0; player < WorldSnapshot.MaxPlayers; player++)
        {
            if ((mask & (1 << player)) == 0) continue;
            int active = Math.Min(shieldHits[player], MaxShieldHits) << Powers;
            for (int power = 0; power < Powers; power++)
                if (powers[player * Powers + power] > 0) active |= 1 << power;
            writer.Write((ushort)active);
            for (int power = 0; power < Powers; power++)
                if ((active & (1 << power)) != 0) writer.Write(Math.Max((byte)1, Part(powers[player * Powers + power])));
        }
        writer.Write(lastEvent);
        writer.Write((byte)events.Count);
        foreach (RoundEvent item in events)
        {
            writer.Write((byte)((int)item.kind | item.power << 4));
            writer.Write(item.detail);
            writer.Write((byte)Math.Min(255, Math.Max(0, Math.Round((time - item.time) * 100))));
            WorldSnapshot.WritePoint(writer, item.position);
        }
    }

    // Null when anything is out of range.
    public static ExtendedState Read(BinaryReader reader, int mask, float time, int carTypes)
    {
        var state = new ExtendedState { dayPosition = reader.ReadUInt16() / 65536f, exploded = reader.ReadUInt16() };
        if (state.exploded >= 1 << WorldSnapshot.Lanes) return null;
        int count = reader.ReadByte();
        if (count > MaxExtraCars) return null;
        for (int i = 0; i < count; i++)
        {
            int flags = reader.ReadByte();
            var extra = new ExtraCar { lane = flags & 15, active = (flags & 16) != 0, exploded = (flags & 32) != 0 };
            if (flags >= 64 || extra.lane >= WorldSnapshot.Lanes) return null;
            if (extra.active)
            {
                extra.car = new WorldSnapshot.Entity {
                    position = WorldSnapshot.ReadPoint(reader), sprite = reader.ReadByte()
                };
                if (extra.car.sprite >= carTypes) return null;
            }
            state.extraCars.Add(extra);
        }
        count = reader.ReadByte();
        if (count > MaxPickups) return null;
        for (int i = 0; i < count; i++)
        {
            var pickup = new Pickup {
                id = reader.ReadByte(), power = reader.ReadByte(),
                position = WorldSnapshot.ReadPoint(reader), age = reader.ReadByte() / 255f
            };
            if (pickup.power >= Powers || state.pickups.Exists(other => other.id == pickup.id)) return null;
            state.pickups.Add(pickup);
        }
        for (int player = 0; player < WorldSnapshot.MaxPlayers; player++)
        {
            if ((mask & (1 << player)) == 0) continue;
            int active = reader.ReadUInt16();
            if (active >> Powers > MaxShieldHits) return null;
            state.shieldHits[player] = active >> Powers;
            for (int power = 0; power < Powers; power++)
            {
                if ((active & (1 << power)) == 0) continue;
                float left = reader.ReadByte() / 255f;
                if (left == 0) return null;
                state.powers[player * Powers + power] = left;
            }
        }
        state.lastEvent = reader.ReadUInt16();
        count = reader.ReadByte();
        if (count > RoundEventLog.Capacity) return null;
        for (int i = 0; i < count; i++)
        {
            int kind = reader.ReadByte();
            var item = new RoundEvent {
                kind = (RoundEventKind)(kind & 15), power = (byte)(kind >> 4), detail = reader.ReadByte(),
                time = time - reader.ReadByte() / 100f, position = WorldSnapshot.ReadPoint(reader)
            };
            if (item.kind > RoundEventKind.CarExploded || item.power >= Powers ||
                (item.kind == RoundEventKind.CarExploded && item.detail >= carTypes) ||
                (item.kind == RoundEventKind.CurseLanded && item.detail >= WorldSnapshot.MaxPlayers)) return null;
            state.events.Add(item);
        }
        return state;
    }
}
