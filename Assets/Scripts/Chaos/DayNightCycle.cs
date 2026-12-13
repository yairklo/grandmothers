using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Day/night themes without any custom shader: a screen-sized tint overlay whose alpha is the "darkness",
    /// plus additive-looking light sprites (car headlights and tail-lights, granny lanterns) drawn on top of it.
    /// Cars drive under the overlay, grannies / thrown items / pickups are drawn above it so the game stays readable.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        // Sorting orders. The scene uses 0..3 for the world and 10 for the "cross the road" splash.
        private const int OverlayOrder = 4, FogOrder = 5, LightOrder = 6, GrannyNightOrder = 7, PointerNightOrder = 8;

        private class CarRig
        {
            public SpriteRenderer cone, glow, tail;
            public Transform root;
        }

        private ChaosSettings s;
        private Transform root;
        private SpriteRenderer overlay, fog;
        private readonly Dictionary<Car, CarRig> rigs = new Dictionary<Car, CarRig>();
        private SpriteRenderer[] lanterns;
        private Camera cam;

        private float darkness;      // current, 0..maxDarkness (+ event boosts)
        private float fogAmount;     // 0..1
        private float discoAmount;   // 0..1
        private float duskAmount;
        private int roundIndex;      // counts matches since the app started (alternating-rounds mode)

        // Event overrides (set by ChaosDirector)
        public bool BlackoutActive;
        public bool FogActive;
        public bool DiscoActive;

        // Matches the original sorting of the grannies/pointers so day looks exactly like the original game.
        private readonly Dictionary<SpriteRenderer, int> originalOrder = new Dictionary<SpriteRenderer, int>();

        public float Darkness { get { return darkness; } }

        /// <summary>0 = full day, 1 = full night.</summary>
        public float NightFactor
        {
            get { return s.maxDarkness <= 0.001f ? 0f : Mathf.Clamp01(darkness / s.maxDarkness); }
        }

        public string PhaseLabel { get; private set; }

        public void Configure(ChaosSettings settings)
        {
            s = settings;
        }

        private void Awake()
        {
            PhaseLabel = "DAY";
            root = new GameObject("DayNight").transform;
            root.SetParent(transform, false);
            overlay = MakeSr("NightOverlay", ProcArt.Square(), OverlayOrder);
            fog = MakeSr("FogOverlay", ProcArt.Square(), FogOrder);
            overlay.enabled = false;
            fog.enabled = false;
            lanterns = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                lanterns[i] = MakeSr("Lantern" + i, ProcArt.SoftCircle(), LightOrder);
                lanterns[i].transform.localScale = Vector3.one * 15f;
                lanterns[i].enabled = false;
            }
        }

        private SpriteRenderer MakeSr(string name, Sprite sprite, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Call when a match begins (counts rounds for AlternatingRounds mode).</summary>
        public void OnMatchStart()
        {
            roundIndex++;
        }

        /// <summary>Evaluate the day/night state for this frame. <paramref name="clock"/> is seconds since the grannies were released.</summary>
        public void Tick(float clock, bool inMatch, float dt)
        {
            if (s == null) return;
            if (cam == null) cam = Camera.main;

            float target = 0f;
            duskAmount = 0f;
            string label = "DAY";

            if (s.dayNightEnabled && inMatch)
            {
                switch (s.dayNightMode)
                {
                    case DayNightMode.Cycle:
                    {
                        float phase = s.startPhase + Mathf.Max(0f, clock) / Mathf.Max(5f, s.cycleSeconds);
                        float daylight = ChaosMath.Daylight(phase);
                        target = ChaosMath.Darkness(daylight, 0.78f, 0.22f) * s.maxDarkness;
                        duskAmount = Mathf.Pow(1f - Mathf.Abs(daylight - 0.5f) * 2f, 2f);
                        bool afternoon = Mathf.Repeat(phase, 1f) < 0.5f;
                        if (daylight > 0.78f) label = "DAY";
                        else if (daylight < 0.22f) label = "NIGHT";
                        else label = afternoon ? "DUSK" : "DAWN";
                        break;
                    }
                    case DayNightMode.AlternatingRounds:
                        target = (roundIndex % 2 == 0) ? s.maxDarkness : 0f;
                        label = target > 0f ? "NIGHT" : "DAY";
                        break;
                    case DayNightMode.AlwaysNight:
                        target = s.maxDarkness;
                        label = "NIGHT";
                        break;
                    default:
                        break;
                }
            }

            if (BlackoutActive) { target = Mathf.Max(target, Mathf.Min(0.9f, s.maxDarkness + 0.25f)); label = "BLACKOUT"; }
            if (DiscoActive) { target = Mathf.Max(target, s.maxDarkness * 0.75f); label = "DISCO"; }

            // Cycle mode is already smooth; the others fade. A single rate handles both.
            float rate = (s.maxDarkness / Mathf.Max(0.2f, s.roundFadeSeconds));
            darkness = Mathf.MoveTowards(darkness, target, rate * dt * (BlackoutActive ? 2.5f : 1f));
            fogAmount = Mathf.MoveTowards(fogAmount, FogActive ? 1f : 0f, dt / 1.5f);
            discoAmount = Mathf.MoveTowards(discoAmount, DiscoActive ? 1f : 0f, dt / 0.8f);
            PhaseLabel = label;
        }

        private void LateUpdate()
        {
            if (s == null) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            // --- overlays ------------------------------------------------------------------------------------
            Vector3 cp = cam.transform.position;
            float h = cam.orthographicSize * 2f + 8f;
            float w = h * cam.aspect + 8f;

            Color tint = Color.Lerp(s.nightTint, s.duskTint, duskAmount);
            float alpha = Mathf.Max(darkness, duskAmount * s.duskStrength * (s.dayNightEnabled ? 1f : 0f));
            if (discoAmount > 0.01f)
            {
                float hue = Mathf.Repeat(Time.unscaledTime * 0.45f, 1f);
                float beat = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 12.5f);
                Color disco = Color.HSVToRGB(hue, 0.75f, 0.9f);
                tint = Color.Lerp(tint, disco, discoAmount);
                alpha = Mathf.Max(alpha, 0.34f * discoAmount * beat);
            }
            overlay.enabled = alpha > 0.004f;
            overlay.transform.position = new Vector3(cp.x, cp.y, 0f);
            overlay.transform.localScale = new Vector3(w, h, 1f);
            overlay.color = new Color(tint.r, tint.g, tint.b, alpha);

            fog.enabled = fogAmount > 0.004f;
            fog.transform.position = new Vector3(cp.x, cp.y, 0f);
            fog.transform.localScale = new Vector3(w, h, 1f);
            fog.color = new Color(0.82f, 0.85f, 0.9f, 0.66f * fogAmount);

            // --- lights --------------------------------------------------------------------------------------
            float nightK = NightFactor;
            float k = nightK * s.lightIntensity;
            Color lightColor = s.headlightColor;
            if (discoAmount > 0.01f) lightColor = Color.Lerp(lightColor, Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.9f + 0.5f, 1f), 0.6f, 1f), discoAmount);
            UpdateCarLights(k, lightColor);
            UpdateGrannies(nightK, k);
        }

        private void UpdateCarLights(float k, Color lightColor)
        {
            // Create rigs for new cars.
            for (int i = 0; i < Car.All.Count; i++)
            {
                Car car = Car.All[i];
                if (!rigs.ContainsKey(car)) rigs[car] = BuildRig();
            }

            foreach (KeyValuePair<Car, CarRig> kv in rigs)
            {
                Car car = kv.Key;
                CarRig rig = kv.Value;
                bool show = car != null && k > 0.01f && car.isActiveAndEnabled && car.IsAlive;
                rig.root.gameObject.SetActive(show);
                if (!show) continue;

                Vector3 dir = car.Direction;
                Vector3 pos = car.transform.position;
                float size = car.transform.localScale.x;
                float rot = dir.y > 0f ? 0f : 180f;

                rig.cone.transform.position = pos + dir * (3.2f * size);
                rig.cone.transform.rotation = Quaternion.Euler(0f, 0f, rot);
                rig.cone.transform.localScale = new Vector3(8.5f * size, 15f * size, 1f);
                Color c = lightColor;
                c.a = 0.62f * k;
                rig.cone.color = c;

                rig.glow.transform.position = pos + dir * (4.2f * size);
                rig.glow.transform.localScale = Vector3.one * (6.2f * size);
                Color g = lightColor;
                g.a = 0.5f * k;
                rig.glow.color = g;

                rig.tail.transform.position = pos - dir * (3.8f * size);
                rig.tail.transform.localScale = Vector3.one * (3.4f * size);
                rig.tail.color = new Color(1f, 0.12f, 0.1f, 0.7f * k);
            }
        }

        private CarRig BuildRig()
        {
            CarRig r = new CarRig();
            r.root = new GameObject("CarLights").transform;
            r.root.SetParent(root, false);
            r.cone = MakeIn(r.root, "cone", ProcArt.Cone());
            r.glow = MakeIn(r.root, "glow", ProcArt.SoftCircle());
            r.tail = MakeIn(r.root, "tail", ProcArt.SoftCircle());
            return r;
        }

        private SpriteRenderer MakeIn(Transform parent, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = LightOrder;
            return sr;
        }

        private void UpdateGrannies(float nightK, float k)
        {
            GameController gc = GameController.Instance;
            if (gc == null || !gc.IsReady) return;
            Grandmother[] gs = gc.Grandmothers;
            bool night = nightK > 0.05f || overlay.color.a > 0.12f;

            for (int i = 0; i < gs.Length && i < 2; i++)
            {
                Grandmother g = gs[i];
                if (g == null) continue;

                SpriteRenderer body = g.BodyRenderer;
                if (body != null) SetOrder(body, night ? GrannyNightOrder : -1);
                Transform ptr = g.PointerTransform;
                if (ptr != null)
                {
                    SpriteRenderer psr = ptr.GetComponent<SpriteRenderer>();
                    if (psr != null) SetOrder(psr, night ? PointerNightOrder : -1);
                }

                lanterns[i].enabled = k > 0.01f;
                lanterns[i].transform.position = new Vector3(g.transform.position.x, g.transform.position.y, 0f);
                lanterns[i].color = new Color(1f, 0.9f, 0.65f, 0.42f * k);
            }
        }

        // order < 0 restores the sprite's original sorting order.
        private void SetOrder(SpriteRenderer sr, int order)
        {
            int original;
            if (!originalOrder.TryGetValue(sr, out original))
            {
                original = sr.sortingOrder;
                originalOrder[sr] = original;
            }
            int want = order < 0 ? original : order;
            if (sr.sortingOrder != want) sr.sortingOrder = want;
        }

        /// <summary>Back to plain day (title screen).</summary>
        public void ResetToDay()
        {
            darkness = 0f;
            fogAmount = 0f;
            discoAmount = 0f;
            BlackoutActive = FogActive = DiscoActive = false;
        }
    }
}
