using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Day/night themes without any custom shader: a screen-sized tint overlay whose alpha is the "darkness",
    /// plus additive-looking light sprites (car headlights and tail-lights, granny lanterns) drawn on top of it.
    /// Cars drive under the overlay, grannies / thrown items / pickups are drawn above it so the game stays readable.
    /// Only created when ChaosSettings.dayNightEnabled is on.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        // Sorting orders. The scene uses 0..3 for the world and 10 for the "cross the road" splash.
        private const int OverlayOrder = 4, LightOrder = 6, GrannyNightOrder = 7, PointerNightOrder = 8;

        // Two headlight beams (front-left / front-right lamps) and two tail lights (rear corners) per car.
        private class CarRig
        {
            public SpriteRenderer[] beams = new SpriteRenderer[2];
            public SpriteRenderer[] tails = new SpriteRenderer[2];
            public Transform root;
        }

        // Lamp positions in the car sprite's local space (car sprites are 180 px at PPU 20 = 9 units, pivot centred;
        // the body is drawn slightly left of centre). Measured from the yellow lamp pixels of the original car art.
        // The pair at the end the car is driving towards is used for headlights, the other pair for tail lights.
        private static readonly float[] LampXBottom = { -1.97f, 1.02f };
        private static readonly float[] LampXTop = { -1.775f, 0.825f };
        private const float LampYBottom = -3.34f, LampYTop = 3.555f;

        private Sprite beamSprite, tailSprite, lanternSprite;
        private float beamScale, tailScale, lanternScale;

        private GameController game;
        private ChaosSettings s;
        private Transform root;
        private SpriteRenderer overlay;
        private readonly Dictionary<Car, CarRig> rigs = new Dictionary<Car, CarRig>();
        private readonly List<SpriteRenderer> lanterns = new List<SpriteRenderer>(); // one per granny
        private Camera cam;

        private float darkness;      // current, 0..maxDarkness
        private float duskAmount;
        private int roundIndex;      // counts matches since the app started (alternating-rounds mode)

        // Matches the original sorting of the grannies/pointers so day looks exactly like the original game.
        private readonly Dictionary<SpriteRenderer, int> originalOrder = new Dictionary<SpriteRenderer, int>();

        public float Darkness { get { return darkness; } }

        /// <summary>0 = full day, 1 = full night.</summary>
        public float NightFactor
        {
            get { return s.maxDarkness <= 0.001f ? 0f : Mathf.Clamp01(darkness / s.maxDarkness); }
        }

        public string PhaseLabel { get; private set; }

        internal void Init(GameController controller, ChaosSettings settings)
        {
            game = controller;
            s = settings;
        }

        private void RefreshLightScales()
        {
            float len = Mathf.Max(1f, s.headlightBeamLength);
            beamScale = beamSprite != null ? ArtKit.ScaleFor(beamSprite, len) : len;
            tailScale = tailSprite != null ? ArtKit.ScaleFor(tailSprite, 1.0f) : 1.4f;
        }

        private void Awake()
        {
            PhaseLabel = "DAY";
            root = new GameObject("DayNight").transform;
            root.SetParent(transform, false);
            overlay = MakeSr("NightOverlay", ProcArt.Square(), OverlayOrder);
            overlay.enabled = false;
            // Restyled pixel-art lights, or the procedural soft shapes if a sprite is missing.
            beamSprite = ArtKit.Get(ArtKit.FxHeadlight);
            tailSprite = ArtKit.Get(ArtKit.FxTaillight);
            lanternSprite = ArtKit.Get(ArtKit.FxLantern);
            lanternScale = lanternSprite != null ? ArtKit.ScaleFor(lanternSprite, 13f) : 15f;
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

            // Cycle mode is already smooth; the others fade. A single rate handles both.
            float rate = (s.maxDarkness / Mathf.Max(0.2f, s.roundFadeSeconds));
            darkness = Mathf.MoveTowards(darkness, target, rate * dt);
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
            overlay.enabled = alpha > 0.004f;
            overlay.transform.position = new Vector3(cp.x, cp.y, 0f);
            overlay.transform.localScale = new Vector3(w, h, 1f);
            overlay.color = new Color(tint.r, tint.g, tint.b, alpha);

            // --- lights --------------------------------------------------------------------------------------
            float nightK = NightFactor;
            float k = nightK * s.lightIntensity;
            Color lightColor = s.headlightColor;
            RefreshLightScales();
            UpdateCarLights(k, lightColor);
            UpdateGrannies(nightK, k);
        }

        private void UpdateCarLights(float k, Color lightColor)
        {
            // Create rigs for new cars.
            foreach (Car car in game.Traffic)
                if (!rigs.ContainsKey(car)) rigs[car] = BuildRig();

            foreach (KeyValuePair<Car, CarRig> kv in rigs)
            {
                Car car = kv.Key;
                CarRig rig = kv.Value;
                bool show = car != null && k > 0.01f && car.isActiveAndEnabled && !car.IsExploded;
                rig.root.gameObject.SetActive(show);
                if (!show) continue;

                Vector3 dir = car.Direction;
                Transform ct = car.transform;
                float size = ct.localScale.x;
                bool frontIsLocalUp = Vector3.Dot(dir, ct.up) > 0f;
                float[] frontX = frontIsLocalUp ? LampXTop : LampXBottom, rearX = frontIsLocalUp ? LampXBottom : LampXTop;
                float frontY = frontIsLocalUp ? LampYTop : LampYBottom, rearY = frontIsLocalUp ? LampYBottom : LampYTop;
                Quaternion beamRot = Quaternion.Euler(0f, 0f, dir.y > 0f ? 0f : 180f); // the beam art points up

                Color c = lightColor;
                c.a = (beamSprite != null ? 0.55f : 0.5f) * k;
                Color tc = tailSprite != null ? new Color(1f, 1f, 1f, 0.9f * k) : new Color(1f, 0.12f, 0.1f, 0.7f * k);
                for (int side = 0; side < 2; side++)
                {
                    Vector3 lamp = ct.TransformPoint(new Vector3(frontX[side], frontY, 0f));
                    lamp.z = 0f;
                    SpriteRenderer b = rig.beams[side];
                    b.transform.rotation = beamRot;
                    if (beamSprite != null)
                    {
                        // fx_headlight's apex sits below the centre of its cell: shift so the apex is on the lamp.
                        b.transform.position = lamp + dir * (ArtKit.HeadlightApexOffset * beamScale * size);
                        b.transform.localScale = Vector3.one * (beamScale * size);
                    }
                    else
                    {
                        b.transform.position = lamp; // procedural cone: pivot at the apex
                        b.transform.localScale = new Vector3(0.45f * beamScale * size, beamScale * size, 1f);
                    }
                    b.color = c;

                    Vector3 rear = ct.TransformPoint(new Vector3(rearX[side], rearY, 0f));
                    rear.z = 0f;
                    SpriteRenderer t = rig.tails[side];
                    t.transform.position = rear;
                    t.transform.localScale = Vector3.one * (tailScale * size);
                    t.color = tc;
                }
            }
        }

        private CarRig BuildRig()
        {
            CarRig r = new CarRig();
            r.root = new GameObject("CarLights").transform;
            r.root.SetParent(root, false);
            for (int side = 0; side < 2; side++)
            {
                string n = side == 0 ? "L" : "R";
                r.beams[side] = MakeIn(r.root, "beam" + n, beamSprite != null ? beamSprite : ProcArt.Cone());
                r.tails[side] = MakeIn(r.root, "tail" + n, tailSprite != null ? tailSprite : ProcArt.SoftCircle());
            }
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
            Grandmother[] everyone = game.Everyone;
            bool night = nightK > 0.05f || overlay.color.a > 0.12f;

            for (int i = 0; i < everyone.Length; i++)
            {
                if (i == lanterns.Count)
                {
                    lanterns.Add(MakeSr("Lantern" + i, lanternSprite != null ? lanternSprite : ProcArt.SoftCircle(), LightOrder));
                    lanterns[i].transform.localScale = Vector3.one * lanternScale;
                    lanterns[i].enabled = false;
                }
                Grandmother g = everyone[i];
                if (!game.InPlay(g))
                {
                    lanterns[i].enabled = false;
                    continue;
                }

                SpriteRenderer body = g.Body;
                if (body != null) SetOrder(body, night ? GrannyNightOrder : -1);
                Transform ptr = g.Pointer;
                if (ptr != null)
                {
                    SpriteRenderer psr = ptr.GetComponent<SpriteRenderer>();
                    if (psr != null) SetOrder(psr, night ? PointerNightOrder : -1);
                }

                lanterns[i].enabled = k > 0.01f;
                lanterns[i].transform.position = new Vector3(g.transform.position.x, g.transform.position.y, 0f);
                lanterns[i].color = lanternSprite != null ? new Color(1f, 1f, 1f, 0.38f * k) : new Color(1f, 0.9f, 0.65f, 0.42f * k);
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

        /// <summary>Draw every granny in her original order again (the overlay is going away).</summary>
        public void RestoreOrders()
        {
            foreach (KeyValuePair<SpriteRenderer, int> kv in originalOrder)
                if (kv.Key != null) kv.Key.sortingOrder = kv.Value;
        }

        /// <summary>Back to plain day (title screen).</summary>
        public void ResetToDay()
        {
            darkness = 0f;
        }
    }
}
