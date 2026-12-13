using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    [Serializable]
    public class PickupConfig
    {
        public PowerKind kind;
        [Tooltip("Untick to remove this pickup from the game.")]
        public bool enabled = true;
        [Tooltip("Relative spawn weight. 0 = never.")]
        public float weight = 1f;
        [Tooltip("How long the power lasts once collected (seconds). Curses use this on the victim.")]
        public float duration = 8f;
        [Range(0f, 1f), Tooltip("Chaos level (0..1) at which this pickup starts to appear.")]
        public float minChaos = 0f;

        public PickupConfig() { }

        public PickupConfig(PowerKind kind, float weight, float duration, float minChaos)
        {
            this.kind = kind;
            this.weight = weight;
            this.duration = duration;
            this.minChaos = minChaos;
        }
    }

    [Serializable]
    public class EventConfig
    {
        public ChaosEventKind kind;
        public bool enabled = true;
        public float weight = 1f;
        [Tooltip("How long the effect lasts (seconds), after the warning banner.")]
        public float duration = 9f;
        [Range(0f, 1f), Tooltip("Chaos level (0..1) at which this event can start happening.")]
        public float minChaos = 0.2f;

        public EventConfig() { }

        public EventConfig(ChaosEventKind kind, float weight, float duration, float minChaos)
        {
            this.kind = kind;
            this.weight = weight;
            this.duration = duration;
            this.minChaos = minChaos;
        }
    }

    /// <summary>
    /// All tuning knobs for the chaos systems in one asset: Assets/Resources/Chaos/ChaosSettings.asset.
    /// Edit it in the Inspector (no code change needed). If the asset is missing the defaults below are used.
    /// Create extra presets with: Assets > Create > Granny Crossing > Chaos Settings.
    /// </summary>
    [CreateAssetMenu(menuName = "Granny Crossing/Chaos Settings", fileName = "ChaosSettings")]
    public class ChaosSettings : ScriptableObject
    {
        public const string ResourcePath = "Chaos/ChaosSettings";

        [Header("Master switches")]
        [Tooltip("Off = the original game, none of the chaos systems run (day/night stays as configured below).")]
        public bool chaosEnabled = true;
        public bool pickupsEnabled = true;
        public bool eventsEnabled = true;
        [Tooltip("Seconds after pressing a key to start before the match clock starts (grannies are locked for 3.75 s).")]
        public float startGraceSeconds = 3.75f;

        [Header("Chaos ramp")]
        [Tooltip("Seconds of play until chaos reaches 100%.")]
        public float rampDuration = 75f;
        [Tooltip("1 = linear ramp. Above 1 = calm start and a steeper finish. Below 1 = fast start.")]
        public float rampExponent = 1.2f;
        [Tooltip("Chaos level (0..1) at which stage 1, 2, 3 ... begins. Stage names below must have one more entry.")]
        public float[] stageThresholds = { 0.2f, 0.4f, 0.6f, 0.8f };
        public string[] stageNames = { "CALM", "BUSY", "RUSH HOUR", "MAYHEM", "TOTAL CHAOS" };

        [Header("Traffic")]
        [Tooltip("Extra cars added on top of the original 10 when chaos hits 100%.")]
        [Range(0, 16)] public int extraCarsAtMax = 8;
        [Tooltip("Car speed multiplier at chaos 100% (1 = unchanged).")]
        public float carSpeedMultiplierAtMax = 1.8f;
        [Tooltip("Seconds before an exploded car drives in again.")]
        public float carRespawnDelay = 2.5f;

        [Header("Pickup spawning")]
        public float firstPickupDelay = 4f;
        [Tooltip("Seconds between pickups at chaos 0.")]
        public float pickupIntervalStart = 8f;
        [Tooltip("Seconds between pickups at chaos 100%.")]
        public float pickupIntervalAtMax = 2.5f;
        [Range(0f, 0.9f), Tooltip("Random +- fraction applied to each interval.")]
        public float pickupIntervalJitter = 0.3f;
        [Tooltip("Max pickups lying around at chaos 0 / chaos 100%.")]
        public int maxPickupsStart = 2;
        public int maxPickupsAtMax = 6;
        public float pickupLifetime = 14f;
        [Tooltip("How close (world units) a granny must get to grab a pickup.")]
        public float pickupGrabRadius = 2.7f;
        [Range(0f, 1f), Tooltip("Chance a pickup lands on a safe island strip instead of the roads.")]
        public float islandSpawnChance = 0.25f;

        [Header("Pickup table")]
        public List<PickupConfig> pickups = DefaultPickups();

        [Header("Power tuning")]
        [Tooltip("Number of thrown items in a shotgun burst (odd looks best).")]
        [Range(2, 9)] public int spreadCount = 5;
        [Tooltip("Degrees between neighbouring items in a burst.")]
        public float spreadAngle = 13f;
        [Tooltip("Hop length multiplier while Turbo Hops is active (keep <= 2 so grannies can't skip the river walls).")]
        [Range(1f, 2f)] public float speedBoostHopMultiplier = 1.7f;
        public float magnetRadius = 18f;
        public float magnetPullSpeed = 16f;
        [Tooltip("Hits the shield absorbs before it pops (it also times out).")]
        public int shieldHits = 2;
        [Tooltip("Time.timeScale while Slow-Mo is active.")]
        [Range(0.15f, 0.9f)] public float slowMoScale = 0.5f;
        [Tooltip("Wild-arrow curse: how many times faster the arrow spins.")]
        public float wildArrowSpeedFactor = 3.3f;

        [Header("Weird events")]
        public float firstEventChaos = 0.15f;
        public float eventIntervalStart = 25f;
        public float eventIntervalAtMax = 10f;
        [Range(0f, 0.9f)] public float eventIntervalJitter = 0.25f;
        [Tooltip("Warning time between the banner and the effect starting.")]
        public float eventTelegraphSeconds = 1.5f;
        public List<EventConfig> events = DefaultEvents();

        [Header("Day / night")]
        public bool dayNightEnabled = true;
        public DayNightMode dayNightMode = DayNightMode.Cycle;
        [Tooltip("Seconds for one full day (Cycle mode). The match starts at noon.")]
        public float cycleSeconds = 60f;
        [Range(0f, 1f), Tooltip("Where in the cycle a match starts (0 = noon, 0.5 = midnight).")]
        public float startPhase = 0f;
        [Range(0f, 1f), Tooltip("How dark the screen gets at full night (1 = pitch black). Keep < 0.8 for playability.")]
        public float maxDarkness = 0.62f;
        public Color nightTint = new Color(0.05f, 0.08f, 0.26f, 1f);
        public Color duskTint = new Color(0.95f, 0.42f, 0.12f, 1f);
        [Range(0f, 1f)] public float duskStrength = 0.3f;
        [Range(0f, 1f), Tooltip("Brightness of headlights and granny lanterns at full night.")]
        public float lightIntensity = 0.85f;
        public Color headlightColor = new Color(1f, 0.93f, 0.62f, 1f);
        [Tooltip("Seconds of fade between day and night when alternating rounds.")]
        public float roundFadeSeconds = 2.5f;

        [Header("Juice")]
        [Range(0f, 2f)] public float screenShake = 1f;
        [Range(0f, 0.3f)] public float hitStopSeconds = 0.07f;
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        [Tooltip("Optional: real clip to play when a car explodes (e.g. Sounds/Accident_crash). Empty = synthesized boom.")]
        public AudioClip explosionClip;

        // ---------------------------------------------------------------------------------------------------
        // Defaults + lookups
        // ---------------------------------------------------------------------------------------------------

        public static List<PickupConfig> DefaultPickups()
        {
            return new List<PickupConfig>
            {
                new PickupConfig(PowerKind.CarBuster, 1.2f, 9f, 0f),
                new PickupConfig(PowerKind.Shield, 1.2f, 12f, 0f),
                new PickupConfig(PowerKind.SpreadShot, 1.2f, 10f, 0f),
                new PickupConfig(PowerKind.SpeedBoost, 1.0f, 8f, 0f),
                new PickupConfig(PowerKind.Magnet, 0.8f, 9f, 0.1f),
                new PickupConfig(PowerKind.SlowMo, 0.7f, 5f, 0.15f),
                new PickupConfig(PowerKind.FreezeCurse, 0.8f, 3f, 0.25f),
                new PickupConfig(PowerKind.WildArrowCurse, 0.8f, 6f, 0.2f),
                new PickupConfig(PowerKind.ReverseCurse, 0.8f, 6f, 0.3f)
            };
        }

        public static List<EventConfig> DefaultEvents()
        {
            return new List<EventConfig>
            {
                new EventConfig(ChaosEventKind.Blackout, 1f, 10f, 0.2f),
                new EventConfig(ChaosEventKind.Fog, 0.8f, 10f, 0.25f),
                new EventConfig(ChaosEventKind.WrongWay, 1f, 9f, 0.35f),
                new EventConfig(ChaosEventKind.MonsterTrucks, 0.9f, 9f, 0.4f),
                new EventConfig(ChaosEventKind.PickupRain, 1f, 1f, 0.15f),
                new EventConfig(ChaosEventKind.HonkHour, 0.9f, 8f, 0.5f),
                new EventConfig(ChaosEventKind.DiscoNight, 0.7f, 10f, 0.55f)
            };
        }

        public PickupConfig PickupFor(PowerKind kind)
        {
            if (pickups != null)
                for (int i = 0; i < pickups.Count; i++)
                    if (pickups[i] != null && pickups[i].kind == kind) return pickups[i];
            foreach (PickupConfig c in DefaultPickups())
                if (c.kind == kind) return c;
            return new PickupConfig(kind, 1f, 8f, 0f);
        }

        public EventConfig EventFor(ChaosEventKind kind)
        {
            if (events != null)
                for (int i = 0; i < events.Count; i++)
                    if (events[i] != null && events[i].kind == kind) return events[i];
            foreach (EventConfig c in DefaultEvents())
                if (c.kind == kind) return c;
            return new EventConfig(kind, 1f, 8f, 0.3f);
        }

        public string StageName(int stage)
        {
            if (stageNames == null || stageNames.Length == 0) return "";
            if (stage < 0) stage = 0;
            if (stage >= stageNames.Length) stage = stageNames.Length - 1;
            return stageNames[stage];
        }

        public static ChaosSettings LoadOrDefault()
        {
            ChaosSettings s = Resources.Load<ChaosSettings>(ResourcePath);
            if (s == null)
            {
                Debug.LogWarning("[Chaos] No Resources/" + ResourcePath + ".asset found - using built-in defaults.");
                s = CreateInstance<ChaosSettings>();
            }
            return s;
        }
    }
}
