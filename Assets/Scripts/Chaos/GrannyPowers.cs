using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Everything "temporary" about one granny: active powers and curses with their timers, the answers
    /// Grandmother asks each frame (can I move? how far do I hop? how many items do I throw?), and the
    /// on-screen cues (shield bubble, ice block, icons over her head, tinted aim arrow).
    /// Extended rules only: ChaosDirector adds one to every granny in play.
    /// </summary>
    public class GrannyPowers : MonoBehaviour
    {
        private Grandmother granny;
        private ChaosDirector director;
        private Collider2D bodyCollider;

        private readonly Dictionary<PowerKind, float> remaining = new Dictionary<PowerKind, float>();
        private readonly Dictionary<PowerKind, float> total = new Dictionary<PowerKind, float>();
        private readonly List<PowerKind> active = new List<PowerKind>();
        private readonly List<PowerKind> expiredScratch = new List<PowerKind>();

        // Her character's own power, next to whatever she picks up.
        internal readonly CharacterPower Character = new CharacterPower(GrannyCharacter.Shoshana);

        private SpriteRenderer pointerSr;
        private Color pointerBaseColor = Color.white;
        private int shieldHitsLeft;
        private float wildSign = 1f;
        private float wildFlipTimer;

        // visuals (separate root objects, never children of the granny: Grandmother relies on child order)
        private Transform fxRoot;
        private SpriteRenderer shieldSr, iceSr, magnetSr;
        // Scale for one world unit of visible art (pixel-art sprites) or 1 (procedural fallback sprites).
        private float shieldUnit = 1f, magnetUnit = 1f;
        private bool shieldArt, iceArt;
        private SpriteRenderer[] iconSrs;
        private static readonly int KindCount = System.Enum.GetValues(typeof(PowerKind)).Length;

        public IList<PowerKind> Active
        {
            get { return active; }
        }

        public bool IsFrozen { get { return Has(PowerKind.FreezeCurse); } }
        public bool IsReversed { get { return Has(PowerKind.ReverseCurse); } }
        public bool CarBusterActive { get { return Has(PowerKind.CarBuster); } }
        public bool ShieldActive { get { return Has(PowerKind.Shield); } }
        public bool MagnetActive { get { return Has(PowerKind.Magnet); } }

        public float HopMultiplier { get { return Character.Hop(PickupHop); } }

        internal void Hopped()
        {
            bool spent = Character.Ready && Character.Who == GrannyCharacter.Zelda;
            Character.Hopped(PickupHop);
            if (spent && !Character.Ready) ShowCane();
        }

        // The words come once a round. After that the small effect is enough: some powers fire every few seconds.
        private bool announced;

        private void Callout(string message)
        {
            if (announced) return;
            announced = true;
            Juice.PopText(transform.position, message, granny.Id == 1 ? TeamLabels.Purple : TeamLabels.Yellow, 32);
        }

        private void ShowCane()
        {
            Callout("ZELDA  DOUBLE HOP");
            JuiceLayer.Cue("jump", transform.position + Vector3.up * 3f, 4f);
        }

        private void ShowPair()
        {
            Callout("PNINA  DOUBLE THROW");
            Vector3 at = granny.Pointer.position;
            JuiceLayer.Cue("fan", at + Vector3.up * 2f, 3f);
            JuiceLayer.Cue("fan", at - Vector3.up * 2f, 3f);
        }

        private void ShowHelmet()
        {
            Callout("MAZAL  HELMET BLOCK");
            JuiceLayer.Cue("blast", transform.position + Vector3.up * 2f, 4f);
            Juice.Play(Sfx.ShieldPop(), 0.9f);
        }

        // Guests already receive readiness and recovery. A hidden sign during
        // knockdown is not a spent charge. Remember it until she stands up.
        private bool sawReady, wasDown, slowed;

        private void CharacterFeedback()
        {
            if (!director.InMatch)
            {
                sawReady = wasDown = announced = false;
                return;
            }
            bool down = granny.IsRecovering;
            if (wasDown && !down && granny.Character == GrannyCharacter.Tzipora)
            {
                Callout("TZIPORA  QUICK RECOVERY");
                JuiceLayer.Cue("thaw", transform.position + Vector3.up * 2f, 4f);
            }
            wasDown = down;
            if (!director.Replaying || down) return;
            bool ready = granny.ShowsPowerSign;
            if (sawReady && !ready)
            {
                if (granny.Character == GrannyCharacter.Zelda) ShowCane();
                if (granny.Character == GrannyCharacter.Pnina) ShowPair();
                if (granny.Character == GrannyCharacter.Mazal) ShowHelmet();
            }
            sawReady = ready;
        }

        internal float PickupHop
        {
            get { return Has(PowerKind.SpeedBoost) ? director.Settings.speedBoostHopMultiplier : 1f; }
        }

        public int SpreadCount
        {
            get { return Has(PowerKind.SpreadShot) ? Mathf.Max(1, director.Settings.spreadCount) : 1; }
        }

        /// <summary>How many things her next throw sends off: a fan from the pickup, or her character's pair.</summary>
        internal int ThrowCount { get { return Character.Throws(SpreadCount); } }

        internal float ThrowAngle(int n, int count)
        {
            return SpreadCount > 1 || count <= 1 ? SpreadAngleFor(n, count) : (n - (count - 1) * 0.5f) * CharacterPower.PninaSpread;
        }

        // How far her arrow is from pointing at the closest match among the other side's grannies.
        private float DegreesOffRival()
        {
            float least = 180f;
            Vector3 aim = granny.AimDirection;
            foreach (Grandmother other in director.Grannies)
                if (other.Id != granny.Id && !other.IsRecovering)
                    least = Mathf.Min(least, Vector2.Angle(aim, other.transform.position - transform.position));
            return least;
        }

        internal bool SignReady { get { return !director.Replaying && director.InMatch && Character.Ready; } }

        public float PointerSpeedFactor
        {
            get { return Has(PowerKind.WildArrowCurse) ? wildSign * director.Settings.wildArrowSpeedFactor : Character.Who == GrannyCharacter.Rosa ? Character.ArrowFactor(DegreesOffRival()) : 1f; }
        }

        /// <summary>Angle (degrees) of throw <paramref name="n"/> in a burst of <paramref name="count"/>, centred on the aim.</summary>
        public float SpreadAngleFor(int n, int count)
        {
            if (count <= 1) return 0f;
            return (n - (count - 1) * 0.5f) * director.Settings.spreadAngle;
        }

        public bool Has(PowerKind kind)
        {
            return remaining.ContainsKey(kind);
        }

        public float Remaining(PowerKind kind)
        {
            float v;
            return remaining.TryGetValue(kind, out v) ? v : 0f;
        }

        public float Fraction(PowerKind kind)
        {
            float r, tot;
            if (!remaining.TryGetValue(kind, out r) || !total.TryGetValue(kind, out tot) || tot <= 0f) return 0f;
            return Mathf.Clamp01(r / tot);
        }

        /// <summary>Throws are drawn above the night overlay, so they stay visible after dark.</summary>
        public bool ThrowsAboveNight { get { return director.Settings.dayNightEnabled; } }

        /// <summary>What becomes of her presses: nothing while frozen, the opposite way while cursed.</summary>
        internal GrannyButtons Filter(GrannyButtons keys)
        {
            if (IsFrozen) return GrannyButtons.None;
            return IsReversed ? ReversedKeys.Flip(keys) : keys;
        }

        internal void BlowUp(Car car)
        {
            director.BlowUp(car);
        }

        public int ShieldHitsLeft { get { return shieldHitsLeft; } }

        public void Init(Grandmother owner, ChaosDirector rules)
        {
            granny = owner;
            director = rules;
            bodyCollider = GetComponent<Collider2D>();
            Character.Reset(owner.Character);
            BuildVisuals();
        }

        // ------------------------------------------------------------------------------------------------
        // Granting / removing
        // ------------------------------------------------------------------------------------------------

        /// <summary>How long a pickup of this kind lasts for her. A curse is no longer for anyone.</summary>
        internal float DurationOf(PowerKind kind)
        {
            float seconds = director.Settings.PickupFor(kind).duration;
            return PowerInfo.IsCurse(kind) ? seconds : seconds * Character.PickupFactor;
        }

        public void Grant(PowerKind kind, float duration)
        {
            remaining[kind] = duration;
            total[kind] = duration;
            if (!active.Contains(kind)) active.Add(kind);

            switch (kind)
            {
                case PowerKind.Shield:
                    shieldHitsLeft = Mathf.Max(1, director.Settings.shieldHits);
                    break;
                case PowerKind.WildArrowCurse:
                    wildSign = Random.value < 0.5f ? -1f : 1f;
                    wildFlipTimer = 0.4f;
                    break;
            }
        }

        public void Remove(PowerKind kind)
        {
            if (!remaining.Remove(kind)) return;
            total.Remove(kind);
            active.Remove(kind);
        }

        public void ClearAll()
        {
            remaining.Clear();
            total.Clear();
            active.Clear();
            shieldHitsLeft = 0;
            if (granny != null) Character.Reset(granny.Character); // a round begins or ends
            sawReady = wasDown = announced = false;
            ApplyPointerTint();
        }

        // ------------------------------------------------------------------------------------------------
        // Hit absorption (shield)
        // ------------------------------------------------------------------------------------------------

        public bool TryAbsorbCarHit(Collider2D carCollider)
        {
            // The shield goes first and saves the helmet.
            bool shield = Has(PowerKind.Shield);
            if (!shield && !Character.TryHelmet()) return false;
            if (bodyCollider != null && carCollider != null)
            {
                Physics2D.IgnoreCollision(bodyCollider, carCollider, true);
                passing.Add(new PassingCar { collider = carCollider, until = Time.time + 1.2f });
            }
            if (shield) ShieldBlocked();
            else ShowHelmet();
            return true;
        }

        public bool TryAbsorbBombHit()
        {
            if (!Has(PowerKind.Shield)) return false;
            ShieldBlocked();
            return true;
        }

        // Cars the shield or the helmet let her walk through, solid for her again after a moment or when she leaves play.
        private struct PassingCar { public Collider2D collider; public float until; }
        private readonly List<PassingCar> passing = new List<PassingCar>();

        private void EndPassing(bool all)
        {
            for (int i = passing.Count - 1; i >= 0; i--)
            {
                if (!all && Time.time < passing[i].until) continue;
                if (passing[i].collider != null && bodyCollider != null)
                    Physics2D.IgnoreCollision(bodyCollider, passing[i].collider, false);
                passing.RemoveAt(i);
            }
        }

        // She left a team room's round, the rules changed or the scene is closing.
        private void OnDisable()
        {
            EndPassing(true);
            ClearAll();
            if (fxRoot != null) fxRoot.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (fxRoot != null) fxRoot.gameObject.SetActive(true);
        }

        private void ShieldBlocked()
        {
            shieldHitsLeft--;
            director.Raise(RoundEventKind.ShieldBlocked, PowerKind.Shield, 0, transform.position);
            if (shieldHitsLeft <= 0) Remove(PowerKind.Shield);
        }

        /// <summary>Called by Grandmother right after a throw. Gives powered-up throws a little kick.</summary>
        public void OnFired(int count)
        {
            if (count == 2 && SpreadCount == 1 && Character.Who == GrannyCharacter.Pnina) ShowPair();
            if (count > 0) Character.Threw(SpreadCount);
            if (!Has(PowerKind.CarBuster) && count <= 1) return;
            Transform ptr = granny.Pointer;
            Vector3 at = ptr != null ? ptr.position : transform.position;
            director.Raise(RoundEventKind.PoweredThrow,
                Has(PowerKind.CarBuster) ? PowerKind.CarBuster : PowerKind.SpreadShot, count, at);
        }

        // ------------------------------------------------------------------------------------------------
        // Online: what the host sends of her powers, and how a guest shows them
        // ------------------------------------------------------------------------------------------------

        internal void Capture(ExtendedState state, int slot)
        {
            foreach (PowerKind kind in active) state.powers[slot * ExtendedState.Powers + (int)kind] = Mathf.Max(0.004f, Fraction(kind));
            state.shieldHits[slot] = Has(PowerKind.Shield) ? shieldHitsLeft : 0;
        }

        internal void Replay(ExtendedState now, ExtendedState next, int slot, float blend)
        {
            for (int kind = 0; kind < ExtendedState.Powers; kind++)
            {
                PowerKind power = (PowerKind)kind;
                float left = now.powers[slot * ExtendedState.Powers + kind], then = next.powers[slot * ExtendedState.Powers + kind];
                if (left <= 0f)
                {
                    Remove(power);
                    continue;
                }
                if (then > 0f && then < left) left = Mathf.Lerp(left, then, blend); // it only goes up with a new pickup
                if (!active.Contains(power)) active.Add(power);
                total[power] = DurationOf(power);
                remaining[power] = left * total[power];
            }
            shieldHitsLeft = now.shieldHits[slot];
        }

        // ------------------------------------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------------------------------------

        private void Update()
        {
            if (director.Replaying)
            {
                ApplyPointerTint();
                return;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            EndPassing(false);
            if (director.InMatch && !granny.IsHeld) Character.Tick(dt);

            if (active.Count > 0)
            {
                expiredScratch.Clear();
                for (int i = 0; i < active.Count; i++)
                {
                    PowerKind k = active[i];
                    float r = remaining[k] - dt;
                    remaining[k] = r;
                    if (r <= 0f) expiredScratch.Add(k);
                }
                for (int i = 0; i < expiredScratch.Count; i++)
                {
                    Remove(expiredScratch[i]);
                    director.Raise(RoundEventKind.PowerExpired, expiredScratch[i], director.Recipient(granny), transform.position);
                }
            }

            if (Has(PowerKind.WildArrowCurse))
            {
                wildFlipTimer -= dt;
                if (wildFlipTimer <= 0f)
                {
                    wildSign = -wildSign;
                    wildFlipTimer = 0.35f + Random.value * 0.7f;
                }
            }

            ApplyPointerTint();
        }

        private float pitchTime;
        private bool wasShooting;

        // Read the existing animation flag on both peers. Leave shot timing and hitboxes alone.
        private void DrawPitch()
        {
            if (granny.animator == null || granny.Body == null) return;
            bool shooting = granny.animator.GetBool("isShooting");
            if (shooting && !wasShooting) pitchTime = Time.time;
            wasShooting = shooting;
            if (!shooting || JuiceLayer.Reduced || granny.IsRecovering) return;
            float age = Time.time - pitchTime;
            int frame = age < .05f ? 0 : age < .11f ? 1 : age < .185f ? 2 :
                age < .275f ? 3 : age < .385f ? 4 : 5;
            Sprite pose = ArtKit.Frame(granny.Id == 1 ? "purple_throw" : "yellow_throw", frame);
            if (pose != null) granny.Body.sprite = pose;
        }

        private void LateUpdate()
        {
            if (fxRoot == null) return;
            CharacterFeedback();
            Vector3 p = transform.position;
            DrawPitch();
            float time = JuiceLayer.Reduced ? 0.6f : Time.unscaledTime;

            // shield bubble
            bool shield = Has(PowerKind.Shield);
            shieldSr.enabled = shield;
            if (shield)
            {
                float pulse = 1f + 0.05f * Mathf.Sin(time * 7f);
                shieldSr.transform.position = new Vector3(p.x, p.y, 0f);
                shieldSr.transform.localScale = Vector3.one * (6.4f * shieldUnit * pulse);

                Color c;
                if (shieldArt) c = shieldHitsLeft <= 1 ? new Color(1f, 1f, 1f, 0.55f) : Color.white; // paler on the last hit
                else c = shieldHitsLeft <= 1 ? new Color(0.7f, 0.85f, 1f, 0.9f) : new Color(0.3f, 0.65f, 1f, 0.9f);

                shieldSr.color = c;
            }

            // ice block
            bool frozen = IsFrozen;
            iceSr.enabled = frozen;
            if (frozen)
            {
                iceSr.transform.position = new Vector3(p.x, p.y, 0f);
                float a = 0.55f + 0.1f * Mathf.Sin(time * 9f);
                iceSr.color = iceArt ? new Color(1f, 1f, 1f, 0.85f) : new Color(0.62f, 0.9f, 1f, a);
            }

            // magnet field
            bool mag = Has(PowerKind.Magnet);
            magnetSr.enabled = mag;
            if (mag)
            {
                float r = director.Settings.magnetRadius;
                float k = Mathf.Repeat(time * 0.9f, 1f);
                magnetSr.transform.position = new Vector3(p.x, p.y, 0f);
                magnetSr.transform.localScale = Vector3.one * (r * 2f * (1.05f - 0.25f * k) * magnetUnit);
                magnetSr.color = new Color(1f, 0.3f, 0.35f, 0.35f * k);
            }

            // Full list in the panel. Leave the space immediately above the head for team tags.
            int n = Mathf.Min(2, active.Count);
            foreach (var icon in iconSrs) icon.enabled = false;
            int shown = 0;
            foreach (PowerKind kind in Priority)
            {
                if (shown == n) break;
                if (!Has(kind)) continue;
                SpriteRenderer sr = iconSrs[(int)kind];
                sr.enabled = true;
                float y = p.y > 20f ? p.y - 5.6f : p.y + 5.6f;
                sr.transform.position = new Vector3(p.x + (2 * shown - n + 1) * 0.92f, y, 0f);
                shown++;
            }
        }

        // Stable order on guests even when a snapshot reconstructs a different grant order.
        private static readonly PowerKind[] Priority = {
            PowerKind.FreezeCurse, PowerKind.ReverseCurse, PowerKind.WildArrowCurse,
            PowerKind.Shield, PowerKind.CarBuster, PowerKind.SpreadShot, PowerKind.SpeedBoost,
            PowerKind.Magnet, PowerKind.SlowMo
        };

        private void ApplyPointerTint()
        {
            if (pointerSr == null)
            {
                Transform ptr = granny != null ? granny.Pointer : null;
                if (ptr == null) return;
                pointerSr = ptr.GetComponent<SpriteRenderer>();
                if (pointerSr == null) return;
                pointerBaseColor = pointerSr.color; // the scene's own colour, restored when no power tints it
            }
            SpriteRenderer sr = pointerSr;
            Color c = pointerBaseColor;
            if (Has(PowerKind.CarBuster)) c = new Color(1f, 0.5f, 0.2f);
            else if (Has(PowerKind.SpreadShot)) c = new Color(0.6f, 1f, 0.6f);
            else if (Has(PowerKind.WildArrowCurse)) c = new Color(1f, 0.45f, 0.95f);
            // Same angle test on the interpolated guest pose. Keep curse priority.
            bool slow = director.InMatch && granny.Character == GrannyCharacter.Rosa && !granny.IsRecovering &&
                !Has(PowerKind.WildArrowCurse) && PointerSpeedFactor < 1f;
            if (slow)
            {
                c = new Color(0.15f, 1f, 1f);
                if (!slowed && !announced)
                {
                    JuiceLayer.Cue("clock", granny.Pointer.position, 2.5f);
                    Callout("ROSA  SLOW AIM");
                }
            }
            slowed = slow;
            sr.color = c;
        }

        private void OnDestroy()
        {
            if (fxRoot != null) Destroy(fxRoot.gameObject);
        }

        // ------------------------------------------------------------------------------------------------
        // Visual construction
        // ------------------------------------------------------------------------------------------------

        private void BuildVisuals()
        {
            fxRoot = new GameObject("GrannyFx_P" + granny.Id).transform; // a scene object, gone with the scene

            Sprite shield = ArtKit.Get(ArtKit.FxShield);
            shieldArt = shield != null;
            shieldSr = MakeSr("Shield", shieldArt ? shield : ProcArt.Ring(), 9);
            shieldUnit = shieldArt ? ArtKit.ScaleFor(shield, 1f) : 1f;

            Sprite ice = ArtKit.Get(ArtKit.FxIce);
            iceArt = ice != null;
            iceSr = MakeSr("Ice", iceArt ? ice : ProcArt.Square(), 9);
            iceSr.transform.localScale = iceArt ? Vector3.one * ArtKit.ScaleFor(ice, 4.8f) : new Vector3(3.6f, 4.8f, 1f);

            Sprite ring = ArtKit.Get(ArtKit.FxShockwave);
            magnetSr = MakeSr("MagnetField", ring != null ? ring : ProcArt.Ring(), 6);
            magnetUnit = ring != null ? ArtKit.ScaleFor(ring, 1f) : 1f;

            iconSrs = new SpriteRenderer[KindCount];
            foreach (PowerKind k in System.Enum.GetValues(typeof(PowerKind)))
            {
                Sprite art = ArtKit.PickupIcon(k);
                SpriteRenderer sr = MakeSr("Icon_" + k, art != null ? art : ProcArt.Icon(k, 1.5f), 12);
                if (art != null) sr.transform.localScale = Vector3.one * 0.5f; // badge at half size: ~1.4 units
                iconSrs[(int)k] = sr;
            }
        }

        private SpriteRenderer MakeSr(string name, Sprite sprite, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(fxRoot, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.enabled = false;
            return sr;
        }
    }
}
