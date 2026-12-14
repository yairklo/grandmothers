using System;

// What a bot knows about one lane: the car body, where it seems to be, and how
// it moves. Cars drive along y; a granny crosses the road along x.
internal struct LaneCar
{
    public bool Visible;      // false while the bot hasn't noticed this car yet
    public float X, HalfWidth;
    public float Y, HalfHeight;
    public float VelocityY;   // units per second, signed
    public float WrapLimit;   // > 0: past +/-WrapLimit the car reappears at RespawnY
    public float RespawnY;
    public float RespawnSpeed;
}

internal struct BotBody
{
    public float Y, HalfWidth, HalfHeight;
}

internal enum BotMove { Wait, Forward, Back }

// Time-to-collision planning for a granny that moves in whole steps.
// Pure math, no UnityEngine, so Tools~/BotTests can run it.
internal static class BotPlanner
{
    public const float Never = float.PositiveInfinity;
    public const int MaxSteps = 40;

    public static bool InLane(LaneCar[] cars, int count, float x, float bodyHalfWidth)
    {
        for (int i = 0; i < count; i++)
            if (Math.Abs(x - cars[i].X) < cars[i].HalfWidth + bodyHalfWidth) return true;
        return false;
    }

    // First step count k >= 1 that leaves us outside every lane.
    public static int StepsToClear(LaneCar[] cars, int count, float x, int direction, float stepDistance,
        float bodyHalfWidth)
    {
        for (int k = 1; k < MaxSteps; k++)
            if (!InLane(cars, count, x + direction * k * stepDistance, bodyHalfWidth)) return k;
        return MaxSteps;
    }

    // Earliest time in [from, to] at which the car overlaps the body's rows, or Never.
    public static float HitTime(in LaneCar car, BotBody body, float from, float to, bool predictRespawn)
    {
        if (!car.Visible || to < from) return Never;
        float reach = car.HalfHeight + body.HalfHeight;
        float wrapAt = Never;
        if (car.WrapLimit > 0 && car.VelocityY != 0)
        {
            float edge = car.VelocityY > 0 ? car.WrapLimit : -car.WrapLimit;
            wrapAt = Math.Max(0, (edge - car.Y) / car.VelocityY);
        }
        float hit = Overlap(car.Y, car.VelocityY, body.Y, reach, 0, wrapAt, from, to);
        if (hit != Never || !predictRespawn || wrapAt == Never) return hit;

        // After it leaves the road the car starts over from its edge, maybe faster.
        float speed = Math.Max(Math.Abs(car.VelocityY), car.RespawnSpeed);
        return Overlap(car.RespawnY, Math.Sign(car.VelocityY) * speed, body.Y, reach, wrapAt, Never, from, to);
    }

    // A car at y0 at time t0 moving at v, existing until `until`.
    private static float Overlap(float y0, float v, float bodyY, float reach, float t0, float until,
        float from, float to)
    {
        float enter, exit;
        if (v == 0)
        {
            if (Math.Abs(y0 - bodyY) >= reach) return Never;
            enter = t0;
            exit = until;
        }
        else
        {
            float a = t0 + (bodyY - reach - y0) / v, b = t0 + (bodyY + reach - y0) / v;
            enter = Math.Max(t0, Math.Min(a, b));
            exit = Math.Min(until, Math.Max(a, b));
        }
        float start = Math.Max(enter, from), end = Math.Min(exit, to);
        return start <= end ? start : Never;
    }

    // Press a step every stepTime, `steps` times along direction (0 = stand still),
    // then stay on the last spot until `horizon`. Returns when a car would first
    // touch us, with `margin` seconds of slack on every spot, or Never.
    public static float PathHit(LaneCar[] cars, int count, BotBody body, float x, int direction, int steps,
        float stepDistance, float stepTime, float margin, float horizon, bool predictRespawn)
    {
        if (direction == 0) steps = 0;
        float first = Never;
        for (int k = 0; k <= steps; k++)
        {
            float px = x + direction * k * stepDistance;
            // A press moves us on the next frame: we leave x right away and reach
            // spot k (k >= 1) at (k - 1) * stepTime.
            float arrive = k == 0 ? 0 : (k - 1) * stepTime;
            float leave = k == steps ? Math.Max(horizon, arrive) : k == 0 ? 0 : k * stepTime;
            float from = Math.Max(0, arrive - margin), to = leave + margin;
            for (int i = 0; i < count; i++)
            {
                if (Math.Abs(px - cars[i].X) >= cars[i].HalfWidth + body.HalfWidth) continue;
                first = Math.Min(first, HitTime(cars[i], body, from, to, predictRespawn));
            }
        }
        return first;
    }

    // Step forward when the whole way to the next clear spot is safe. Otherwise
    // wait where we are if that is safe, else back off, else take the plan that
    // keeps us clear the longest. `blocked` reports that a car is in the way.
    public static BotMove Decide(LaneCar[] cars, int count, BotBody body, float x, int forward,
        float stepDistance, float stepTime, float margin, bool predictRespawn, out bool blocked)
    {
        int ahead = StepsToClear(cars, count, x, forward, stepDistance, body.HalfWidth);
        float linger = stepTime + margin;
        float aheadEnd = (ahead - 1) * stepTime + linger;
        float go = PathHit(cars, count, body, x, forward, ahead, stepDistance, stepTime, margin, aheadEnd,
            predictRespawn);
        blocked = go != Never;
        if (!blocked) return BotMove.Forward;
        if (!InLane(cars, count, x, body.HalfWidth)) return BotMove.Wait;

        float hold = Math.Max(aheadEnd, 1.5f);
        float stay = PathHit(cars, count, body, x, 0, 0, stepDistance, stepTime, margin, hold, predictRespawn);
        if (stay == Never) return BotMove.Wait;

        int behind = StepsToClear(cars, count, x, -forward, stepDistance, body.HalfWidth);
        float back = PathHit(cars, count, body, x, -forward, behind, stepDistance, stepTime, margin,
            (behind - 1) * stepTime + linger, predictRespawn);
        if (back == Never) return BotMove.Back;
        if (go >= back && go >= stay) return BotMove.Forward;
        return back >= stay ? BotMove.Back : BotMove.Wait;
    }

    // Seconds until an arrow turning at degPerSecond points at targetDeg.
    public static float TimeToAlign(float aimDeg, float targetDeg, float degPerSecond)
    {
        if (Math.Abs(degPerSecond) < 1f) return Never;
        float delta = (targetDeg - aimDeg) * Math.Sign(degPerSecond);
        delta = (delta % 360f + 360f) % 360f;
        return delta / Math.Abs(degPerSecond);
    }

    // Closest approach of a throw to a point: time and distance. Time < 0 means it is moving away.
    public static float ClosestApproach(float px, float py, float vx, float vy, float tx, float ty,
        out float distance)
    {
        float rx = tx - px, ry = ty - py, speed2 = vx * vx + vy * vy;
        float t = speed2 > 0 ? (rx * vx + ry * vy) / speed2 : 0;
        float cx = rx - vx * t, cy = ry - vy * t;
        distance = (float)Math.Sqrt(cx * cx + cy * cy);
        return t;
    }
}
