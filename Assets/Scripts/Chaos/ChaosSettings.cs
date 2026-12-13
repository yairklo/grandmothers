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
        [Range(0f, 1f), Tooltip("Traffic ramp level (0..1) at which this pickup starts to appear.")]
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

    /// <summary>
    /// All tuning knobs in one asset: Assets/Resources/Chaos/ChaosSettings.asset.
    /// Edit it in the Inspector (no code change needed). If the asset is missing the defaults below are used.
    /// Create extra presets with: Assets > Create > Granny Crossing > Game Settings.
    /// </summary>
    [CreateAssetMenu(menuName = "Granny Crossing/Game Settings", fileName = "ChaosSettings")]
    public class ChaosSettings : ScriptableObject
    {
        public const string ResourcePath = "Chaos/ChaosSettings";

        [Header("Additions (both off = the original game)")]
        [Tooltip("Power-up / curse pickups on the road, their effects and the small power panels in the bottom corners.")]
        public bool pickupsEnabled = true;
        [Tooltip("Day/night tint, car lights and granny lanterns. Settings in the Day / night section below.")]
        public bool dayNightEnabled = true;

        [Header("Traffic build-up")]
        [Tooltip("Off = traffic stays exactly as in the original game for the whole match.")]
        public bool trafficRampEnabled = true;
        [Tooltip("Seconds after the grannies are released before traffic starts to build (original traffic until then).")]
        public float trafficRampDelay = 20f;
        [Tooltip("Seconds from the start of the build-up until traffic reaches its peak. The curve is a smoothstep: very gentle at first, easing into the peak.")]
        public float trafficRampSeconds = 360f;
        [Tooltip("Car speed multiplier at the start of a match (1 = original game).")]
        public float speedMultiplierStart = 1f;
        [Tooltip("Car speed multiplier at the peak.")]
        public float speedMultiplierPeak = 1.4f;
        [Tooltip("Extra cars on top of the original 10 at the start of a match (0 = original game).")]
        [Range(0, 16)] public int extraCarsStart = 0;
        [Tooltip("Extra cars on top of the original 10 at the peak. They join one at a time, at random moments spread over the build-up, driving in from off-screen.")]
        [Range(0, 16)] public int extraCarsPeak = 6;
        [Range(0f, 0.5f), Tooltip("How far (fraction of a slot) each extra car's arrival is randomly moved earlier or later.")]
        public float extraCarArrivalJitter = 0.4f;
        [Range(0f, 0.25f), Tooltip("Slow random wobble of traffic speed (+- fraction), faded in over the first 30 s. 0 = none.")]
        public float speedVariation = 0.05f;
        [Tooltip("Seconds per wobble of the speed variation (bigger = slower drift).")]
        public float speedVariationPeriod = 20f;
        [Tooltip("Seconds before an exploded car (Car Buster pickup) drives in again.")]
        public float carRespawnDelay = 2.5f;

        [Header("Pickup spawning")]
        public float firstPickupDelay = 4f;
        [Tooltip("Seconds between pickups at the start of a match.")]
        public float pickupIntervalStart = 8f;
        [Tooltip("Seconds between pickups at the traffic peak.")]
        public float pickupIntervalAtMax = 2.5f;
        [Range(0f, 0.9f), Tooltip("Random +- fraction applied to each interval.")]
        public float pickupIntervalJitter = 0.3f;
        [Tooltip("Max pickups lying around at the start / at the traffic peak.")]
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

        [Header("Day / night (only used when dayNightEnabled is on)")]
        public DayNightMode dayNightMode = DayNightMode.Cycle;
        [Tooltip("Seconds for one full day (Cycle mode). The match starts at noon. Long = slow, unobtrusive light changes.")]
        public float cycleSeconds = 120f;
        [Range(0f, 1f), Tooltip("Where in the cycle a match starts (0 = noon, 0.5 = midnight).")]
        public float startPhase = 0f;
        [Range(0f, 1f), Tooltip("How dark the screen gets at full night (1 = pitch black). Keep < 0.8 for playability.")]
        public float maxDarkness = 0.62f;
        public Color nightTint = new Color(0.05f, 0.08f, 0.26f, 1f);
        public Color duskTint = new Color(0.95f, 0.42f, 0.12f, 1f);
        [Range(0f, 1f)] public float duskStrength = 0.3f;
        [Range(0f, 1f), Tooltip("Brightness of headlights and granny lanterns at full night.")]
        public float lightIntensity = 0.85f;
        [Tooltip("Multiplies the headlight beam and lantern sprites (white = the art's own warm colour).")]
        public Color headlightColor = Color.white;
        [Tooltip("Length in world units of each of a car's two headlight beams (a car is 9 units long).")]
        public float headlightBeamLength = 8f;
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

        public PickupConfig PickupFor(PowerKind kind)
        {
            if (pickups != null)
                for (int i = 0; i < pickups.Count; i++)
                    if (pickups[i] != null && pickups[i].kind == kind) return pickups[i];
            foreach (PickupConfig c in DefaultPickups())
                if (c.kind == kind) return c;
            return new PickupConfig(kind, 1f, 8f, 0f);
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
