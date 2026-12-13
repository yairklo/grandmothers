using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// The conductor of the feature pass. Watches the match state exposed by GameController and, while a match is
    /// running, drives: the chaos ramp (traffic, pickups, events), pickup spawning/collection, weird events,
    /// the day/night theme and the global time scale (slow-mo / hit-stop).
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

        private class ActiveEvent
        {
            public ChaosEventKind kind;
            public float telegraph;
            public float remaining;
            public bool started;
        }

        // ---- runtime state -------------------------------------------------------------------------------
        private ChaosSettings s;
        private DayNightCycle dayNight;
        private JuiceLayer juice;
        private float baseFixedDelta = 0.02f;

        private bool inMatch;
        private bool released;
        private float clock;                 // seconds since the grannies were released (negative during countdown)
        private float level;                 // 0..1 chaos
        private int stage;
        private float pickupTimer;
        private float eventTimer;
        private ActiveEvent activeEvent;
        private ChaosEventKind lastEvent = (ChaosEventKind)(-1);
        private float slowFactor = 1f;
        private int matchesPlayed;

        private readonly List<Car> extras = new List<Car>();
        private readonly HashSet<int> reversedLanes = new HashSet<int>();
        private float monsterScale = 1f;
        private float eventSpeedMult = 1f;
        private bool forceAllExtras;

        // ---- banner / HUD data ---------------------------------------------------------------------------
        public string BannerTitle { get; private set; }
        public string BannerSub { get; private set; }
        public Color BannerColor { get; private set; }
        public float BannerAge { get; private set; }
        public float BannerLife { get; private set; }

        public ChaosSettings Settings { get { return s; } }
        public DayNightCycle DayNight { get { return dayNight; } }
        public bool InMatch { get { return inMatch; } }
        public bool Released { get { return released; } }
        public float Clock { get { return clock; } }
        public float Level { get { return level; } }
        public int Stage { get { return stage; } }
        public string StageName { get { return s.StageName(stage); } }
        public int MatchesPlayed { get { return matchesPlayed; } }
        public bool EventActive { get { return activeEvent != null; } }

        // ------------------------------------------------------------------------------------------------
        // Setup
        // ------------------------------------------------------------------------------------------------

        private void Awake()
        {
            Instance = this;
            s = settings != null ? settings : ChaosSettings.LoadOrDefault();
            current = s;
            baseFixedDelta = Time.fixedDeltaTime;

            juice = gameObject.AddComponent<JuiceLayer>();
            juice.Configure(s.sfxVolume, s.screenShake);
            dayNight = gameObject.AddComponent<DayNightCycle>();
            dayNight.Configure(s);
            gameObject.AddComponent<ChaosHud>();
            Car.RespawnDelay = s.carRespawnDelay;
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
            matchesPlayed++;
            inMatch = true;
            released = false;
            clock = -Mathf.Max(0f, s.startGraceSeconds);
            level = 0f;
            stage = 0;
            activeEvent = null;
            lastEvent = (ChaosEventKind)(-1);
            slowFactor = 1f;
            BannerAge = BannerLife = 0f;
            ResetWorld(true);
            dayNight.ResetToDay();
            dayNight.OnMatchStart();
            pickupTimer = s.firstPickupDelay;
            eventTimer = ChaosMath.NextInterval(s.eventIntervalStart, s.eventIntervalAtMax, 0f, s.eventIntervalJitter, Random.value);
        }

        private void OnMatchEnded(int winner)
        {
            if (inMatch)
            {
                inMatch = false;
                released = false;
                EndEvent();
                ClearPickups(true);
                ClearGrannyPowers();
                RestoreTime();
                slowFactor = 1f;
            }

            if (winner == 0)
            {
                // Back on the title screen (also reached from the win screen): calm, day, original traffic.
                ResetWorld(true);
                dayNight.ResetToDay();
            }
            else
            {
                Car.GlobalSpeedMultiplier = 1f; // win screen: traffic keeps driving, just not at chaos speed
            }
        }

        // Puts traffic and pickups back to the original game.
        private void ResetWorld(bool deactivateExtras)
        {
            ClearPickups(false);
            ClearGrannyPowers();
            EndEvent();
            Car.GlobalSpeedMultiplier = 1f;
            eventSpeedMult = 1f;
            monsterScale = 1f;
            forceAllExtras = false;
            reversedLanes.Clear();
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

            if (BannerLife > 0f)
            {
                BannerAge += dt;
                if (BannerAge >= BannerLife) BannerLife = BannerAge = 0f;
            }

            bool playing = inMatch && gc.IsGameRunning && !gc.IsGameOver;
            if (playing)
            {
                clock += dt;
                if (!released && clock >= 0f)
                {
                    released = true;
                    OnReleased();
                }
                if (released && s.chaosEnabled) TickChaos(dt, gc);
            }

            dayNight.Tick(clock, inMatch && gc.IsGameRunning, dt);
            UpdateTimeScale(dt, playing, gc);
        }

        private void OnReleased()
        {
            if (s.chaosEnabled) ShowBanner("GO GRANNIES!", "Grab the glowing badges", new Color(1f, 0.9f, 0.3f), 2.0f);
        }

        private void TickChaos(float dt, GameController gc)
        {
            level = ChaosMath.Level(clock, s.rampDuration, s.rampExponent);
            int newStage = ChaosMath.StageIndex(level, s.stageThresholds);
            if (newStage > stage)
            {
                stage = newStage;
                OnStageUp();
            }

            ApplyTraffic(gc);

            if (s.pickupsEnabled)
            {
                pickupTimer -= dt;
                if (pickupTimer <= 0f)
                {
                    if (TrySpawnPickup(gc)) pickupTimer = ChaosMath.NextInterval(s.pickupIntervalStart, s.pickupIntervalAtMax, level, s.pickupIntervalJitter, Random.value);
                    else pickupTimer = 0.75f; // field is full: look again soon
                }
            }
            UpdatePickups(dt, gc);

            if (s.eventsEnabled) TickEvents(dt, gc);
        }

        // ------------------------------------------------------------------------------------------------
        // Stage ramp
        // ------------------------------------------------------------------------------------------------

        private static readonly string[] StageSubs =
        {
            "", "Traffic is picking up", "Cars speed up, purses fall faster", "Everyone is late for bingo", "Nothing is safe. Nothing."
        };

        private void OnStageUp()
        {
            Color c = Color.Lerp(new Color(1f, 0.9f, 0.3f), new Color(1f, 0.2f, 0.15f), Mathf.Clamp01(stage / (float)Mathf.Max(1, s.stageNames.Length - 1)));
            string sub = stage < StageSubs.Length ? StageSubs[stage] : "";
            ShowBanner(s.StageName(stage) + "!", sub, c, 2.4f);
            Juice.Play(Sfx.StageUp(), 0.9f);
            Juice.Shake(0.35f + 0.1f * stage);
        }

        public void ShowBanner(string title, string sub, Color color, float seconds)
        {
            BannerTitle = title;
            BannerSub = sub;
            BannerColor = color;
            BannerAge = 0f;
            BannerLife = seconds;
        }

        // ------------------------------------------------------------------------------------------------
        // Traffic
        // ------------------------------------------------------------------------------------------------

        private void ApplyTraffic(GameController gc)
        {
            Car.GlobalSpeedMultiplier = ChaosMath.Lerp(1f, s.carSpeedMultiplierAtMax, level) * eventSpeedMult;

            int want = ChaosMath.CountForLevel(level, s.extraCarsAtMax);
            if (forceAllExtras) want = Mathf.Max(want, s.extraCarsAtMax);

            while (extras.Count < want)
            {
                int lane = 1 + (extras.Count % 8);
                Car c = gc.SpawnExtraCar(lane);
                c.gameObject.SetActive(false);
                extras.Add(c);
            }

            for (int i = 0; i < extras.Count; i++)
            {
                Car c = extras[i];
                if (c == null) continue;
                bool shouldBeOn = i < want;
                if (shouldBeOn && !c.gameObject.activeSelf)
                {
                    c.ResetToEntry(Random.value * 12f);
                    c.gameObject.SetActive(true);
                    c.SetReversed(reversedLanes.Contains(c.Lane));
                    c.SetScaleTarget(monsterScale);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Pickups
        // ------------------------------------------------------------------------------------------------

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
            Juice.PopText(target.transform.position + new Vector3(0f, 4.5f, 0f), PowerInfo.Title(kind), curse ? new Color(1f, 0.35f, 0.3f) : col, 62);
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
        // Events
        // ------------------------------------------------------------------------------------------------

        private void TickEvents(float dt, GameController gc)
        {
            if (activeEvent == null)
            {
                eventTimer -= dt;
                if (eventTimer <= 0f && level >= s.firstEventChaos)
                {
                    ChaosEventKind kind;
                    if (PickEvent(out kind)) StartEvent(kind);
                    else eventTimer = 3f;
                }
                return;
            }

            if (activeEvent.telegraph > 0f)
            {
                activeEvent.telegraph -= dt;
                if (activeEvent.telegraph <= 0f)
                {
                    activeEvent.started = true;
                    BeginEffect(activeEvent.kind, gc);
                }
                return;
            }

            activeEvent.remaining -= dt;
            if (activeEvent.remaining <= 0f)
            {
                EndEvent();
                eventTimer = ChaosMath.NextInterval(s.eventIntervalStart, s.eventIntervalAtMax, level, s.eventIntervalJitter, Random.value);
            }
        }

        private bool PickEvent(out ChaosEventKind kind)
        {
            ChaosEventKind[] all = (ChaosEventKind[])System.Enum.GetValues(typeof(ChaosEventKind));
            float[] weights = new float[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                EventConfig cfg = s.EventFor(all[i]);
                float w = (cfg.enabled && level >= cfg.minChaos) ? cfg.weight : 0f;
                if (all[i] == lastEvent) w *= 0.15f; // avoid repeats
                weights[i] = w;
            }
            int idx = ChaosMath.PickWeighted(weights, Random.value);
            kind = idx >= 0 ? all[idx] : ChaosEventKind.Blackout;
            return idx >= 0;
        }

        private void StartEvent(ChaosEventKind kind)
        {
            EventConfig cfg = s.EventFor(kind);
            lastEvent = kind;
            activeEvent = new ActiveEvent();
            activeEvent.kind = kind;
            activeEvent.telegraph = kind == ChaosEventKind.PickupRain ? 0.5f : s.eventTelegraphSeconds;
            activeEvent.remaining = cfg.duration;
            ShowBanner(PowerInfo.EventTitle(kind), PowerInfo.EventSubtitle(kind), new Color(1f, 0.35f + 0.4f * (1f - level), 0.2f), s.eventTelegraphSeconds + 1.4f);
            Juice.Play(Sfx.Siren(), 0.8f);
            Juice.Shake(0.4f);
        }

        private void BeginEffect(ChaosEventKind kind, GameController gc)
        {
            switch (kind)
            {
                case ChaosEventKind.Blackout:
                    dayNight.BlackoutActive = true;
                    break;
                case ChaosEventKind.Fog:
                    dayNight.FogActive = true;
                    break;
                case ChaosEventKind.DiscoNight:
                    dayNight.DiscoActive = true;
                    break;
                case ChaosEventKind.WrongWay:
                    reversedLanes.Clear();
                    int guard = 0;
                    while (reversedLanes.Count < 4 && guard++ < 50) reversedLanes.Add(Random.Range(0, gc.LaneCount));
                    for (int i = 0; i < Car.All.Count; i++)
                        if (reversedLanes.Contains(Car.All[i].Lane)) Car.All[i].SetReversed(true);
                    break;
                case ChaosEventKind.MonsterTrucks:
                    monsterScale = 1.55f;
                    for (int i = 0; i < Car.All.Count; i++) Car.All[i].SetScaleTarget(monsterScale);
                    break;
                case ChaosEventKind.HonkHour:
                    eventSpeedMult = 1.45f;
                    forceAllExtras = true;
                    break;
                case ChaosEventKind.PickupRain:
                    int n = 3 + Mathf.RoundToInt(level * 4f);
                    for (int i = 0; i < n; i++) SpawnPickupNow(gc);
                    break;
            }
            Juice.Shake(0.25f);
        }

        private void EndEvent()
        {
            if (activeEvent == null) return;
            ChaosEventKind kind = activeEvent.kind;
            bool wasStarted = activeEvent.started;
            activeEvent = null;
            if (!wasStarted) return;
            switch (kind)
            {
                case ChaosEventKind.Blackout: dayNight.BlackoutActive = false; break;
                case ChaosEventKind.Fog: dayNight.FogActive = false; break;
                case ChaosEventKind.DiscoNight: dayNight.DiscoActive = false; break;
                case ChaosEventKind.WrongWay:
                    reversedLanes.Clear();
                    for (int i = 0; i < Car.All.Count; i++) Car.All[i].SetReversed(false);
                    break;
                case ChaosEventKind.MonsterTrucks:
                    monsterScale = 1f;
                    for (int i = 0; i < Car.All.Count; i++) Car.All[i].SetScaleTarget(1f);
                    break;
                case ChaosEventKind.HonkHour:
                    eventSpeedMult = 1f;
                    forceAllExtras = false;
                    break;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Explosions, time scale
        // ------------------------------------------------------------------------------------------------

        private void OnCarExploded(Car car, int byGranny)
        {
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
