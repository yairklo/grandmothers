using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    // The online side of the Extended rules. The host adds its round to every
    // snapshot (Capture). A guest only shows it (Replay): its director decides
    // nothing and never touches Time.timeScale.
    public partial class ChaosDirector
    {
        private readonly RoundEventLog events = new RoundEventLog(); // only ever sent by a host
        private byte nextPickupId;
        private bool replaying;

        /// <summary>A guest's director: what it shows comes from the host.</summary>
        internal bool Replaying { get { return replaying; } }

        // ---- What happens at one moment: on every screen and in every mode the same --------------------

        internal void Raise(RoundEventKind kind, PowerKind power, int detail, Vector3 at)
        {
            var item = new RoundEvent {
                kind = kind, power = (byte)power, detail = (byte)detail,
                position = new WorldSnapshot.Point(at.x, at.y), time = Time.unscaledTime
            };
            events.Add(item);
            Play(item);
        }

        internal int Recipient(Grandmother granny) => 1 + System.Array.IndexOf(game.Everyone, granny);

        private static readonly string[] PowerClips = {
            "buster", "guard", "fan", "jump", "pull", "clock", "thaw", "wild", "flip"
        };

        private void Announce(RoundEvent item, PowerKind kind, string state)
        {
            int slot = (item.detail & 15) - 1;
            if (slot < 0 || slot >= game.Everyone.Length) return;
            string who = game.TeamSlots == null ? (slot == 0 ? "PURPLE" : "YELLOW") : TeamRoster.Name(slot);
            if (game.TeamSlots != null && game.Everyone[slot] == game.LocalTeammate) who = "YOU";
            Vector3 at = game.Everyone[slot].transform.position;
            bool ending = item.kind == RoundEventKind.PowerExpired;
            if (!ending && PowerInfo.IsCurse(kind))
                JuiceLayer.Cue("transfer", new Vector3(item.position.x, item.position.y, 0), 3.2f, at);
            JuiceLayer.Cue(ending ? "expire" : (item.detail & 16) != 0 ? "renew" : "start", at, 5f);
            if (!ending) JuiceLayer.Cue(PowerClips[(int)kind], at + Vector3.up * 2f, 3f);
            if (!ending && !PowerInfo.IsCurse(kind) && game.Everyone[slot].Character == GrannyCharacter.Shoshana)
            {
                state += " +50% TIME";
                JuiceLayer.Cue("clock", at + Vector3.up * 5f, 3.5f);
            }
            Juice.PopText(at, who + " " + PowerInfo.Title(kind) + state,
                slot % 2 == 0 ? TeamLabels.Purple : TeamLabels.Yellow, 32);
        }

        internal void Play(RoundEvent item)
        {
            PowerKind kind = (PowerKind)item.power;
            Vector3 at = new Vector3(item.position.x, item.position.y, 0f);
            Color col = ProcArt.PowerColor(kind);
            switch (item.kind)
            {
                case RoundEventKind.PickupAppeared:
                    Juice.Ring(at, new Color(col.r, col.g, col.b, 0.8f), 1f, 6f, 0.4f);
                    Juice.Sparkles(at, col, 8, 10f);
                    break;
                case RoundEventKind.PickupFaded:
                    Juice.Sparkles(at, new Color(0.7f, 0.7f, 0.75f), 6, 6f);
                    break;
                case RoundEventKind.PickupCollected:
                    Announce(item, kind, (item.detail & 16) != 0 ? " REFRESHED" : "");
                    bool curse = PowerInfo.IsCurse(kind);
                    Juice.Ring(at, new Color(col.r, col.g, col.b, 0.9f), 1.5f, 9f, 0.4f);
                    Juice.Sparkles(at, col, 16, 20f);
                    Juice.Shake(curse ? 0.3f : 0.15f);
                    Juice.Play(curse ? Sfx.Curse() : Sfx.Pickup(), 0.9f);
                    break;
                case RoundEventKind.CurseLanded:
                    Juice.Ring(at, new Color(1f, 0.3f, 0.3f, 0.8f), 2f, 12f, 0.5f);
                    Grandmother[] everyone = game.Everyone;
                    if (item.detail >= everyone.Length) break;
                    if (kind == PowerKind.FreezeCurse) everyone[item.detail].PlayFrozen();
                    if (kind == PowerKind.ReverseCurse) everyone[item.detail].PlayConfused();
                    break;
                case RoundEventKind.ShieldBlocked:
                    JuiceLayer.Cue("guard", at, 6.4f);
                    Juice.Ring(at, new Color(0.5f, 0.8f, 1f, 0.95f), 4f, 11f, 0.35f);
                    Juice.Sparkles(at, new Color(0.5f, 0.8f, 1f), 12, 16f);
                    Juice.Play(Sfx.ShieldPop(), 0.9f);
                    Juice.Shake(0.3f);
                    break;
                case RoundEventKind.PowerExpired:
                    Announce(item, kind, " ENDED");
                    Juice.Play(Sfx.Expire(), 0.5f);
                    break;
                case RoundEventKind.PoweredThrow:
                    JuiceLayer.Cue(PowerClips[(int)kind], at, 3.4f);
                    Juice.Sparkles(at, kind == PowerKind.CarBuster ? new Color(1f, 0.55f, 0.1f) : new Color(0.4f, 0.95f, 0.4f),
                        item.detail > 1 ? 10 : 6, 12f);
                    if (item.detail > 1) Juice.Shake(0.12f);
                    break;
                case RoundEventKind.CarExploded:
                    JuiceLayer.Cue("blast", at, 5f);
                    Juice.Explosion(at, CarColor(GameController.CarsTypes[item.detail]), game.Cars[0].transform.localScale.x);
                    Juice.Play(s.explosionClip != null ? s.explosionClip : Sfx.Explosion(), 1f);
                    break;
            }
        }

        // ---- Host --------------------------------------------------------------------------------------

        internal void Capture(WorldSnapshot frame)
        {
            var state = frame.extended = new ExtendedState();
            if (dayNight != null) state.dayPosition = dayNight.Position;
            for (int lane = 0; lane < WorldSnapshot.Lanes; lane++)
                if (game.Cars[lane].IsExploded) state.exploded |= 1 << lane;
            foreach (Car car in extras)
            {
                var extra = new ExtendedState.ExtraCar {
                    lane = car.GetId(), active = car.gameObject.activeSelf, exploded = car.IsExploded
                };
                if (extra.active) extra.car = car.Capture();
                state.extraCars.Add(extra);
            }
            foreach (Pickup p in pickups)
            {
                Vector3 at = p.transform.position;
                state.pickups.Add(new ExtendedState.Pickup {
                    id = p.Id, power = (byte)p.Kind, position = new WorldSnapshot.Point(at.x, at.y), age = p.Age / p.Lifetime
                });
            }
            Grandmother[] everyone = game.Everyone;
            for (int slot = 0; slot < everyone.Length; slot++)
                if ((frame.mask & (1 << slot)) != 0 && everyone[slot].Powers != null) everyone[slot].Powers.Capture(state, slot);
            events.CopyTo(state);
        }

        // ---- Guest -------------------------------------------------------------------------------------

        // After the grannies and the ten lanes' cars. Two snapshots and how far playback is between them.
        internal void Replay(WorldSnapshot a, WorldSnapshot b, float blend)
        {
            ExtendedState now = a.extended, next = b.extended;
            inMatch = a.phase == MatchPhase.Play;
            if (dayNight != null) dayNight.Show(ExtendedState.DayBetween(now.dayPosition, next.dayPosition, blend));

            // The same cars in the same order as the host's, so that game.Traffic is right too.
            while (extras.Count < now.extraCars.Count)
                extras.Add(game.SpawnExtraCar(now.extraCars[extras.Count].lane, 0f));
            for (int i = 0; i < extras.Count; i++)
            {
                bool on = i < now.extraCars.Count && now.extraCars[i].active;
                if (extras[i].gameObject.activeSelf != on) extras[i].gameObject.SetActive(on);
                if (!on) continue;
                var car = now.extraCars[i];
                bool moving = i < next.extraCars.Count && next.extraCars[i].active;
                extras[i].Replay(car.car, moving ? next.extraCars[i].car : car.car, blend, car.exploded);
            }

            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                Pickup p = pickups[i];
                if (now.pickups.Exists(other => other.id == p.Id && other.power == (byte)p.Kind)) continue;
                pickups.RemoveAt(i);
                Destroy(p.gameObject);
            }
            foreach (var pickup in now.pickups)
            {
                Pickup p = pickups.Find(other => other.Id == pickup.id);
                if (p == null)
                {
                    p = Pickup.Spawn((PowerKind)pickup.power, Vector3.zero, s.pickupLifetime, pickup.id);
                    pickups.Add(p);
                }
                int index = next.pickups.FindIndex(other => other.id == pickup.id);
                var at = index < 0 ? pickup.position : pickup.position.Towards(next.pickups[index].position, blend);
                p.Follow(new Vector3(at.x, at.y, 0f), pickup.age * s.pickupLifetime);
            }

            FindGrannies(); // after a newcomer's first pose
            Grandmother[] everyone = game.Everyone;
            for (int slot = 0; slot < everyone.Length; slot++)
                if ((a.mask & (1 << slot)) != 0 && everyone[slot].Powers != null)
                    everyone[slot].Powers.Replay(now, (b.mask & (1 << slot)) != 0 ? next : now, slot, blend);
        }
    }
}
