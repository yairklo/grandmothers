using System;
using GrannyChaos;
using System.Collections.Generic;

// A model of SampleScene's field, taken from the scene and prefab files:
// car lanes and colliders, the river with its bridge gap, bushes, walls, the
// flags, knock-back islands (Grandmother.ReturnLastIsland) and recovery times.
// Physics is approximated: a step into scenery doesn't happen.
internal sealed class FieldSim
{
    public struct Box
    {
        public float MinX, MaxX, MinY, MaxY;
        public Box(float minX, float maxX, float minY, float maxY) { MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY; }
        public static Box Around(float x, float y, float hw, float hh) => new Box(x - hw, x + hw, y - hh, y + hh);
        public bool Overlaps(Box o) => MinX < o.MaxX && o.MinX < MaxX && MinY < o.MaxY && o.MinY < MaxY;
    }

    public static readonly float[] LaneX = { -36.8f, -25.5f, -20.4f, -15.2f, -10.1f, 10.1f, 15.4f, 20.3f, 25.6f, 37f };
    public static readonly bool[] LaneUp = { true, false, false, true, true, false, false, true, true, false };
    public const float FieldLimit = 30;
    // Car prefab polygon: x -2.77..1.82, y -4.5..3.93 (flipped for upward cars).
    private const float CarHalfW = 2.297f, CarOffX = -0.477f, CarHalfH = 4.215f, CarOffY = -0.285f;
    private const float BodyHalfW = 1, BodyHalfH = 1.75f, BodyOffY = -0.3f;

    public static readonly List<Box> Scenery = new List<Box>
    {
        new Box(-4.5f, 3.1f, 2.7f, 29.7f),     // river collider
        new Box(-4.7f, 3.0f, -33.1f, -4.4f),   // river collider (1); the bridge is the gap
        new Box(-49.6f, 49.6f, -32f, -27f), new Box(-57.2f, 57.2f, 27f, 32f),
        new Box(-53f, -48f, -29.8f, 29.7f), new Box(48f, 53f, -28.4f, 28.4f),
        Bush(-43.8f, -18f), Bush(-47.1f, 17.8f), Bush(-31.1f, 26.7f), Bush(30.1f, -27.2f), Bush(47.7f, 16.6f),
        Bush(43.1f, -27.2f, .73f), Bush(45.2f, -19.6f), Bush(30.4f, 5.8f), Bush(-30.7f, -8.5f), Bush(-31.6f, -10.4f, .73f),
    };
    private static Box Bush(float x, float y, float s = 1) => new Box(x - 2.05f * s, x + 2.05f * s, y - 1.95f * s, y + 2.15f * s);

    private readonly Random random;
    private readonly float[] carY, carSpeed, carNow; // position, own speed, speed behind a slower car
    private readonly int[] lane;
    private int wanted = int.MaxValue;
    private int cars; // on the road now: the ten and the first few extra ones
    public readonly int Id;
    public float X, Y;               // granny transform
    private readonly float startX;
    private float startY;
    public void StartRow(float offset) { startY += offset; Y = startY; } // teammates start in rows
    private float recoverUntil;
    public int Hits;
    public static bool Trace = Environment.GetEnvironmentVariable("BOT_TRACE") == "1";
    public float Time;

    // Extended rules, all off by default. Extra cars follow Car.FollowSpeed and
    // come back up to 10 units late, as in the game.
    public float TrafficSpeed = 1, Hop = 1, WorldSpeed = 1;
    public bool Frozen, Reversed;
    private readonly float[] goneUntil;

    // A duel (Duel.cs) adds a character and a shield.
    public CharacterPower Power;
    public Func<bool> Shield;
    private readonly float[] passUntil;
    public bool Held => Time < 3.75f;
    public bool Down => Time < recoverUntil;
    private float NextHop => Power == null ? Hop : Power.Hop(Hop);

    public FieldSim(int id, int seed, int extraCars = 0)
    {
        cars = 10 + extraCars;
        carY = new float[cars];
        carSpeed = new float[cars];
        carNow = new float[cars];
        goneUntil = new float[cars];
        passUntil = new float[cars];
        lane = new int[cars];
        Id = id;
        random = new Random(seed);
        startX = id == 1 ? -45.4f : 45.5f;
        startY = id == 1 ? -8.8f : -9.4f;
        X = startX;
        Y = startY;
        for (int i = 0; i < 10; i++)
        {
            lane[i] = i;
            carSpeed[i] = carNow[i] = Speed(i);
            carY[i] = (float)(random.NextDouble() * 60 - 30);
        }
        for (int i = 10; i < cars; i++)
        {
            lane[i] = random.Next(10);
            carSpeed[i] = carNow[i] = Speed(lane[i]);
            carY[i] = Entry(i, 4 + (float)random.NextDouble() * 16);
        }
    }

    // The waves of traffic as in ChaosDirector.TickTraffic with ChaosSettings.asset, up to 1.4x and all the
    // extra cars. An extra one that isn't wanted any more leaves once it reaches the end of the road.
    public static float Rise = 140, Hold = 8, Fall = 40, Calm = 42;
    public static float Level(float time) => ChaosMath.TrafficWave(time - 3.75f, 20, Rise, Hold, Fall, Calm);

    public void BuildUp()
    {
        float level = Level(Time);
        int extra = carY.Length - 10;
        TrafficSpeed = 1 + 0.4f * level;
        wanted = 10 + Math.Min(extra, (int)(level * extra + 0.5f));
        while (cars < wanted)
        {
            carY[cars] = Entry(cars, 4 + (float)random.NextDouble() * 16);
            cars++;
        }
    }

    private float Entry(int i, float beyond)
    {
        int way = LaneUp[lane[i]] ? 1 : -1;
        for (int j = 0; j < cars; j++)
            if (j != i && lane[j] == lane[i] && Time >= goneUntil[j]) beyond = ChaosMath.EntryDistance(beyond, -FieldLimit - way * carY[j]);
        return -way * (FieldLimit + beyond);
    }

    // The smallest distance between two cars of a lane.
    public float Closest()
    {
        float closest = float.PositiveInfinity;
        for (int i = 0; i < cars; i++)
            for (int j = 0; j < i; j++)
                if (lane[i] == lane[j] && Time >= goneUntil[i] && Time >= goneUntil[j]) closest = Math.Min(closest, Math.Abs(carY[i] - carY[j]));
        return closest;
    }

    // A Car Buster hit: off the road for a while.
    public void Explode(int car) { goneUntil[car] = Time + 2.5f; }

    private float Follow(int i, out float room)
    {
        room = float.PositiveInfinity;
        float result = carSpeed[i];
        if (cars == 10) return result;
        for (int j = 0; j < cars; j++)
        {
            if (j == i || lane[j] != lane[i] || Time < goneUntil[j]) continue;
            float gap = (carY[j] - carY[i]) * (LaneUp[lane[i]] ? 1 : -1);
            result = Math.Min(result, ChaosMath.FollowSpeed(carSpeed[i], gap, carNow[j]));
            if (gap > 0) room = Math.Min(room, Math.Max(0, gap - ChaosMath.CarSpacing));
        }
        return result;
    }

    private float Speed(int i) => i == 0 || i == 9 ? random.Next(7, 12) : random.Next(12, 18);

    public static bool Blocked(float bodyX, float bodyY, float grow = 0)
    {
        Box b = Box.Around(bodyX, bodyY, BodyHalfW + grow, BodyHalfH + grow);
        foreach (Box s in Scenery) if (b.Overlaps(s)) return true;
        return false;
    }

    private Box CarBox(int i) => Box.Around(LaneX[lane[i]] + CarOffX, carY[i] + (LaneUp[lane[i]] ? -CarOffY : CarOffY), CarHalfW, CarHalfH);
    private Box BodyBox => Box.Around(X, Y + BodyOffY, BodyHalfW, BodyHalfH);
    public bool Won => Id == 2 ? BodyBox.Overlaps(new Box(-45.6f, -41.3f, -31.9f, 31f))
                               : BodyBox.Overlaps(new Box(40.6f, 45.8f, -32.9f, 30.9f));
    public static float Goal(int id) => id == 2 ? -41.3f - 0.5f : 40.6f + 0.5f;

    public void Fill(BotView v)
    {
        v.Playing = true;
        v.Recovering = Time < 3.75f || Time < recoverUntil;
        v.CanFire = false;
        v.X = X; v.Y = Y + BodyOffY; v.HalfWidth = BodyHalfW; v.HalfHeight = BodyHalfH;
        v.OriginX = X; v.OriginY = Y;
        v.StepDistance = Hop; v.NextHop = NextHop; v.StepTime = 0;
        v.WorldSpeed = WorldSpeed; v.Frozen = Frozen; v.Reversed = Reversed;
        v.TargetCount = 0; v.ShotCount = 0;
        v.CarCount = cars;
        if (v.Cars.Length < cars) v.Cars = new LaneCar[cars];
        for (int i = 0; i < cars; i++)
        {
            Box c = CarBox(i);
            bool up = LaneUp[lane[i]];
            float scale = TrafficSpeed * WorldSpeed;
            v.Cars[i] = new LaneCar {
                Visible = Time >= goneUntil[i], X = (c.MinX + c.MaxX) / 2, HalfWidth = CarHalfW, Y = (c.MinY + c.MaxY) / 2, HalfHeight = CarHalfH,
                VelocityY = (up ? carNow[i] : -carNow[i]) * scale, WrapLimit = FieldLimit,
                RespawnY = (up ? -FieldLimit : FieldLimit) + ((c.MinY + c.MaxY) / 2 - carY[i]),
                RespawnSpeed = carSpeed[i] * scale * 1.25f
            };
        }
    }

    public void Step(GrannyButtons keys, float dt)
    {
        Time += dt;
        if (Time >= 3.75f && Time >= recoverUntil)
        {
            float dx = 0, dy = 0;
            if ((keys & GrannyButtons.Up) != 0) { dx = 0; dy = 1; }
            if ((keys & GrannyButtons.Down) != 0) { dx = 0; dy = -1; }
            if ((keys & GrannyButtons.Right) != 0) { dx = 1; dy = 0; }
            if ((keys & GrannyButtons.Left) != 0) { dx = -1; dy = 0; }
            float hop = NextHop;
            if (Frozen) dx = dy = 0;
            if (Power != null && (dx != 0 || dy != 0)) Power.Hopped(Hop);
            dx *= Reversed ? -hop : hop;
            dy *= Reversed ? -hop : hop;
            if ((dx != 0 || dy != 0) && !Blocked(X + dx, Y + dy + BodyOffY)) { X += dx; Y += dy; }
        }
        else if (Time < 3.75f) { X = startX; Y = startY; }

        for (int i = 0; i < cars; i++)
        {
            if (goneUntil[i] > 0)
            {
                if (Time < goneUntil[i]) continue;
                goneUntil[i] = 0;
                carY[i] = Entry(i, (float)random.NextDouble() * 6);
            }
            bool up = LaneUp[lane[i]];
            carNow[i] = Follow(i, out float room);
            carY[i] += (up ? 1 : -1) * Math.Min(carNow[i] * TrafficSpeed * WorldSpeed * dt, room);
            if (up ? carY[i] > FieldLimit : carY[i] < -FieldLimit)
            {
                if (i >= wanted && i == cars - 1) { cars--; continue; }
                carY[i] = Entry(i, i < 10 ? 0 : (float)random.NextDouble() * 10);
                carSpeed[i] = Speed(lane[i]);
                carNow[i] = Follow(i, out _);
            }
            if (Time < recoverUntil || Time < passUntil[i] || !CarBox(i).Overlaps(BodyBox)) continue;
            bool shield = Shield != null && Shield();
            if (shield || Power != null && Power.TryHelmet())
            {
                if (!shield) HelmetBlocks++;
                passUntil[i] = Time + 1.2f;
                continue;
            }
            Hits++;
            if (Trace) Console.WriteLine($"  hit t={Time:0.0} car {i} at x={X:0.0} y={Y:0.0} carY={carY[i]:0.0} v={carSpeed[i]}");
            ReturnLastIsland(lane[i]);
            recoverUntil = Time + Recovery;
            Power?.Knocked();
        }
    }

    public int HelmetBlocks { get; private set; }

    private float Recovery => 2 * (Power == null ? 1 : Power.RecoveryFactor);

    // A throw sends her all the way back.
    public void Struck()
    {
        X = startX;
        Y = startY;
        recoverUntil = Time + Recovery;
        Power?.Knocked();
    }

    public bool Touches(float x, float y, float radius) => BodyBox.Overlaps(Box.Around(x, y, radius, radius));
    public bool CarTouches(int i, float x, float y, float radius) => Time >= goneUntil[i] && CarBox(i).Overlaps(Box.Around(x, y, radius, radius));
    public int CarsNow => cars;

    private void ReturnLastIsland(int car)
    {
        if (Id == 2)
            X = car < 1 ? -29.9f : car < 5 ? -6f : car < 9 ? 29.8f : startX;
        else
            X = car > 8 ? 29.8f : car > 4 ? 5f : car > 0 ? -29.9f : startX;
        if (X == startX) Y = startY;
        // Physics pushes her out of a bush she lands in.
        for (float r = 0.25f; Blocked(X, Y + BodyOffY) && r < 6; r += 0.25f)
            foreach (var (ox, oy) in new[] { (r, 0f), (-r, 0f), (0f, r), (0f, -r) })
                if (!Blocked(X + ox, Y + oy + BodyOffY)) { X += ox; Y += oy; break; }
    }
}
