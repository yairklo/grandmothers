using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Static facade for game-feel: explosions, sparkles, screen shake, hit-stop, floating text and one-shot sfx.
    /// All calls are safe no-ops when no JuiceLayer exists (Classic rules, or pickups switched off).
    /// </summary>
    public static class Juice
    {
        public static void Explosion(Vector3 pos, Color tint, float size)
        {
            if (JuiceLayer.Instance != null) JuiceLayer.Instance.SpawnExplosion(pos, tint, size);
        }

        public static void Sparkles(Vector3 pos, Color color, int count, float speed)
        {
            if (JuiceLayer.Instance != null) JuiceLayer.Instance.SpawnSparkles(pos, color, count, speed);
        }

        public static void Ring(Vector3 pos, Color color, float from, float to, float seconds)
        {
            if (JuiceLayer.Instance != null) JuiceLayer.Instance.SpawnRing(pos, color, from, to, seconds);
        }

        public static void PopText(Vector3 world, string text, Color color, int size)
        {
            if (JuiceLayer.Instance != null) JuiceLayer.Instance.AddText(world, text, color, size);
        }

        public static void Shake(float amount)
        {
            if (JuiceLayer.Instance != null) JuiceLayer.Instance.AddShake(amount);
        }

        public static void HitStop(float seconds)
        {
            if (JuiceLayer.Instance != null) JuiceLayer.Instance.StartHitStop(seconds);
        }

        public static void Play(AudioClip clip, float volume)
        {
            if (JuiceLayer.Instance != null) JuiceLayer.Instance.PlayClip(clip, volume);
        }

        public static bool HitStopActive
        {
            get { return JuiceLayer.Instance != null && JuiceLayer.Instance.IsHitStopping; }
        }
    }

    /// <summary>Owns the pooled particle sprites, the camera shake and the floating-text overlay.</summary>
    public class JuiceLayer : MonoBehaviour
    {
        public static JuiceLayer Instance { get; private set; }

        private class Fx
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float life, maxLife, rot, drag, grow0, grow1, gravity;
            public float unit; // scale per world unit of visible art (1 for procedural sprites)
            public Color c0, c1;
            public bool useUnscaled, ambient;
            public float aspect;
            public string clip;
        }

        private class FloatText
        {
            public Vector3 world;
            public string text;
            public Color color;
            public int size;
            public float age, life;
        }

        private readonly List<Fx> live = new List<Fx>();
        private readonly Stack<Fx> pool = new Stack<Fx>();
        private readonly List<FloatText> texts = new List<FloatText>();
        private AudioSource audioSrc;
        private Camera cam;
        private Vector3 camBase;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int Granny_ReducedMotion();
#endif
        private ChaosDirector director;
        private struct Footstep
        {
            public Vector3 position;
            public bool recovering;
            public int frame;
        }
        private readonly Dictionary<Grandmother, Footstep> previous = new Dictionary<Grandmother, Footstep>();
        private readonly WorldSnapshot hit = new WorldSnapshot();
        private bool reduced;
        internal static bool Reduced => Instance != null && Instance.reduced;

        internal static void Cue(string clip, Vector3 position, float width, Vector3? destination = null)
        {
            if (Instance == null || Reduced) return;
            Sprite first = ArtKit.Frame(clip, 0);
            if (first == null) return;
            Fx f = Instance.Make(first, position, 21);
            f.clip = clip;
            f.grow0 = f.grow1 = width / first.bounds.size.x;
            f.life = f.maxLife = 0.24f;
            if (destination.HasValue)
            {
                Vector3 path = destination.Value - position;
                f.t.position = position + path * 0.15f;
                f.vel = path * (0.7f / f.life);
                f.t.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(path.y, path.x) * Mathf.Rad2Deg);
            }
            f.useUnscaled = true;
        }

        private float shake;
        private float hitStopUntil;
        private float volume = 0.8f;
        private float shakeScale = 1f;
        private Transform root;

        public bool IsHitStopping
        {
            get { return Time.unscaledTime < hitStopUntil; }
        }

        public void Configure(float sfxVolume, float shakeMultiplier)
        {
            volume = sfxVolume;
            shakeScale = shakeMultiplier;
        }

        private void Awake()
        {
            Instance = this;
            director = GetComponent<ChaosDirector>();
            root = new GameObject("FX").transform;
            root.SetParent(transform, false);
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.spatialBlend = 0f;
            cam = Camera.main;
            if (cam != null) camBase = cam.transform.position;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (cam != null) cam.transform.position = camBase; // in the middle of a shake
        }

        // ------------------------------------------------------------------------------------------------
        // Public spawners
        // ------------------------------------------------------------------------------------------------

        public void PlayClip(AudioClip clip, float vol)
        {
            if (clip != null && audioSrc != null) audioSrc.PlayOneShot(clip, Mathf.Clamp01(vol * volume));
        }

        public void AddShake(float amount)
        {
            shake = Mathf.Min(1.4f, shake + amount * shakeScale);
        }

        public void StartHitStop(float seconds)
        {
            if (seconds > 0f) hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);
        }

        public void AddText(Vector3 world, string text, Color color, int size)
        {
            FloatText f = new FloatText();
            f.world = world;
            f.text = text;
            f.color = color;
            f.size = size;
            f.life = 1.4f;
            if (texts.Count >= 2) texts.RemoveAt(0);
            texts.Add(f);
        }

        public void SpawnRing(Vector3 pos, Color color, float from, float to, float seconds)
        {
            Fx f = MakeArt(ArtKit.FxShockwave, ProcArt.Ring(), pos, 20);
            f.life = f.maxLife = seconds;
            f.grow0 = from;
            f.grow1 = to;
            f.c0 = color;
            f.c1 = new Color(color.r, color.g, color.b, 0f);
        }

        public void SpawnSparkles(Vector3 pos, Color color, int count, float speed)
        {
            // Gentle arrivals gather at the badge. Strong bursts fan out and lift on collection.
            // Reuse the existing random draws so the gameplay random stream is unchanged.
            // These two profiles are supplied by ChaosSync.Play.
            bool arrival = count == 8 && speed == 10f;
            bool collection = count == 16 && speed == 20f;
            for (int i = 0; i < count; i++)
            {
                Fx f = MakeArt(ArtKit.SparkleSmall, ProcArt.Square(), pos, 21);
                bool art = f.unit != 1f;
                float a = Random.value * Mathf.PI * 2f;
                float sp = speed * (0.4f + Random.value * 0.9f);
                f.vel = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * sp;
                f.life = f.maxLife = 0.45f + Random.value * 0.4f;
                if (!reduced && arrival)
                {
                    Vector3 offset = f.vel * 0.32f;
                    f.t.position += offset;
                    f.vel = -offset / f.life;
                }
                else
                {
                    f.drag = 2.5f;
                    if (!reduced && collection)
                    {
                        f.vel.y += 8f;
                        f.gravity = 18f;
                    }
                }
                f.rot = art ? 0f : (Random.value - 0.5f) * 720f; // pixel-art sparkles stay upright
                f.grow0 = art ? 1f + Random.value * 0.6f : 0.5f + Random.value * 0.5f;
                f.grow1 = art ? 0.4f : 0.1f;
                f.c0 = Color.Lerp(color, Color.white, Random.value * 0.6f);
                f.c1 = new Color(color.r, color.g, color.b, 0f);
            }
        }

        public void SpawnExplosion(Vector3 pos, Color carTint, float size)
        {
            pos.z = 0f;
            // 1. white-hot flash
            Fx flash = MakeArt(ArtKit.FxLantern, ProcArt.SoftCircle(), pos, 23);
            flash.life = flash.maxLife = 0.22f;
            flash.grow0 = 6f * size;
            flash.grow1 = 8f * size;
            flash.c0 = new Color(1f, 0.97f, 0.8f, reduced ? 0f : 0.35f);
            flash.c1 = new Color(1f, 0.6f, 0.2f, 0f);

            // 2. shockwave
            SpawnRing(pos, new Color(1f, 0.85f, 0.5f, 0.9f), 2f * size, 20f * size, 0.45f);

            // 3. fireballs: one big pixel-art blast plus small ones (procedural blobs if the art is missing)
            Fx blast = MakeArt(ArtKit.FxExplosion, null, pos, 22);
            if (blast != null)
            {
                blast.life = blast.maxLife = 0.6f;
                blast.grow0 = 4f * size;
                blast.grow1 = 9f * size;
                blast.c0 = Color.white;
                blast.c1 = new Color(1f, 1f, 1f, 0f);
            }
            for (int i = 0; i < (blast != null ? 3 : 7); i++)
            {
                Fx f = blast != null
                    ? MakeArt(ArtKit.FxExplosion, ProcArt.SoftCircle(), pos + (Vector3)(Random.insideUnitCircle * 2.5f * size), 22)
                    : Make(ProcArt.SoftCircle(), pos + (Vector3)(Random.insideUnitCircle * 1.5f * size), 22);
                f.vel = (Vector3)(Random.insideUnitCircle * 9f * size);
                f.life = f.maxLife = 0.45f + Random.value * 0.3f;
                f.drag = 3f;
                f.grow0 = 3f * size;
                f.grow1 = (5f + Random.value * 4f) * size;
                if (blast != null)
                {
                    f.grow0 = 1.5f * size;
                    f.grow1 = (3f + Random.value * 2f) * size;
                    f.c0 = Color.white;
                    f.c1 = new Color(1f, 1f, 1f, 0f);
                }
                else
                {
                    f.c0 = new Color(1f, 0.75f + Random.value * 0.2f, 0.15f, 0.95f);
                    f.c1 = new Color(0.9f, 0.15f, 0.05f, 0f);
                }
            }

            // 4. debris: car-coloured and dark chunks
            for (int i = 0; i < 18; i++)
            {
                Fx f = Make(ProcArt.Square(), pos, 22);
                float a = Random.value * Mathf.PI * 2f;
                float sp = (14f + Random.value * 26f) * size;
                f.vel = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * sp;
                f.life = f.maxLife = 0.7f + Random.value * 0.6f;
                f.drag = 1.8f;
                f.rot = 0f; // square chunks stay axis-aligned, like pixels
                f.grow0 = (0.5f + Random.value * 1.1f) * size;
                f.grow1 = 0.2f;
                Color baseC = i % 3 == 0 ? new Color(0.12f, 0.1f, 0.1f) : (i % 3 == 1 ? carTint : new Color(1f, 0.55f, 0.1f));
                f.c0 = baseC;
                f.c1 = new Color(baseC.r, baseC.g, baseC.b, 0f);
            }

            // 5. smoke
            for (int i = 0; i < 6; i++)
            {
                Fx f = MakeArt(ArtKit.FxLantern, ProcArt.SoftCircle(), pos + (Vector3)(Random.insideUnitCircle * 2f * size), 19);
                f.vel = new Vector3((Random.value - 0.5f) * 3f, 2f + Random.value * 4f, 0f);
                f.life = f.maxLife = 1.1f + Random.value * 0.8f;
                f.drag = 0.8f;
                f.grow0 = 2f * size;
                f.grow1 = (6f + Random.value * 3f) * size;
                f.c0 = new Color(0.25f, 0.23f, 0.25f, 0.65f);
                f.c1 = new Color(0.25f, 0.23f, 0.25f, 0f);
            }

            AddShake(0.75f * Mathf.Min(1.5f, size));
        }

        // ------------------------------------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------------------------------------

        // Effect using a restyled sprite (sized in world units of visible art) or, if it is missing, the fallback
        // sprite (sized as before). Returns null only when both are null.
        private Fx MakeArt(string artName, Sprite fallback, Vector3 pos, int order)
        {
            Sprite art = ArtKit.Get(artName);
            if (art == null) return fallback != null ? Make(fallback, pos, order) : null;
            Fx f = Make(art, pos, order);
            f.unit = ArtKit.ScaleFor(art, 1f);
            if (f.unit == 1f) f.unit = 1.0001f; // marks "art" for callers that branch on it
            return f;
        }

        private Fx Make(Sprite sprite, Vector3 pos, int order)
        {
            Fx f = pool.Count > 0 ? pool.Pop() : null;
            if (f == null)
            {
                f = new Fx();
                GameObject go = new GameObject("fx");
                go.transform.SetParent(root, false);
                f.t = go.transform;
                f.sr = go.AddComponent<SpriteRenderer>();
            }
            // A late spawn must not draw a frame with the previous pool user's scale and tint.
            f.sr.color = Color.clear;
            f.t.gameObject.SetActive(true);
            f.t.position = new Vector3(pos.x, pos.y, 0f);
            f.t.rotation = Quaternion.identity;
            f.sr.sprite = sprite;
            f.sr.sortingOrder = order;
            f.vel = Vector3.zero;
            f.rot = 0f;
            f.drag = 0f;
            f.gravity = 0f;
            f.grow0 = f.grow1 = 1f;
            f.unit = 1f;
            f.c0 = f.c1 = Color.white;
            f.clip = null;
            f.useUnscaled = f.ambient = false;
            f.aspect = 1f;
            live.Add(f);
            return f;
        }

        private void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            reduced = Granny_ReducedMotion() != 0;
#endif
            float dtScaled = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Fx f = live[i];
                float dt = f.useUnscaled ? Time.unscaledDeltaTime : dtScaled;
                f.life -= dt;
                if (f.life <= 0f || (f.ambient && (reduced || !director.InMatch)))
                {
                    f.t.gameObject.SetActive(false);
                    pool.Push(f);
                    live.RemoveAt(i);
                    continue;
                }
                float k = 1f - f.life / f.maxLife;
                if (f.clip != null) f.sr.sprite = ArtKit.Frame(f.clip, (int)(k * 4));
                f.vel.y -= f.gravity * dt;
                f.t.position += f.vel * dt;
                if (f.drag > 0f) f.vel *= Mathf.Max(0f, 1f - f.drag * dt);
                if (f.rot != 0f) f.t.Rotate(0f, 0f, f.rot * dt);
                float s = Mathf.Lerp(f.grow0, f.grow1, k) * f.unit;
                f.t.localScale = new Vector3(s * f.aspect, s, 1f);
                Color tint = Color.Lerp(f.c0, f.c1, k);
                if (f.ambient) tint.a *= Mathf.Sin(k * Mathf.PI);
                if (reduced) tint.a *= 0.32f;
                f.sr.color = tint;
            }

            for (int i = texts.Count - 1; i >= 0; i--)
            {
                texts[i].age += Time.unscaledDeltaTime;
                if (texts[i].age >= texts[i].life) texts.RemoveAt(i);
            }
        }

        // Read the last rendered position before a recovery teleport. Guest playback does
        // not retain bombHit on the granny, so never infer the cause on a remote client.
        private void ObserveHops()
        {
            if (reduced || director == null || director.Replaying || !director.InMatch)
            {
                previous.Clear();
                return;
            }
            foreach (Grandmother granny in director.Grannies)
            {
                if (granny == null || !granny.Ready || granny.IsHeld) continue;
                Vector3 pos = granny.transform.position;
                if (previous.TryGetValue(granny, out Footstep last) && last.frame == Time.frameCount - 1 && !last.recovering)
                {
                    if (granny.IsRecovering)
                    {
                        // Capture only on the recovery edge, into a private reusable buffer.
                        granny.Capture(hit, 0);
                        Impact(last.position, hit.players[0].bombHit);
                    }
                    else
                    {
                        Vector3 step = pos - last.position;
                        if (step.sqrMagnitude > 0.5f && step.magnitude <= granny.StepDistance + 0.01f)
                            KickDust(last.position, step.normalized);
                    }
                }
                previous[granny] = new Footstep { position = pos, recovering = granny.IsRecovering, frame = Time.frameCount };
            }
        }

        private void Impact(Vector3 at, bool thrown)
        {
            // Short amber skid chips versus a cool spray of tumbling stars. Nothing
            // follows the player back to the island or changes the camera or clock.
            for (int i = 0; i < 7; i++)
            {
                Fx f = thrown ? MakeArt(ArtKit.SparkleSmall, ProcArt.Square(), at, 21)
                              : Make(ProcArt.Square(), at, 21);
                float side = i - 3;
                f.vel = new Vector3(side * (thrown ? 2.4f : 3.8f), 5f + i * 5 % 7, 0f);
                f.gravity = thrown ? 31f : 46f;
                f.drag = 1.3f;
                f.life = f.maxLife = 0.32f + (i % 3) * 0.07f;
                f.grow0 = thrown ? 1.35f : 0.68f;
                f.grow1 = 0.14f;
                f.c0 = i % 3 == 0 ? Color.white : thrown ? new Color32(145, 229, 255, 255) : new Color32(255, 180, 53, 255);
                f.c1 = new Color(f.c0.r, f.c0.g, f.c0.b, 0f);
            }
        }

        private void KickDust(Vector3 at, Vector3 step)
        {
            // Only on the two inner grass verges. Leave a little soil behind a hop.
            if (Mathf.Abs(Mathf.Abs(at.x) - 30.5f) > 1.6f) return;
            for (int i = -1; i <= 1; i += 2)
            {
                Fx f = Make(ProcArt.Square(), at + Vector3.down * 1.8f, 2);
                f.vel = -step * 3f + new Vector3(i * 1.5f, 2f, 0f);
                f.life = f.maxLife = 0.29f;
                f.grow0 = 0.38f;
                f.grow1 = 0.1f;
                f.c0 = new Color32(235, 205, 133, 165);
                f.c1 = new Color32(203, 167, 111, 0);
            }
        }

        private float nextDrift;
        private int ripple;

        // Keep short, stepped highlights outside the bridge deck. Use the existing pool,
        // including at midday when the lighting meshes are intentionally switched off.
        private void Drift()
        {
            if (Time.time < nextDrift) return;
            nextDrift = Time.time + 0.38f;
            int i = ripple++ % 120;
            float x = NightProps.RiverX + (i * 7 % 11 - 5) * 0.51f;
            float y = i % 2 == 0 ? 6f + i * 7 % 20 : -6.5f - i * 3 % 18;
            Fx water = Make(ProcArt.Square(), new Vector3(x, y, 0f), 2);
            water.ambient = true;
            water.vel = Vector3.down * 1.4f;
            water.aspect = 4f + i % 4;
            water.life = water.maxLife = 1.65f;
            water.grow0 = water.grow1 = 0.15f;
            water.c0 = water.c1 = new Color32(155, 226, 248, 135);

            // Two sparse drifts of pollen along the outer grass, away from the flags.
            if (i % 3 != 0) return;
            float side = i % 2 == 0 ? -1f : 1f;
            Fx pollen = Make(ProcArt.Square(), new Vector3(side * 44f, i * 7 % 41 - 20f, 0f), 2);
            pollen.ambient = true;
            pollen.vel = new Vector3(side * 0.6f, 1.2f, 0f);
            pollen.life = pollen.maxLife = 2.1f;
            pollen.grow0 = 0.32f;
            pollen.grow1 = 0.18f;
            pollen.c0 = pollen.c1 = new Color32(255, 244, 166, 190);
        }

        private void LateUpdate()
        {
            ObserveHops();
            if (!reduced && director != null && director.InMatch) Drift();
            if (cam == null) { cam = Camera.main; if (cam == null) return; camBase = cam.transform.position; }
            if (shake > 0.001f)
            {
                float m = shake * shake * 2.2f;
                Vector2 o = Random.insideUnitCircle * (reduced ? 0f : m * 0.55f);
                cam.transform.position = camBase + new Vector3(o.x, o.y, 0f);
                shake = Mathf.Max(0f, shake - Time.unscaledDeltaTime * 2.4f);
            }
            else
            {
                cam.transform.position = camBase;
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || texts.Count == 0 || cam == null) return;
            Matrix4x4 old = GuiKit.Begin();
            for (int i = 0; i < texts.Count; i++)
            {
                FloatText f = texts[i];
                float k = f.age / f.life;
                Vector2 p = GuiKit.WorldToGui(cam, f.world);
                p.x = Mathf.Clamp(p.x, 300f, GuiKit.VirtualWidth - 300f);
                p.y = 100f + 50f * i;
                float pop = k < 0.12f ? Mathf.Lerp(0.4f, 1.25f, k / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((k - 0.12f) / 0.15f));
                Color c = f.color;
                c.a = k > 0.65f ? 1f - (k - 0.65f) / 0.35f : 1f;
                int size = Mathf.RoundToInt(f.size * (reduced ? 1f : pop));
                GuiKit.Text(new Rect(p.x - 400f, p.y - size, 800f, size * 2f), f.text, size, c, TextAnchor.MiddleCenter);
            }
            GuiKit.End(old);
        }
    }
}
