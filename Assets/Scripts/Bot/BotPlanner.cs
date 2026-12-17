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

internal enum BotMove { Back = -1, Wait = 0, Forward = 1 }

// Time-to-collision planning for a granny that moves in whole steps.
// Pure math, no UnityEngine, so Tools~/BotTests can run it.
internal static class BotPlanner
{
    public const float Never = float.PositiveInfinity;

    public static bool InLane(LaneCar[] cars, int count, float x, float bodyHalfWidth)
    {
        for (int i = 0; i < count; i++)
            if (Math.Abs(x - cars[i].X) < cars[i].HalfWidth + bodyHalfWidth) return true;
        return false;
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

    // Earliest car contact on the spot x during [from, to], or Never.
    public static float SpotHit(LaneCar[] cars, int count, BotBody body, float x, float from, float to,
        bool predictRespawn)
    {
        float first = Never;
        for (int i = 0; i < count; i++)
        {
            if (Math.Abs(x - cars[i].X) >= cars[i].HalfWidth + body.HalfWidth) continue;
            first = Math.Min(first, HitTime(cars[i], body, from, to, predictRespawn));
        }
        return first;
    }

    [ThreadStatic] private static bool[] safeBuffer;
    [ThreadStatic] private static sbyte[] reachBuffer;
    [ThreadStatic] private static float[] scoreBuffer;
    [ThreadStatic] private static int[] spotBuffer;

    // Frogger-style search over (spot, tick). Every stepTime the granny may step
    // forward, step back or stay; a spot is usable during a tick when no car
    // touches it then, give or take `margin` seconds. Spots between lanes don't
    // need to be clear forever, only while she stands there, so she can work
    // across lanes that sit closer together than a car is wide.
    //
    // open[back + o] says whether the spot o steps ahead is walkable at all
    // (o runs from -back to open.Length - back - 1).
    //
    // Returns the first move of the plan that gets furthest by `horizon` and is
    // still standing somewhere safe; if every plan gets hit, the one that stays
    // clear longest. progress is how many steps ahead that plan ends and
    // survived how long it stays clear. firstHop: how many spots the very next move covers.
    public static BotMove PlanAlong(LaneCar[] cars, int count, BotBody body, float x, int direction,
        float stepDistance, float stepTime, float margin, bool predictRespawn, bool[] open, int back,
        float horizon, out int progress, out float survived, int firstHop = 1)
    {
        int n = open.Length;
        int ticks = Math.Max(2, (int)Math.Ceiling(horizon / stepTime));
        if (safeBuffer == null || safeBuffer.Length < n * ticks)
        {
            safeBuffer = new bool[n * ticks * 2];
            reachBuffer = new sbyte[n * ticks * 2];
        }
        bool[] safe = safeBuffer;
        sbyte[] reach = reachBuffer;

        for (int t = 0; t < ticks; t++)
        {
            float from = Math.Max(0, t * stepTime - margin), to = (t + 1) * stepTime + margin;
            for (int i = 0; i < n; i++)
            {
                safe[t * n + i] = open[i] && SpotHit(cars, count, body,
                    x + direction * (i - back) * stepDistance, from, to, predictRespawn) == Never;
                reach[t * n + i] = 0;
            }
        }

        // reach is a bit set of the first moves (1 back, 2 wait, 4 forward) that
        // can lead to standing on a spot during a tick; 0 = unreachable.
        for (int a = -1; a <= 1; a++)
        {
            int i = back + a * firstHop;
            if (i >= 0 && i < n && safe[i]) reach[i] = (sbyte)(1 << (a + 1));
        }
        for (int t = 1; t < ticks; t++)
        {
            for (int i = 0; i < n; i++)
            {
                if (!safe[t * n + i]) continue;
                sbyte via = 0;
                for (int d = -1; d <= 1; d++)
                {
                    int j = i - d;
                    if (j >= 0 && j < n) via |= reach[(t - 1) * n + j];
                }
                reach[t * n + i] = via;
            }
        }

        // Score the end of the horizon: furthest, then somewhere that stays safe
        // a little longer.
        float end = ticks * stepTime;
        float[] best = scoreBuffer ?? (scoreBuffer = new float[3]);
        int[] bestAt = spotBuffer ?? (spotBuffer = new int[3]);
        for (int t = ticks - 1; t >= 0; t--)
        {
            best[0] = best[1] = best[2] = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                sbyte firsts = reach[t * n + i];
                if (firsts == 0) continue;
                float score = i;
                if (t == ticks - 1 && SpotHit(cars, count, body, x + direction * (i - back) * stepDistance,
                        end, end + 0.75f, predictRespawn) == Never) score += 0.5f;
                for (int a = 0; a < 3; a++)
                {
                    if ((firsts & (1 << a)) == 0 || score <= best[a]) continue;
                    best[a] = score;
                    bestAt[a] = i;
                }
            }
            float top = Math.Max(best[0], Math.Max(best[1], best[2]));
            if (float.IsNegativeInfinity(top)) continue;

            // Ties: forward first; then, inside a lane, back out rather than stand
            // in the road; on the grass, stand rather than back off.
            bool inLane = InLane(cars, count, x, body.HalfWidth);
            int choice = best[2] >= top - 0.001f ? 1
                : inLane ? (best[0] >= top - 0.001f ? -1 : 0)
                : (best[1] >= top - 0.001f ? 0 : -1);
            progress = bestAt[choice + 1] - back;
            survived = t == ticks - 1 ? Never : (t + 1) * stepTime;
            return (BotMove)choice;
        }

        // Already caught whatever we do: take the move whose spot is hit last.
        progress = 0;
        survived = 0;
        BotMove escape = BotMove.Wait;
        float latest = -1;
        for (int a = 1; a >= -1; a--)
        {
            int i = back + a * firstHop;
            if (i < 0 || i >= n || !open[i]) continue;
            float hit = SpotHit(cars, count, body, x + direction * a * firstHop * stepDistance, 0, stepTime * 3, predictRespawn);
            if (hit > latest)
            {
                latest = hit;
                escape = (BotMove)a;
            }
        }
        return escape;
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
