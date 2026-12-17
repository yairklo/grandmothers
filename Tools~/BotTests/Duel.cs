using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GrannyChaos;

// Two bots race each other by the Extended rules, each as one of the six characters: traffic that builds
// up, throws, pickups, powers and curses, with the numbers of ChaosSettings.asset. The two fields share a
// seed, so both see the same cars. It answers one question: does a character win more often than another?
//   dotnet run -c Release --project Tools~/BotTests -- balance [level] [rounds per side]
internal sealed class Duel
{
    private const float Dt = 1 / 60f, ThrowSpeed = 20, ThrowRadius = 1.6f, BustRadius = 1.3f, ArrowDistance = 3.3f, Limit = 600;
    private const int Pool = 15, Kinds = 9;
    // In the order of PowerKind.
    private static readonly float[] Weight = { 1.2f, 1.2f, 1.2f, 1, .8f, .7f, .8f, .8f, .8f };
    private static readonly float[] Seconds = { 9, 12, 10, 8, 9, 5, 3, 6, 6 };
    private static readonly float[] MinLevel = { 0, 0, 0, 0, .1f, .15f, .25f, .2f, .3f };

    // Bots hardly dodge, so with every good throw a hit they send each other back for ever. A person sees most
    // of them coming: this share of the throws that would hit does.
    public static float HitShare = 0.3f;

    private struct Shot { public float x, y, vx, vy; public bool busts, seenComing; }
    private struct Item { public int kind; public float x, y, left; }

    private sealed class Side
    {
        public FieldSim field;
        public BotBrain brain;
        public readonly BotView view = new BotView();
        public CharacterPower power;
        public readonly float[] left = new float[Kinds];
        public readonly Shot?[] shots = new Shot?[Pool];
        public float aim, cooldown, wildFlip;
        public int wild = 1, shield;
        public bool Has(PowerKind kind) => left[(int)kind] > 0;
    }

    private readonly Random random;
    private readonly Side[] sides; // even ones purple, odd ones yellow, as in TeamRoster
    private IEnumerable<Side> Rivals(Side s) => sides.Where((_, i) => i % 2 != Array.IndexOf(sides, s) % 2);
    private readonly BotView seen = new BotView(); // where the opponent is
    private readonly List<Item> items = new List<Item>();
    private float nextItem = 4;
    public float Time { get; private set; }
    public int Pickups { get; private set; }
    public int HelmetBlocks => sides.Sum(s => s.field.HelmetBlocks);
    public readonly int[] Thrown = new int[2], RunOver = new int[2]; // how often each side was knocked back, and by what

    public Duel(GrannyCharacter purple, GrannyCharacter yellow, BotLevel level, int seed, Func<int, BotNavField> map)
        : this(new[] { purple, yellow }, () => BotSettings.For(level), seed, map) { }

    public Duel(GrannyCharacter[] cast, Func<BotSettings> settings, int seed, Func<int, BotNavField> map)
    {
        random = new Random(seed * 31 + 7);
        sides = new Side[cast.Length];
        for (int i = 0; i < sides.Length; i++)
        {
            Side s = sides[i] = new Side { power = new CharacterPower(cast[i]), aim = Roll() * 360 };
            s.field = new FieldSim(i % 2 + 1, seed, 6) { Power = s.power, Shield = () => Absorb(s) };
            s.field.StartRow(new[] { 0, 6, -6, 12 }[i / 2]); // GameController.TeamOffsets
            s.brain = new BotBrain(settings(), map(i % 2 + 1), seed * 13 + i);
        }
    }

    private float Roll() => (float)random.NextDouble();

    private static bool Absorb(Side s)
    {
        if (!s.Has(PowerKind.Shield)) return false;
        if (--s.shield <= 0) s.left[(int)PowerKind.Shield] = 0;
        return true;
    }

    // 1 or 2 for the winner, 0 for nobody in time.
    public int Play()
    {
        while (Time < Limit)
        {
            Time += Dt;
            float world = sides.Any(s => s.Has(PowerKind.SlowMo)) ? 0.5f : 1;
            float clock = Time - 3.75f, level = FieldSim.Level(Time);
            foreach (Side s in sides) Prepare(s, world);
            foreach (Side s in sides) Act(s, world);
            foreach (Side s in sides) Fly(s, world);
            if (clock > 0) TickItems(level);
            bool first = sides.Where((_, i) => i % 2 == 0).Any(s => s.field.Won), second = sides.Where((_, i) => i % 2 == 1).Any(s => s.field.Won);
            if (first || second) return first && second ? 1 + random.Next(2) : first ? 1 : 2;
        }
        return 0;
    }

    private void Prepare(Side s, float world)
    {
        for (int k = 0; k < Kinds; k++) if (s.left[k] > 0) s.left[k] -= Dt;
        if (!s.field.Held) s.power.Tick(Dt);
        s.field.BuildUp();
        s.field.WorldSpeed = world;
        s.field.Hop = s.Has(PowerKind.SpeedBoost) ? 1.7f : 1;
        s.field.Frozen = s.Has(PowerKind.FreezeCurse);
        s.field.Reversed = s.Has(PowerKind.ReverseCurse);
        bool ready = !s.field.Held && !s.field.Down;
        if (ready)
        {
            float off = 180;
            foreach (Side other in Rivals(s))
            {
                if (other.field.Down) continue;
                double rival = Math.Atan2(other.field.Y - s.field.Y, other.field.X - s.field.X) * 180 / Math.PI;
                off = Math.Min(off, (float)Math.Abs(((s.aim - rival) % 360 + 540) % 360 - 180));
            }
            float turn = 150 * s.power.ArrowFactor(off);
            if (s.Has(PowerKind.WildArrowCurse))
            {
                if ((s.wildFlip -= Dt) <= 0) { s.wild = -s.wild; s.wildFlip = .35f + Roll() * .7f; }
                turn = 150 * 3.3f * s.wild;
            }
            s.aim = (s.aim + turn * world * Dt + 360) % 360;
        }
        if (s.cooldown > 0) s.cooldown -= Dt * world;

        BotView v = s.view;
        s.field.Fill(v);
        v.AimDegrees = s.aim > 180 ? s.aim - 360 : s.aim;
        v.CanFire = ready && s.cooldown <= 0 && s.shots.Any(shot => shot == null);
        v.TargetCount = v.ShotCount = 0;
        foreach (Side other in Rivals(s))
        {
            other.field.Fill(seen);
            v.Targets[v.TargetCount++] = new BotTarget { X = seen.X, Y = seen.Y, Recovering = other.field.Down };
            for (int i = 0; i < Pool && v.ShotCount < v.Shots.Length; i++)
                if (other.shots[i] is Shot shot)
                    v.Shots[v.ShotCount++] = new BotShot { Key = 1000 * v.TargetCount + i, X = shot.x, Y = shot.y, VX = shot.vx * world, VY = shot.vy * world };
        }
    }

    private void Act(Side s, float world)
    {
        bool ready = s.view.CanFire;
        GrannyButtons keys = s.brain.Think(s.view, Time, Dt);
        if ((keys & GrannyButtons.Fire) != 0 && ready && !s.field.Frozen)
        {
            int pickup = s.Has(PowerKind.SpreadShot) ? 5 : 1, count = s.power.Throws(pickup), out_ = 0;
            float spread = pickup > 1 ? 13 : CharacterPower.PninaSpread;
            for (int i = 0; i < Pool && out_ < count; i++)
            {
                if (s.shots[i] != null) continue;
                double start = s.aim * Math.PI / 180, angle = (s.aim + (out_ - (count - 1) * .5f) * spread) * Math.PI / 180;
                s.shots[i] = new Shot {
                    x = s.field.X + ArrowDistance * (float)Math.Cos(start), y = s.field.Y + ArrowDistance * (float)Math.Sin(start),
                    vx = ThrowSpeed * (float)Math.Cos(angle), vy = ThrowSpeed * (float)Math.Sin(angle), busts = s.Has(PowerKind.CarBuster), seenComing = Roll() >= HitShare
                };
                out_++;
            }
            s.power.Threw(pickup);
            s.cooldown = s.power.CooldownFactor;
        }
        int hits = s.field.Hits;
        s.field.Step(keys, Dt);
        if (s.field.Hits == hits) return;
        RunOver[Array.IndexOf(sides, s) % 2]++;
        s.aim = Roll() * 360;
    }

    private void Fly(Side s, float world)
    {
        for (int i = 0; i < Pool; i++)
        {
            if (!(s.shots[i] is Shot shot)) continue;
            shot.x += shot.vx * world * Dt;
            shot.y += shot.vy * world * Dt;
            s.shots[i] = Math.Abs(shot.x) > 58 || Math.Abs(shot.y) > 35 ? (Shot?)null : shot;
            if (shot.busts)
                for (int car = 0; car < s.field.CarsNow; car++)
                    if (s.field.CarTouches(car, shot.x, shot.y, BustRadius))
                    {
                        foreach (Side any in sides) any.field.Explode(car);
                    }
            if (shot.seenComing) continue;
            foreach (Side other in Rivals(s))
            {
                if (other.field.Held || !other.field.Touches(shot.x, shot.y, ThrowRadius)) continue;
                s.shots[i] = null;
                if (other.field.Down || Absorb(other)) break;
                other.field.Struck();
                other.aim = Roll() * 360;
                Thrown[Array.IndexOf(sides, other) % 2]++;
                break;
            }
        }
    }

    private void TickItems(float level)
    {
        if ((nextItem -= Dt) <= 0)
            nextItem = items.Count < (int)Math.Round(2 + 4 * level) && Spawn(level) ? (8 - 5.5f * level) * (1 + .3f * (Roll() * 2 - 1)) : .75f;
        for (int n = items.Count - 1; n >= 0; n--)
        {
            Item item = items[n];
            item.left -= Dt;
            bool gone = item.left <= 0;
            for (int i = 0; i < sides.Length && !gone; i++)
            {
                Side s = sides[i];
                if (s.field.Down) continue;
                bool magnet = s.Has(PowerKind.Magnet);
                float dx = s.field.X - item.x, dy = s.field.Y - item.y, far = (float)Math.Sqrt(dx * dx + dy * dy);
                if (magnet && far <= 18 && far > 0)
                {
                    float pull = Math.Min(1, 16 * Dt / far);
                    item.x += dx * pull;
                    item.y += dy * pull;
                    far *= 1 - pull;
                }
                if (far > 2.7f * (magnet ? 1.4f : 1)) continue;
                gone = true;
                Pickups++;
                var kind = (PowerKind)item.kind;
                bool curse = PowerInfo.IsCurse(kind);
                Side target = curse ? Rivals(s).OrderBy(o => Far(o.field.X, o.field.Y, s.field.X, s.field.Y)).First() : s;
                target.left[item.kind] = Seconds[item.kind] * (curse ? 1 : target.power.PickupFactor);
                if (kind == PowerKind.Shield) target.shield = 2;
            }
            if (gone) items.RemoveAt(n);
            else items[n] = item;
        }
    }

    private bool Spawn(float level)
    {
        float sum = 0;
        for (int k = 0; k < Kinds; k++) sum += Chance(k, level);
        float roll = Roll() * sum;
        int kind = 0;
        for (; kind < Kinds - 1 && (roll -= Chance(kind, level)) > 0; kind++) { }
        for (int attempt = 0; attempt < 16; attempt++)
        {
            float x = Roll() < .25f ? (Roll() < .5f ? -29.9f : 29.8f) + (Roll() * 3 - 1.5f)
                : FieldSim.LaneX[random.Next(10)] + (Roll() * 2.4f - 1.2f);
            float y = Roll() * 44 - 22;
            if (sides.Any(s => Far(s.field.X, s.field.Y, x, y) < 7) || items.Any(item => Far(item.x, item.y, x, y) < 6)) continue;
            items.Add(new Item { kind = kind, x = x, y = y, left = 14 });
            return true;
        }
        return false;
    }

    private float Chance(int kind, float level) => level < MinLevel[kind] ? 0 : Weight[kind] * (float)Math.Pow(.3, items.Count(i => i.kind == kind));
    private static float Far(float ax, float ay, float bx, float by) => (float)Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    // Teams of bots only, where a hit is a hit. How long do rounds last with these numbers (BotSettings.InTeam)?
    public static void Brawl(BotLevel level, int purple, int yellow, int rounds, float gap, float error, float dodge, Func<int, BotNavField> map)
    {
        float share = HitShare;
        HitShare = 1;
        var times = new List<float>();
        int draws = 0, won1 = 0;
        double thrown = 0, run = 0;
        Parallel.For(0, rounds, round =>
        {
            var dice = new Random(round);
            // Uneven teams are the smaller one in front of as many as the bigger one has.
            int each = Math.Max(purple, yellow);
            var cast = Enumerable.Range(0, each * 2).Select(_ => (GrannyCharacter)dice.Next(CharacterPower.Count)).ToArray();
            var duel = new Duel(cast, () => BotSettings.For(level).InTeam(each, each, gap, error, dodge), 5000 + round, map);
            int won = duel.Play();
            lock (times)
            {
                times.Add(duel.Time);
                if (won == 0) draws++;
                if (won == 1) won1++;
                thrown += duel.Thrown.Sum();
                run += duel.RunOver.Sum();
            }
        });
        HitShare = share;
        times.Sort();
        float seconds = times.Sum();
        Console.WriteLine($"BRAWL {level} {purple}v{yellow} gap {gap:0.0} error {error:0.000} dodge {dodge:0.0}: median {times[rounds / 2]:0}s, p90 {times[rounds * 9 / 10]:0}s, " +
                          $"{draws} of {rounds} without a winner, purple {won1}, a throw hits every {seconds / Math.Max(1, thrown):0.0}s, a car every {seconds / Math.Max(1, run):0.0}s");
    }

    // Every pair, each as purple and as yellow on the same seeds, so a side's advantage cancels out.
    public static void Balance(BotLevel level, int rounds, Func<int, BotNavField> map)
    {
        const int n = CharacterPower.Count;
        var games = new List<(int a, int b, bool swap, int seed)>();
        for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
                for (int i = 0; i < rounds * 2; i++) games.Add((a, b, i % 2 == 1, 100000 * a + 10000 * b + i / 2));
        var points = new double[n, n];
        var times = new List<float>();
        double pickups = 0, purple = 0, blocks = 0;
        var knocks = new double[4];
        int draws = 0;
        Parallel.ForEach(games, g =>
        {
            var duel = new Duel((GrannyCharacter)(g.swap ? g.b : g.a), (GrannyCharacter)(g.swap ? g.a : g.b), level, g.seed, map);
            int won = duel.Play();
            double first = won == 0 ? .5 : (won == 1) != g.swap ? 1 : 0;
            lock (times)
            {
                points[g.a, g.b] += first;
                points[g.b, g.a] += 1 - first;
                times.Add(duel.Time);
                pickups += duel.Pickups;
                blocks += duel.HelmetBlocks;
                for (int i = 0; i < 4; i++) knocks[i] += (i < 2 ? duel.Thrown : duel.RunOver)[i % 2];
                if (won == 0) draws++;
                else if (won == 1) purple++;
            }
        });
        times.Sort();
        double played = rounds * 2, error = 100 * Math.Sqrt(.25 / played);
        Console.WriteLine($"BALANCE {level}: {games.Count} duels, {played} per pair (one standard error {error:0.0} points), median {times[times.Count / 2]:0}s, " +
                          $"p90 {times[times.Count * 9 / 10]:0}s, {draws} draws, {pickups / games.Count:0.0} pickups a duel, knocked back by throws {knocks[0] / games.Count:0.0}/{knocks[1] / games.Count:0.0} and cars {knocks[2] / games.Count:0.0}/{knocks[3] / games.Count:0.0} (purple/yellow), purple wins {100 * purple / games.Count:0}%, {blocks / (games.Count * 2.0 / n):0.00} cars blocked by the helmet per duel of hers");
        Console.WriteLine("          " + string.Join("", Enumerable.Range(0, n).Select(b => $"{(GrannyCharacter)b,9}")) + "      all");
        for (int a = 0; a < n; a++)
        {
            double all = 0;
            string row = $"{(GrannyCharacter)a,-10}";
            for (int b = 0; b < n; b++)
            {
                all += points[a, b];
                row += a == b ? "        -" : $"{100 * points[a, b] / played,9:0.0}";
            }
            Console.WriteLine(row + $"{100 * all / played / (n - 1),9:0.0}");
        }
    }
}
