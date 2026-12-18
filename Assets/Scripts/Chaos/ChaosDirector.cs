using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Runs the Extended rules: while a round is on it drives the slow traffic build-up (invisible: no meter, labels or
    /// banners). The optional features - pickups/powers and the day/night theme - only run, and only create anything
    /// visible, when their toggle in ChaosSettings is on.
    /// GameController creates it when Extended is chosen and tells it about the round; in Classic there is none.
    /// It and GameController own everything Extended adds. Only loaded art and sounds are static, so leaving to the
    /// menu (which reloads the scene) or <see cref="Shutdown"/> leaves nothing behind for a Classic round.
    /// </summary>
    public partial class ChaosDirector : MonoBehaviour // the online part is in Assets/Online/ChaosSync.cs
    {
        private const float ExtraCarWrapStagger = 10f;

        // ---- runtime state -------------------------------------------------------------------------------
        private GameController game;
        private ChaosSettings s;
        private DayNightCycle dayNight;
        private JuiceLayer juice;
        private float baseFixedDelta;

        private bool inMatch;
        private bool released;
        private float clock;                 // seconds since the grannies were released (negative during countdown)
        private float level;                 // 0..1 traffic build-up
        private float pickupTimer;
        private float slowFactor = 1f;
        private int noiseSeed;

        private readonly List<Pickup> pickups = new List<Pickup>();

        // The grannies in play this frame: two, or up to eight in a team room. Side is 1 purple, 2 yellow.
        private readonly List<Grandmother> grannies = new List<Grandmother>(WorldSnapshot.MaxPlayers);
        private readonly int[] sides = new int[WorldSnapshot.MaxPlayers];
        private readonly float[] xs = new float[WorldSnapshot.MaxPlayers], ys = new float[WorldSnapshot.MaxPlayers];

        // Extra cars for the build-up: each joins when the ramp passes its own (randomised) threshold.
        private readonly List<Car> extras = new List<Car>();
        private readonly List<float> extraThresholds = new List<float>();
        private readonly List<int> laneOrder = new List<int>();

        public ChaosSettings Settings { get { return s; } }
        public bool InMatch { get { return inMatch; } }
        /// <summary>How fast the world runs: less than 1 during Slow-Mo. Leaves out the brief hit-stops.</summary>
        public float SlowFactor { get { return slowFactor; } }
        public List<Grandmother> Grannies { get { return grannies; } }
        /// <summary>Traffic build-up 0..1 (not shown anywhere; also scales pickup frequency when pickups are on).</summary>
        public float Level { get { return level; } }

        // ------------------------------------------------------------------------------------------------
        // Setup
        // ------------------------------------------------------------------------------------------------

        // replay: an online guest's, which only shows what the host sends.
        internal static ChaosDirector Create(GameController game, bool replay)
        {
            ChaosDirector director = new GameObject("ChaosDirector").AddComponent<ChaosDirector>();
            director.replaying = replay;
            director.Init(game);
            return director;
        }

        private void Init(GameController controller)
        {
            game = controller;
            s = ChaosSettings.LoadOrDefault();
            if (s.pickupsEnabled)
            {
                juice = gameObject.AddComponent<JuiceLayer>();
                juice.Configure(s.sfxVolume, s.screenShake);
            }
            gameObject.AddComponent<ChaosHud>().Init(game, this);
            if (s.dayNightEnabled)
            {
                dayNight = gameObject.AddComponent<DayNightCycle>();
                dayNight.Init(game, s);
            }
            FindGrannies();
        }

        private void Awake()
        {
            baseFixedDelta = Time.fixedDeltaTime;
        }

        // Also when the scene is reloaded in the middle of a round.
        private void OnDisable()
        {
            RestoreTime();
        }

        /// <summary>Back to Classic in the same scene: take away everything Extended added.</summary>
        internal void Shutdown()
        {
            inMatch = released = false;
            ClearPickups(false);
            foreach (Grandmother g in game.Everyone) g.DisablePowers();
            game.RemoveExtraTraffic();
            if (dayNight != null) dayNight.RestoreOrders();
            gameObject.SetActive(false); // stops it, its HUD and effects now; Destroy waits for the end of the frame
            Destroy(gameObject);
        }

        // Every granny in play has powers. Team players can join at any time.
        private void FindGrannies()
        {
            grannies.Clear();
            foreach (Grandmother g in game.Everyone)
            {
                if (!game.InPlay(g) || !g.Ready) continue;
                if (g.Powers == null) g.EnablePowers(this);
                grannies.Add(g);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Match lifecycle
        // ------------------------------------------------------------------------------------------------

        internal void OnRoundStarted()
        {
            inMatch = true;
            released = false;
            clock = -Grandmother.HeldSeconds; // the match clock starts when the grannies are released
            level = 0f;
            slowFactor = 1f;
            noiseSeed = Random.Range(1, 100000);
            FindGrannies();
            ResetWorld();
            RollExtraCarPlan();
            if (dayNight != null)
            {
                dayNight.ResetToDay();
                dayNight.OnMatchStart();
            }
            pickupTimer = s.firstPickupDelay;
        }

        internal void OnRoundWon()
        {
            EndRound();
            game.SetTrafficSpeed(1f); // win screen: traffic keeps driving at the original speed
        }

        // From the win screen, or with Escape in the middle of a round: day, original traffic.
        internal void OnBackToTitle()
        {
            EndRound();
            ResetWorld();
            if (dayNight != null) dayNight.ResetToDay();
        }

        private void EndRound()
        {
            if (!inMatch) return;
            inMatch = false;
            released = false;
            ClearPickups(true);
            ClearGrannyPowers();
            RestoreTime();
            slowFactor = 1f;
        }

        // Puts traffic and pickups back to the original game.
        private void ResetWorld()
        {
            ClearPickups(false);
            ClearGrannyPowers();
            game.SetTrafficSpeed(1f);
            foreach (Car car in game.Traffic) car.Restore();
            foreach (Car car in extras) car.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------------------------------------
        // Per-frame
        // ------------------------------------------------------------------------------------------------

        private void Update()
        {
            if (replaying) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            FindGrannies();

            bool playing = inMatch && game.Phase == MatchPhase.Play;
            if (playing)
            {
                clock += dt;
                if (!released && clock >= 0f) released = true;
                if (released)
                {
                    TickTraffic();
                    if (s.pickupsEnabled) TickPickups(dt);
                }
            }

            if (dayNight != null) dayNight.Tick(clock, inMatch, dt);
            if (s.pickupsEnabled) UpdateTimeScale(dt, playing); // slow-mo / hit-stop only exist with pickups
        }

        // ------------------------------------------------------------------------------------------------
        // Traffic build-up
        // ------------------------------------------------------------------------------------------------

        // Decide, once per match, when each extra car will join and in which lane. Lanes are dealt from a shuffled
        // deck so extras spread across the road before any lane gets a second one.
        private void RollExtraCarPlan()
        {
            extraThresholds.Clear();
            laneOrder.Clear();
            int peak = Mathf.Max(s.extraCarsStart, s.extraCarsPeak);
            for (int i = 0; i < peak; i++)
                extraThresholds.Add(ChaosMath.ExtraCarThreshold(i, s.extraCarsStart, peak, s.extraCarArrivalJitter, Random.value));
            extraThresholds.Sort();
        }

        private int NextLane()
        {
            if (laneOrder.Count == 0)
            {
                for (int l = 0; l < WorldSnapshot.Lanes; l++) laneOrder.Add(l);
                for (int l = laneOrder.Count - 1; l > 0; l--)
                {
                    int k = Random.Range(0, l + 1);
                    int tmp = laneOrder[l];
                    laneOrder[l] = laneOrder[k];
                    laneOrder[k] = tmp;
                }
            }
            int lane = laneOrder[laneOrder.Count - 1];
            laneOrder.RemoveAt(laneOrder.Count - 1);
            return lane;
        }

        private void TickTraffic()
        {
            if (!s.trafficRampEnabled)
            {
                level = 0f;
                game.SetTrafficSpeed(1f);
                return;
            }

            level = ChaosMath.TrafficWave(clock, s.trafficRampDelay, s.trafficRampSeconds, s.trafficPeakSeconds, s.trafficFallSeconds, s.trafficCalmSeconds);

            // Speed: smooth ramp plus a slow, small random drift (faded in over the first 30 s of play).
            float speed = Mathf.Lerp(s.speedMultiplierStart, s.speedMultiplierPeak, level);
            if (s.speedVariation > 0f)
            {
                float fadeIn = Mathf.Clamp01(clock / 30f);
                float wobble = ChaosMath.SmoothNoise(clock / Mathf.Max(1f, s.speedVariationPeriod), noiseSeed);
                speed *= 1f + s.speedVariation * fadeIn * wobble;
            }
            game.SetTrafficSpeed(Mathf.Max(0.1f, speed));

            // Density: an extra car joins when the level passes its threshold. It starts a random distance beyond
            // the field edge, so it simply drives into view - nothing pops in on screen. When the level falls
            // below it again, the car drives off the road and stays away until the next build-up.
            for (int i = 0; i < extraThresholds.Count; i++)
            {
                bool wanted = level >= extraThresholds[i];
                if (i < extras.Count) extras[i].Leaving = !wanted;
                if (!wanted) continue;
                if (i == extras.Count) extras.Add(game.SpawnExtraCar(NextLane(), ExtraCarWrapStagger));
                Car car = extras[i];
                if (car.gameObject.activeSelf) continue;
                car.PlaceBeyondEdge(4f + Random.value * 16f, game.GetFieldLimit());
                car.gameObject.SetActive(true);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Pickups
        // ------------------------------------------------------------------------------------------------

        private void TickPickups(float dt)
        {
            pickupTimer -= dt;
            if (pickupTimer <= 0f)
            {
                if (TrySpawnPickup()) pickupTimer = ChaosMath.NextInterval(s.pickupIntervalStart, s.pickupIntervalAtMax, level, s.pickupIntervalJitter, Random.value);
                else pickupTimer = 0.75f; // field is full: look again soon
            }
            UpdatePickups(dt);
        }

        private bool TrySpawnPickup()
        {
            int max = Mathf.RoundToInt(ChaosMath.Lerp(s.maxPickupsStart, s.maxPickupsAtMax, level));
            if (pickups.Count >= max) return false;
            return SpawnPickupNow();
        }

        private bool SpawnPickupNow()
        {
            PowerKind kind;
            if (!PickKind(out kind)) return false;
            Vector3 pos;
            if (!FindSpawnPoint(out pos)) return false;
            pickups.Add(Pickup.Spawn(kind, pos, s.pickupLifetime, nextPickupId++));
            Raise(RoundEventKind.PickupAppeared, kind, 0, pos);
            return true;
        }

        private bool PickKind(out PowerKind kind)
        {
            PowerKind[] all = (PowerKind[])System.Enum.GetValues(typeof(PowerKind));
            float[] weights = new float[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                PickupConfig cfg = s.PickupFor(all[i]);
                float w = (cfg.enabled && level >= cfg.minChaos) ? cfg.weight : 0f;
                // make the field varied: a kind that is already lying around is less likely
                for (int p = 0; p < pickups.Count; p++)
                    if (pickups[p].Kind == all[i]) w *= 0.3f;
                weights[i] = w;
            }
            int idx = ChaosMath.PickWeighted(weights, Random.value);
            kind = idx >= 0 ? all[idx] : PowerKind.CarBuster;
            return idx >= 0;
        }

        // Safe strips (x) where grannies can stand between road sections; the middle one is the bridge so it is skipped.
        private static readonly float[] IslandX = { -29.9f, 29.8f };

        private bool FindSpawnPoint(out Vector3 pos)
        {
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float x;
                if (Random.value < s.islandSpawnChance) x = IslandX[Random.Range(0, IslandX.Length)] + Random.Range(-1.5f, 1.5f);
                else x = game.LaneX(Random.Range(0, WorldSnapshot.Lanes)) + Random.Range(-1.2f, 1.2f);
                float y = Random.Range(-22f, 22f);
                Vector3 p = new Vector3(x, y, 0f);

                bool ok = true;
                for (int i = 0; i < grannies.Count && ok; i++)
                    if (Vector2.Distance(grannies[i].transform.position, p) < 7f) ok = false;
                for (int i = 0; i < pickups.Count && ok; i++)
                    if (Vector2.Distance(pickups[i].transform.position, p) < 6f) ok = false;
                if (!ok) continue;
                pos = p;
                return true;
            }
            pos = Vector3.zero;
            return false;
        }

        private void UpdatePickups(float dt)
        {
            // magnet pull
            foreach (Grandmother g in grannies)
            {
                if (!g.Powers.MagnetActive || g.IsRecovering) continue;
                Vector3 gp = g.transform.position;
                for (int i = 0; i < pickups.Count; i++)
                {
                    Pickup p = pickups[i];
                    Vector3 pp = p.transform.position;
                    if (Vector2.Distance(gp, pp) <= s.magnetRadius)
                        p.transform.position = Vector3.MoveTowards(pp, new Vector3(gp.x, gp.y, pp.z), s.magnetPullSpeed * dt);
                }
            }

            // expiry + grabbing
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                Pickup p = pickups[i];
                if (p.TimeLeft <= 0f)
                {
                    Raise(RoundEventKind.PickupFaded, p.Kind, 0, p.transform.position);
                    pickups.RemoveAt(i);
                    Destroy(p.gameObject);
                    continue;
                }
                for (int g = 0; g < grannies.Count; g++)
                {
                    Grandmother gr = grannies[g];
                    if (gr.IsRecovering) continue;
                    float radius = s.pickupGrabRadius * (gr.Powers.MagnetActive ? 1.4f : 1f);
                    if (Vector2.Distance(gr.transform.position, p.transform.position) <= radius)
                    {
                        pickups.RemoveAt(i);
                        Collect(p, g);
                        break;
                    }
                }
            }
        }

        private void Collect(Pickup p, int collector)
        {
            PowerKind kind = p.Kind;

            Destroy(p.gameObject);

            // A curse hits the nearest granny of another side. With none in play it fizzles out.
            bool curse = PowerInfo.IsCurse(kind);
            Grandmother target = curse ? NearestOpponent(collector) : grannies[collector];
            game.RecordPickup(grannies[collector]);
            // One byte already reserved for collection feedback. Zero means no recipient.
            int recipient = target == null ? 0 : 1 + System.Array.IndexOf(game.Everyone, target);
            if (target != null && target.Powers.Has(kind)) recipient |= 16;
            Raise(RoundEventKind.PickupCollected, kind, recipient, p.transform.position);
            if (target == null) return;
            target.Powers.Grant(kind, target.Powers.DurationOf(kind));
            if (curse)
            {
                game.RecordCurseCast(grannies[collector]);
                Raise(RoundEventKind.CurseLanded, kind, System.Array.IndexOf(game.Everyone, target), target.transform.position);
            }
        }

        private Grandmother NearestOpponent(int collector)
        {
            for (int i = 0; i < grannies.Count; i++)
            {
                Vector3 at = grannies[i].transform.position;
                sides[i] = grannies[i].Id; // teammates share their original's id
                xs[i] = at.x;
                ys[i] = at.y;
            }
            int target = CurseTarget.NearestOpponent(collector, grannies.Count, sides, xs, ys);
            return target < 0 ? null : grannies[target];
        }

        private void ClearPickups(bool withPoof)
        {
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                if (withPoof) Raise(RoundEventKind.PickupFaded, pickups[i].Kind, 0, pickups[i].transform.position);
                Destroy(pickups[i].gameObject);
            }
            pickups.Clear();
        }

        private void ClearGrannyPowers()
        {
            foreach (Grandmother g in grannies) g.Powers.ClearAll();
        }

        // ------------------------------------------------------------------------------------------------
        // Explosions, time scale
        // ------------------------------------------------------------------------------------------------

        /// <summary>A Car Buster throw touched this car.</summary>
        internal void BlowUp(Car car)
        {
            Vector3 pos = car.transform.position;
            int sprite = car.Capture().sprite;
            if (!car.Explode(s.carRespawnDelay)) return;
            Raise(RoundEventKind.CarExploded, PowerKind.CarBuster, sprite, pos);
            Juice.HitStop(s.hitStopSeconds);
        }

        private static Color CarColor(Sprite car)
        {
            string n = car.name.ToLowerInvariant();
            if (n.Contains("blue")) return new Color(0.25f, 0.5f, 1f);
            if (n.Contains("green")) return new Color(0.25f, 0.8f, 0.3f);
            if (n.Contains("pink")) return new Color(1f, 0.45f, 0.75f);
            if (n.Contains("yellow")) return new Color(1f, 0.85f, 0.2f);
            return new Color(0.8f, 0.3f, 0.2f);
        }

        private void UpdateTimeScale(float dt, bool playing)
        {
            bool slow = false;
            if (playing && released)
                foreach (Grandmother g in grannies)
                    if (g.Powers.Has(PowerKind.SlowMo)) slow = true;
            float target = slow ? s.slowMoScale : 1f;
            slowFactor = Mathf.MoveTowards(slowFactor, target, dt * 4f);
            float ts = slowFactor * (Juice.HitStopActive ? 0.08f : 1f);
            if (!Mathf.Approximately(Time.timeScale, ts))
            {
                Time.timeScale = ts;
                Time.fixedDeltaTime = baseFixedDelta * ts;
            }
        }

        private void RestoreTime()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = baseFixedDelta;
        }
    }
}
