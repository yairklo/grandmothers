using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// A power-up lying on the road. No physics: ChaosDirector checks grab distance, so no scene or prefab changes are
    /// needed. Visuals are built from procedural sprites.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public static readonly List<Pickup> All = new List<Pickup>();

        public PowerKind Kind { get; private set; }
        public float Age { get; private set; }
        public float Lifetime { get; private set; }
        public float TimeLeft { get { return Lifetime - Age; } }

        private Transform visual;
        private SpriteRenderer glow, disc, ring, icon;
        private float phase;

        public static Pickup Spawn(PowerKind kind, Vector3 position, float lifetime)
        {
            GameObject go = new GameObject("Pickup_" + kind);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            Pickup p = go.AddComponent<Pickup>();
            p.Init(kind, lifetime);
            return p;
        }

        private void Init(PowerKind kind, float lifetime)
        {
            Kind = kind;
            Lifetime = lifetime;
            phase = Random.value * 6.28f;
            Color c = ProcArt.PowerColor(kind);

            visual = new GameObject("visual").transform;
            visual.SetParent(transform, false);

            glow = Make("glow", ProcArt.SoftCircle(), 8);
            glow.color = new Color(c.r, c.g, c.b, 0.6f);
            glow.transform.localScale = Vector3.one * 7f;

            disc = Make("disc", ProcArt.Disc(), 9);
            disc.color = new Color(0.09f, 0.07f, 0.16f, 0.92f);
            disc.transform.localScale = Vector3.one * 3.7f;

            ring = Make("ring", ProcArt.Ring(), 10);
            ring.color = c;
            ring.transform.localScale = Vector3.one * 4.1f;

            icon = Make("icon", ProcArt.Icon(kind, 2.7f), 11);
        }

        private SpriteRenderer Make(string name, Sprite sprite, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(visual, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void OnEnable()
        {
            All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        private void Update()
        {
            Age += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float t = Time.unscaledTime + phase;

            // pop-in with a little overshoot
            float pop = Mathf.Clamp01(Age / 0.35f);
            float scale = pop < 1f ? 1f + 0.35f * Mathf.Sin(pop * Mathf.PI) * (1f - pop) - (1f - pop) * 0.6f : 1f;
            visual.localScale = Vector3.one * Mathf.Max(0.05f, scale);
            visual.localPosition = new Vector3(0f, 0.35f * Mathf.Sin(t * 3f), 0f);

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4f);
            Color gc = glow.color;
            gc.a = 0.35f + 0.3f * pulse;
            glow.color = gc;

            // blink in the last 3 seconds so players know it is about to vanish
            bool vanishing = TimeLeft < 3f;
            bool shown = !vanishing || Mathf.Sin(Age * (TimeLeft < 1.2f ? 30f : 16f)) > -0.3f;
            visual.gameObject.SetActive(shown);
        }
    }
}
