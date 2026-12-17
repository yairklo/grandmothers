using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Day and night in an Extended round. The whole look is a function of <see cref="Position"/> and of where the cars and
    /// grannies are. The ground is darkened and lit through a light map, cars and people are drawn above that with their own
    /// light, so no headlight can hide a car. By day nothing of it is switched on. Design: Docs~/night/spec.md.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        private GameController game;
        private ChaosSettings s;
        private int roundIndex;
        private float held = -1f;

        private readonly NightLook look = new NightLook();
        private NightScene scene;
        private NightCanvas canvas; // null: no shaders or no render texture, see Fallback
        private NightProps props;
        private NightFallback fallback;
        private GameObject root, airLayer;
        private Mesh board;
        private Material ground, air;
        private bool on, plain;

        public string PhaseLabel { get; private set; } = "DAY";
        internal void Init(GameController controller, ChaosSettings settings)
        {
            game = controller;
            s = settings;
        }
        public void OnMatchStart()
        {
            roundIndex++;
        }

        /// <summary>Where in the day we are, 0..1 (0 = noon, 0.5 = midnight). The whole look follows from it.</summary>
        internal float Position { get; private set; }

        /// <summary>Move the day on for this frame. <paramref name="clock"/> is seconds since the grannies were released.</summary>
        public void Tick(float clock, bool inMatch, float dt)
        {
            if (s == null) return;
            if (held >= 0f) { Show(held); return; }

            bool night = s.dayNightMode == DayNightMode.AlwaysNight ||
                         (s.dayNightMode == DayNightMode.AlternatingRounds && roundIndex % 2 == 0);
            if (!s.dayNightEnabled) Show(0f);
            else if (inMatch && s.dayNightMode == DayNightMode.Cycle)
                Show(s.startPhase + Mathf.Max(0f, clock) / Mathf.Max(5f, s.cycleSeconds));
            else
            {
                // After a round, and in the other modes: fade to day or night the short way round the clock.
                float target = inMatch && night ? 0.5f : Position > 0.5f ? 1f : 0f;
                Show(Mathf.MoveTowards(Position, target, 0.5f / Mathf.Max(0.2f, s.roundFadeSeconds) * dt));
            }
        }

        /// <summary>Show the day at <paramref name="position"/>. An online guest calls this every frame instead of Tick.</summary>
        internal void Show(float position)
        {
            if (s == null) return;
            Position = Mathf.Repeat(position, 1f);
            float t = Position;
            PhaseLabel = NightLook.IsDay(t) ? "DAY" : t < .42f ? "DUSK" : t <= .74f ? "NIGHT" : "DAWN";
        }

        /// <summary>For tests and screenshots, from the browser: SendMessage("ChaosDirector", "HoldDay", 0.5) stops the clock, -1 lets go.</summary>
        [UnityEngine.Scripting.Preserve]
        private void HoldDay(float position) { held = position; }

        /// <summary>For tests: 1 forces the cheaper path, 0 the full one, -1 lets the frame time decide. 2, before the first dusk: no shaders.</summary>
        [UnityEngine.Scripting.Preserve]
        private void HoldQuality(float path)
        {
            plain = path > 1.5f;
            pace.Hold(path);
        }

        /// <summary>Throws in the air this frame, on the host and on guests. Emptied every frame.</summary>
        internal static readonly List<Vector3> Throws = new List<Vector3>();

        private readonly NightPace pace = new NightPace();
        private static readonly Color Lamp = new Color32(255, 178, 104, 255), Beam = new Color32(255, 212, 116, 255), Tail = new Color32(255, 40, 40, 255),
            PurpleGlow = new Color32(196, 170, 255, 255), YellowGlow = new Color32(255, 186, 92, 255), PickupGlow = new Color32(220, 230, 255, 255);
        private static readonly int GroundW = Shader.PropertyToID("_NightGroundW"), GroundE = Shader.PropertyToID("_NightGroundE"),
            ActorW = Shader.PropertyToID("_NightActorW"), ActorE = Shader.PropertyToID("_NightActorE"),
            Haze = Shader.PropertyToID("_NightHaze"), ShadowTint = Shader.PropertyToID("_NightShadowTint"),
            Lift = Shader.PropertyToID("_NightLift"), Rim = Shader.PropertyToID("_NightRim"), GlowId = Shader.PropertyToID("_NightGlow");

        private static Shader Usable(string name)
        {
            Shader shader = Resources.Load<Shader>("Night/" + name);
            return shader != null && shader.isSupported ? shader : null;
        }

        // Built the first time a round leaves the day.
        private void Build()
        {
            root = new GameObject("Night");
            root.transform.SetParent(transform, false);
            Shader light = Usable("NightLight"), floor = Usable("NightGround"), actor = Usable("NightActor"), sprite = Usable("NightSprite");
            if (!plain && light != null && floor != null && actor != null && sprite != null && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
            {
                canvas = new NightCanvas(light);
                if (!canvas.Ready) { canvas.Destroy(); canvas = null; }
            }
            scene = new NightScene(game.transform, canvas != null ? actor : null);
            if (canvas == null)
            {
                Debug.LogWarning("Night: no shaders or render texture here, using plain sprite colours");
                fallback = new NightFallback(root.transform);
                return;
            }
            props = new NightProps(sprite, root.transform);
            board = new Mesh { name = "Night board", hideFlags = HideFlags.DontSave };
            board.vertices = new[] { new Vector3(-60f, -36f), new Vector3(-60f, 36f), new Vector3(60f, 36f), new Vector3(60f, -36f) };
            board.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            ground = Floor(floor, 0f, UnityEngine.Rendering.BlendMode.DstColor, UnityEngine.Rendering.BlendMode.SrcColor, 3010);
            air = Floor(floor, 1f, UnityEngine.Rendering.BlendMode.One, UnityEngine.Rendering.BlendMode.One, 3011);
            NightProps.NightScreen("Night ground", root.transform, board, ground, 1);
            airLayer = NightProps.NightScreen("Night haze", root.transform, board, air, 1);
        }

        private static Material Floor(Shader shader, float adds, UnityEngine.Rendering.BlendMode src, UnityEngine.Rendering.BlendMode dst, int queue)
        {
            Material m = new Material(shader) { hideFlags = HideFlags.DontSave, renderQueue = queue };
            m.SetFloat("_Air", adds);
            m.SetFloat("_Src", (float)src);
            m.SetFloat("_Dst", (float)dst);
            return m;
        }

        // After cars and grannies have moved, on the host and on guests.
        private void LateUpdate()
        {
            Draw();
            Throws.Clear();
        }

        private void Draw()
        {
            if (s == null || game == null || game.Everyone == null) return;
            bool night = s.dayNightEnabled && !NightLook.IsDay(Position);
            pace.Count(Time.unscaledDeltaTime, night);
            if (!night) { RestoreOrders(); return; }
            if (root == null) Build();
            if (!on) root.SetActive(true);
            on = true;

            look.Set(Position);
            scene.Apply(game, look);
            float lights = look[NightLook.Night] * s.lightIntensity;
            if (canvas == null) { fallback.Draw(game, scene, lights); return; }

            Globals();
            if (canvas.Ready) LightUp(lights);
            if (airLayer.activeSelf == pace.Cheap) airLayer.SetActive(!pace.Cheap);
            bool calm = JuiceLayer.Reduced;
            // The shared clock, not local time: late joiners see the same water.
            props.Draw(game, look, scene.Bushes, calm ? 0f : Position * Mathf.Max(5f, s.cycleSeconds), !calm && !pace.Cheap);
        }

        private void Globals()
        {
            Shader.SetGlobalVector(GroundW, look.Rgb(NightLook.GroundW));
            Shader.SetGlobalVector(GroundE, look.Rgb(NightLook.GroundE));
            Shader.SetGlobalVector(ActorW, look.Rgb(NightLook.ActorW));
            Shader.SetGlobalVector(ActorE, look.Rgb(NightLook.ActorE));
            Shader.SetGlobalVector(Haze, look.Rgb(NightLook.Haze));
            Shader.SetGlobalVector(ShadowTint, look.Rgb(NightLook.ShadowTint));
            Shader.SetGlobalVector(Lift, look.Rgb(NightLook.Lift));
            Shader.SetGlobalVector(Rim, look.Rgb(NightLook.Rim));
            Shader.SetGlobalVector(GlowId, new Vector4(look[NightLook.Window], look[NightLook.Lamp], look[NightLook.RimK], 0f));
        }

        private void LightUp(float k)
        {
            canvas.Begin();
            Vector2 sun = new Vector2(look[NightLook.Shadow], look[NightLook.Shadow + 1]);
            float shade = look[NightLook.Shadow + 2], contact = look[NightLook.Contact];

            foreach (Car car in game.Traffic)
            {
                if (!scene.OnRoad(car)) continue;
                Vector3 p = car.transform.position;
                float x = p.x - 0.46f, way = car.Direction.y > 0f ? 1f : -1f; // the body is drawn left of the pivot
                canvas.Shadow(x + sun.x * 1.1f, p.y - 2.1f + sun.y, new Vector2(0f, 4.2f), 2.1f, shade);
                canvas.ShadowBox(x + 0.185f, p.y, 2.475f, 4.5f, contact);
                canvas.Headlights(x, p.y + way * 4f, way, Beam, 1.05f * k);
                canvas.Glow(x, p.y - way * 4.6f, 2.9f, 2.2f, Tail, 0.5f * k);
            }
            foreach (SpriteRenderer bush in scene.Bushes)
            {
                Vector3 p = bush.transform.position;
                float size = Mathf.Abs(bush.transform.lossyScale.x);
                canvas.Shadow(p.x, p.y - 0.5f, sun * 2.4f, 1.53f * size, shade);
            }
            foreach (SpriteRenderer flag in scene.Flags)
            {
                Vector3 p = flag.transform.position;
                canvas.Shadow(p.x - 1f, p.y - 1.5f, sun * 3.4f, 0.22f, shade);
                canvas.Glow(p.x + 0.2f, p.y, 4.2f, 4.2f, p.x > 0f ? PurpleGlow : YellowGlow, 0.6f * k);
            }
            foreach (Grandmother granny in game.Everyone)
            {
                if (granny == null || !game.InPlay(granny) || granny.Body == null) continue;
                Vector3 p = granny.transform.position;
                float seen = granny.Body.color.a;
                canvas.Shadow(p.x, p.y - 1.9f, sun * 3.6f, 0.85f, shade * seen);
                canvas.Glow(p.x, p.y - 0.6f, 5.2f, 4.47f, Color.Lerp(Lamp, granny.Id == 1 ? PurpleGlow : YellowGlow, 0.5f), 0.6f * k);
            }
            foreach (Pickup pickup in Pickup.OnBoard)
            {
                Vector3 p = pickup.transform.position;
                canvas.Glow(p.x, p.y, 4.2f, 4.2f, PickupGlow, 0.5f * k);
            }
            foreach (Vector3 p in Throws) canvas.Glow(p.x, p.y, 4f, 4f, PickupGlow, 0.4f * k);
            for (int i = 0; i < NightProps.Lamps.Length; i++) canvas.Glow(NightProps.Lamps[i].x, NightProps.Lamps[i].y + 0.3f, 5f, 7.4f, Lamp, 1.2f * k);
            canvas.Glow(-0.45f, -1.3f, 6.6f, 6f, Lamp, 0.55f * k);
            canvas.River(NightProps.RiverX, look.Rgb(NightLook.Water));
            canvas.Draw();
        }

        /// <summary>Plain day: every material, order and colour as it was, nothing of the night drawn.</summary>
        public void RestoreOrders()
        {
            if (!on) return;
            on = false;
            if (root != null) root.SetActive(false);
            scene.Restore();
            if (canvas != null) canvas.Release();
        }

        public void ResetToDay()
        {
            Show(0f);
            RestoreOrders();
        }

        private void OnDisable() { RestoreOrders(); }

        private void OnDestroy()
        {
            if (scene != null) scene.Destroy();
            if (canvas != null) canvas.Destroy();
            if (props != null) props.Destroy();
            if (board != null) Destroy(board);
            if (ground != null) Destroy(ground);
            if (air != null) Destroy(air);
        }
    }
}
