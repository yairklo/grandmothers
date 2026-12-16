using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// A power-up lying on the road. No physics: ChaosDirector checks grab distance, so no scene or prefab changes are
    /// needed. Visuals use the restyled pixel art (pickup_base + the power's badge from pickups_sheet + a corner
    /// sparkle); if any of those sprites is missing the old procedural disc/ring/icon is used instead.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public PowerKind Kind { get; private set; }
        public byte Id { get; private set; } // tells the pickups in online snapshots apart
        public float Age { get; private set; }
        public float Lifetime { get; private set; }
        public float TimeLeft { get { return Lifetime - Age; } }

        /// <summary>Every pickup lying around, on the host and on guests.</summary>
        internal static readonly List<Pickup> OnBoard = new List<Pickup>();

        private Transform visual;
        private SpriteRenderer glow, disc, ring, icon, sparkle;
        private bool pixelArt;
        private float phase;
        private GameController board;
        private SpriteRenderer leader, anchor;
        private float offset;

        public static Pickup Spawn(PowerKind kind, Vector3 position, float lifetime, byte id, GameController game)
        {
            GameObject go = new GameObject("Pickup_" + kind);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            Pickup p = go.AddComponent<Pickup>();
            p.Id = id;
            p.board = game;
            p.Init(kind, lifetime);
            return p;
        }

        private void OnEnable() { OnBoard.Add(this); }

        private void OnDisable() { OnBoard.Remove(this); }

        private void Init(PowerKind kind, float lifetime)
        {
            Kind = kind;
            Lifetime = lifetime;
            phase = Random.value * 6.28f;
            Color c = ProcArt.PowerColor(kind);

            visual = new GameObject("visual").transform;
            visual.SetParent(transform, false);

            Sprite baseSprite = ArtKit.Get(ArtKit.PickupBase);
            Sprite iconSprite = ArtKit.PickupIcon(kind);
            pixelArt = baseSprite != null && iconSprite != null;
            if (pixelArt)
            {
                // Integer-ish scales keep the pixels crisp: base 1.6x (about 3.8 world units), badge at its native 1x.
                disc = Make("base", baseSprite, 9);
                disc.transform.localScale = Vector3.one * 1.6f;
                icon = Make("icon", iconSprite, 11);
                Sprite sp = ArtKit.Get(ArtKit.SparkleSmall);
                if (sp != null)
                {
                    sparkle = Make("sparkle", sp, 12);
                    sparkle.transform.localPosition = new Vector3(1.5f, 1.5f, 0f);
                }
                return;
            }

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

        // An online guest's copy. It ages by itself, to smooth the countdown between snapshots.
        internal void Follow(Vector3 position, float age)
        {
            transform.position = position;
            if (Mathf.Abs(Age - age) > 0.25f) Age = age;
        }

        // Move only the artwork when a car passes underneath. The leader always
        // points to the true pickup coordinate, including during magnet pulls.
        private void LateUpdate()
        {
            Vector3 ground = transform.position;
            bool covered = false;
            foreach (Car car in board.Traffic)
            {
                if (car == null || !car.isActiveAndEnabled || car.IsExploded) continue;
                Vector3 delta = car.transform.position - ground;
                if (Mathf.Abs(delta.x) < 3.3f && Mathf.Abs(delta.y) < 5.8f)
                {
                    covered = true;
                    break;
                }
            }
            float target = covered ? (ground.x > 0 ? -4.1f : 4.1f) : 0f;
            offset = JuiceLayer.Reduced ? target : Mathf.MoveTowards(offset, target, Time.unscaledDeltaTime * 32f);
            Vector3 v = visual.localPosition;
            v.x = offset;
            visual.localPosition = v;
            if (leader == null && offset == 0) return;
            if (leader == null)
            {
                leader = Make("Leader", ProcArt.Square(), 8);
                anchor = Make("Ground point", ProcArt.Square(), 9);
                leader.transform.SetParent(transform, false);
                anchor.transform.SetParent(transform, false);
                leader.color = new Color(1, 1, 1, .75f);
                anchor.color = Color.black;
                anchor.transform.localScale = new Vector3(.45f,.45f,1);
            }
            leader.enabled = anchor.enabled = Mathf.Abs(offset) > 1.6f;
            leader.transform.localPosition = v * .5f;
            leader.transform.localScale = new Vector3(Mathf.Abs(offset), .12f, 1);
        }

        private void Update()
        {
            Age += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool reduced = JuiceLayer.Reduced;
            float t = reduced ? 0f : Age + phase;

            // pop-in with a little overshoot
            float pop = reduced ? 1f : Mathf.Clamp01(Age / 0.35f);
            float scale = pop < 1f ? 1f + 0.35f * Mathf.Sin(pop * Mathf.PI) * (1f - pop) - (1f - pop) * 0.6f : 1f;
            visual.localScale = Vector3.one * Mathf.Max(0.05f, scale);
            visual.localPosition = new Vector3(0f, 0.35f * Mathf.Sin(t * 3f), 0f);

            if (glow != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4f);
                Color gc = glow.color;
                gc.a = 0.35f + 0.3f * pulse;
                glow.color = gc;
            }
            if (sparkle != null)
            {
                sparkle.enabled = !reduced && TimeLeft > 3f;
                sparkle.color = new Color(1f, 1f, 1f, 0.5f + 0.3f * Mathf.Sin(t * 3f));
            }

            // Keep the silhouette readable until actual expiry. Never hide a live pickup.
            float fade = Mathf.Clamp01(TimeLeft / 3f);
            icon.color = new Color(1f, 1f, 1f, 0.65f + 0.35f * fade);
            if (pixelArt) disc.color = Color.Lerp(new Color(1f, 0.65f, 0.35f), Color.white, fade);
        }
    }
}
