using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Watches the match state exposed by GameController and, while a match is running, drives the slow traffic
    /// build-up (always on, invisible: no meter, labels or banners). The optional features - pickups/powers and the
    /// day/night theme - only run, and only create anything visible, when their toggle in ChaosSettings is on.
    /// Created automatically at scene load by <see cref="ChaosBootstrap"/>; you can also drop it in the scene and
    /// assign a different ChaosSettings asset in the Inspector.
    /// </summary>
    public class ChaosDirector : MonoBehaviour
    {
        public static ChaosDirector Instance { get; private set; }

        private static ChaosSettings current;

        /// <summary>The settings in effect (never null).</summary>
        public static ChaosSettings CurrentSettings
        {
            get
            {
                if (current == null) current = ChaosSettings.LoadOrDefault();
                return current;
            }
        }

        [Tooltip("Leave empty to load Resources/Chaos/ChaosSettings.asset.")]
        [SerializeField] private ChaosSettings settings;

        // ---- runtime state -------------------------------------------------------------------------------
        private ChaosSettings s;
        private DayNightCycle dayNight;
        private JuiceLayer juice;
        private float baseFixedDelta = 0.02f;

        private bool inMatch;
        private bool released;
        private float clock;                 // seconds since the grannies were released (negative during countdown)
        private float level;                 // 0..1 traffic build-up
        private float pickupTimer;
        private float slowFactor = 1f;
        private int noiseSeed;

        // Extra cars for the build-up: each joins when the ramp passes its own (randomised) threshold.
        private readonly List<Car> extras = new List<Car>();
        private readonly List<float> extraThresholds = new List<float>();
        private readonly List<int> laneOrder = new List<int>();

        public ChaosSettings Settings { get { return s; } }
        public DayNightCycle DayNight { get { return dayNight; } }
        public bool InMatch { get { return inMatch; } }
        public bool Released { get { return released; } }
        public float Clock { get { return clock; } }
        /// <summary>Traffic build-up 0..1 (not shown anywhere; also scales pickup frequency when pickups are on).</summary>
        public float Level { get { return level; } }

        // ------------------------------------------------------------------------------------------------
        // Setup
        // ------------------------------------------------------------------------------------------------

        private void Awake()
        {
            Instance = this;
            s = settings != null ? settings : ChaosSettings.LoadOrDefault();
            current = s;
            baseFixedDelta = Time.fixedDeltaTime;

            Car.RespawnDelay = s.carRespawnDelay;
            // On-screen controls for two players on one phone (they only appear on touch devices).
            if (GetComponent<TouchControls>() == null) gameObject.AddComponent<TouchControls>();
            if (s.pickupsEnabled)
            {
                juice = gameObject.AddComponent<JuiceLayer>();
                juice.Configure(s.sfxVolume, s.screenShake);
                gameObject.AddComponent<ChaosHud>(); // power panels only
            }
            if (s.dayNightEnabled)
            {
                dayNight = gameObject.AddComponent<DayNightCycle>();
                dayNight.Configure(s);
            }
        }

        private void OnEnable()
        {
            GameController.MatchStarted += OnMatchStarted;
            GameController.MatchEnded += OnMatchEnded;
            Car.Exploded += OnCarExploded;
        }

        private void OnDisable()
        {
            GameController.MatchStarted -= OnMatchStarted;
            GameController.MatchEnded -= OnMatchEnded;
            Car.Exploded -= OnCarExploded;
            RestoreTime();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreTime();
        }

        // ------------------------------------------------------------------------------------------------
        // Match lifecycle
        // ------------------------------------------------------------------------------------------------

        private void OnMatchStarted()
        {
            inMatch = true;
            released = false;
            clock = -Grandmother.StartLockSeconds; // the match clock starts when the grannies are released
            level = 0f;
            slowFactor = 1f;
            noiseSeed = Random.Range(1, 100000);
            ResetWorld(true);
            RollExtraCarPlan();
            if (dayNight != null)
            {
                dayNight.ResetToDay();
                dayNight.OnMatchStart();
            }
            pickupTimer = s.firstPickupDelay;
        }

        private void OnMatchEnded(int winner)
        {
            if (inMatch)
            {
                inMatch = false;
                released = false;
                ClearPickups(true);
                ClearGrannyPowers();
                RestoreTime();
                slowFactor = 1f;
            }

            if (winner == 0)
            {
                // Back on the title screen (also reached from the win screen): day, original traffic.
                ResetWorld(true);
                if (dayNight != null) dayNight.ResetToDay();
            }
            else
            {
                Car.GlobalSpeedMultiplier = 1f; // win screen: traffic keeps driving at the original speed
            }
        }

        // Puts traffic and pickups back to the original game.
        private void ResetWorld(bool deactivateExtras)
        {
            ClearPickups(false);
            ClearGrannyPowers();
            Car.GlobalSpeedMultiplier = 1f;
            for (int i = 0; i < Car.All.Count; i++) Car.All[i].ChaosReset();
            if (deactivateExtras)
                for (int i = 0; i < extras.Count; i++)
                    if (extras[i] != null && extras[i].gameObject.activeSelf) extras[i].gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------------------------------------
        // Per-frame
        // ------------------------------------------------------------------------------------------------

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            GameController gc = GameController.Instance;
            if (gc == null || !gc.IsReady) return;

            bool playing = inMatch && gc.IsGameRunning && !gc.IsGameOver;
            if (playing)
            {
                clock += dt;
                if (!released && clock >= 0f) released = true;
                if (released)
                {
                    TickTraffic(gc);
                    if (s.pickupsEnabled) TickPickups(dt, gc);
                }
            }

            if (dayNight != null) dayNight.Tick(clock, inMatch && gc.IsGameRunning, dt);
            if (s.pickupsEnabled) UpdateTimeScale(dt, playing, gc); // slow-mo / hit-stop only exist with pickups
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

        private int NextLane(GameController gc)
        {
            if (laneOrder.Count == 0)
            {
                for (int l = 0; l < gc.LaneCount; l++) laneOrder.Add(l);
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

        private void TickTraffic(GameController gc)
        {
            if (!s.trafficRampEnabled)
            {
                level = 0f;
                Car.GlobalSpeedMultiplier = 1f;
                return;
            }

            level = ChaosMath.TrafficRamp(clock, s.trafficRampDelay, s.trafficRampSeconds);

            // Speed: smooth ramp plus a slow, small random drift (faded in over the first 30 s of play).
            float speed = Mathf.Lerp(s.speedMultiplierStart, s.speedMultiplierPeak, level);
            if (s.speedVariation > 0f)
            {
                float fadeIn = Mathf.Clamp01(clock / 30f);
                float wobble = ChaosMath.SmoothNoise(clock / Mathf.Max(1f, s.speedVariationPeriod), noiseSeed);
                speed *= 1f + s.speedVariation * fadeIn * wobble;
            }
            Car.GlobalSpeedMultiplier = Mathf.Max(0.1f, speed);

            // Density: an extra car joins when the ramp passes its threshold. It starts a random distance beyond
            // the field edge, so it simply drives into view - nothing pops in on screen.
            for (int i = 0; i < extraThresholds.Count; i++)
            {
                if (level < extraThresholds[i]) break;
                if (i < extras.Count && extras[i] != null && extras[i].gameObject.activeSelf) continue;

                Car c;
                if (i < extras.Count && extras[i] != null)
                {
                    c = extras[i];
                }
                else
                {
                    c = gc.SpawnExtraCar(NextLane(gc));
                    c.gameObject.SetActive(false);
                    if (i < extras.Count) extras[i] = c;
                    else extras.Add(c);
                }
                c.ResetToEntry(4f + Random.value * 16f);
                c.gameObject.SetActive(true);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Pickups
        // ------------------------------------------------------------------------------------------------

        private void TickPickups(float dt, GameController gc)
        {
            pickupTimer -= dt;
            if (pickupTimer <= 0f)
            {
                if (TrySpawnPickup(gc)) pickupTimer = ChaosMath.NextInterval(s.pickupIntervalStart, s.pickupIntervalAtMax, level, s.pickupIntervalJitter, Random.value);
                else pickupTimer = 0.75f; // field is full: look again soon
            }
            UpdatePickups(dt, gc);
        }

        private bool TrySpawnPickup(GameController gc)
        {
            int max = Mathf.RoundToInt(ChaosMath.Lerp(s.maxPickupsStart, s.maxPickupsAtMax, level));
            if (Pickup.All.Count >= max) return false;
            return SpawnPickupNow(gc);
        }

        private bool SpawnPickupNow(GameController gc)
        {
            PowerKind kind;
            if (!PickKind(out kind)) return false;
            Vector3 pos;
            if (!FindSpawnPoint(gc, out pos)) return false;
            Pickup.Spawn(kind, pos, s.pickupLifetime);
            Color col = ProcArt.PowerColor(kind);
            Juice.Ring(pos, new Color(col.r, col.g, col.b, 0.8f), 1f, 6f, 0.4f);
            Juice.Sparkles(pos, col, 8, 10f);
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
                for (int p = 0; p < Pickup.All.Count; p++)
                    if (Pickup.All[p].Kind == all[i]) w *= 0.3f;
                weights[i] = w;
            }
            int idx = ChaosMath.PickWeighted(weights, Random.value);
            kind = idx >= 0 ? all[idx] : PowerKind.CarBuster;
            return idx >= 0;
        }

        // Safe strips (x) where grannies can stand between road sections; the middle one is the bridge so it is skipped.
        private static readonly float[] IslandX = { -29.9f, 29.8f };

        private bool FindSpawnPoint(GameController gc, out Vector3 pos)
        {
            Grandmother[] gs = gc.Grandmothers;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float x;
                if (Random.value < s.islandSpawnChance) x = IslandX[Random.Range(0, IslandX.Length)] + Random.Range(-1.5f, 1.5f);
                else x = gc.LaneX(Random.Range(0, gc.LaneCount)) + Random.Range(-1.2f, 1.2f);
                float y = Random.Range(-22f, 22f);
                Vector3 p = new Vector3(x, y, 0f);

                bool ok = true;
                for (int i = 0; i < gs.Length && ok; i++)
                    if (gs[i] != null && Vector2.Distance(gs[i].transform.position, p) < 7f) ok = false;
                for (int i = 0; i < Pickup.All.Count && ok; i++)
                    if (Vector2.Distance(Pickup.All[i].transform.position, p) < 6f) ok = false;
                if (!ok) continue;
                pos = p;
                return true;
            }
            pos = Vector3.zero;
            return false;
        }

        private void UpdatePickups(float dt, GameController gc)
        {
            Grandmother[] gs = gc.Grandmothers;

            // magnet pull
            for (int g = 0; g < gs.Length; g++)
            {
                if (gs[g] == null || gs[g].Powers == null || !gs[g].Powers.MagnetActive || gs[g].IsBeaten) continue;
                Vector3 gp = gs[g].transform.position;
                for (int i = 0; i < Pickup.All.Count; i++)
                {
                    Pickup p = Pickup.All[i];
                    Vector3 pp = p.transform.position;
                    if (Vector2.Distance(gp, pp) <= s.magnetRadius)
                        p.transform.position = Vector3.MoveTowards(pp, new Vector3(gp.x, gp.y, pp.z), s.magnetPullSpeed * dt);
                }
            }

            // expiry + grabbing
            for (int i = Pickup.All.Count - 1; i >= 0; i--)
            {
                Pickup p = Pickup.All[i];
                if (p.TimeLeft <= 0f)
                {
                    Juice.Sparkles(p.transform.position, new Color(0.7f, 0.7f, 0.75f), 6, 6f);
                    Destroy(p.gameObject);
                    continue;
                }
                for (int g = 0; g < gs.Length; g++)
                {
                    Grandmother gr = gs[g];
                    if (gr == null || gr.IsBeaten) continue;
                    float radius = s.pickupGrabRadius * (gr.Powers.MagnetActive ? 1.4f : 1f);
                    if (Vector2.Distance(gr.transform.position, p.transform.position) <= radius)
                    {
                        Collect(p, gr, gs);
                        break;
                    }
                }
            }
        }

        private void Collect(Pickup p, Grandmother collector, Grandmother[] all)
        {
            PowerKind kind = p.Kind;
            Vector3 at = p.transform.position;
            Color col = ProcArt.PowerColor(kind);
            float duration = s.PickupFor(kind).duration;
            Destroy(p.gameObject);

            Grandmother target = collector;
            bool curse = PowerInfo.IsCurse(kind);
            if (curse)
            {
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && all[i] != collector) target = all[i];
            }

            target.Powers.Grant(kind, duration);

            Juice.Ring(at, new Color(col.r, col.g, col.b, 0.9f), 1.5f, 9f, 0.4f);
            Juice.Sparkles(at, col, 16, 20f);
            Juice.Shake(curse ? 0.3f : 0.15f);
            Juice.Play(curse ? Sfx.Curse() : Sfx.Pickup(), 0.9f);
            if (curse)
            {
                Juice.Ring(target.transform.position, new Color(1f, 0.3f, 0.3f, 0.8f), 2f, 12f, 0.5f);
            }
        }

        private void ClearPickups(bool withPoof)
        {
            for (int i = Pickup.All.Count - 1; i >= 0; i--)
            {
                if (withPoof) Juice.Sparkles(Pickup.All[i].transform.position, new Color(0.8f, 0.8f, 0.85f), 5, 6f);
                Destroy(Pickup.All[i].gameObject);
            }
        }

        private void ClearGrannyPowers()
        {
            GameController gc = GameController.Instance;
            if (gc == null || !gc.IsReady) return;
            Grandmother[] gs = gc.Grandmothers;
            for (int i = 0; i < gs.Length; i++)
                if (gs[i] != null && gs[i].Powers != null) gs[i].Powers.ClearAll();
        }

        // ------------------------------------------------------------------------------------------------
        // Explosions, time scale
        // ------------------------------------------------------------------------------------------------

        private void OnCarExploded(Car car, int byGranny)
        {
            if (!s.pickupsEnabled) return;
            Vector3 pos = car.transform.position;
            Juice.Explosion(pos, CarColor(car), car.transform.localScale.x);
            AudioClip clip = s.explosionClip != null ? s.explosionClip : Sfx.Explosion();
            Juice.Play(clip, 1f);
            Juice.HitStop(s.hitStopSeconds);
        }

        private static Color CarColor(Car car)
        {
            string n = car.Renderer != null && car.Renderer.sprite != null ? car.Renderer.sprite.name.ToLowerInvariant() : "";
            if (n.Contains("blue")) return new Color(0.25f, 0.5f, 1f);
            if (n.Contains("green")) return new Color(0.25f, 0.8f, 0.3f);
            if (n.Contains("pink")) return new Color(1f, 0.45f, 0.75f);
            if (n.Contains("yellow")) return new Color(1f, 0.85f, 0.2f);
            return new Color(0.8f, 0.3f, 0.2f);
        }

        private void UpdateTimeScale(float dt, bool playing, GameController gc)
        {
            bool slow = false;
            if (playing && released)
            {
                Grandmother[] gs = gc.Grandmothers;
                for (int i = 0; i < gs.Length; i++)
                    if (gs[i] != null && gs[i].Powers != null && gs[i].Powers.Has(PowerKind.SlowMo)) slow = true;
            }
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

    /// <summary>Creates the ChaosDirector when the game scene loads (no scene edits needed).</summary>
    public static class ChaosBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindObjectOfType<GameController>() == null) return; // not the game scene
            if (Object.FindObjectOfType<ChaosDirector>() != null) return;  // already placed by hand
            GameObject go = new GameObject("ChaosDirector");
            go.AddComponent<ChaosDirector>();
        }
    }
}
