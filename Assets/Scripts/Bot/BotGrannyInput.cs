using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// An AI player that drives a granny through the same IGrannyInput a keyboard,
// a touch pad or a remote guest uses. It only ever returns the buttons a
// person could press, so every rule (step size, cooldowns, aim arrow,
// recovery) still applies to it.
//
// It works out its own crossing direction from its start position and treats
// every other granny as an opponent unless told otherwise, so it can drive
// any granny, including in a team mode with more than two players.
internal sealed class BotGrannyInput : IGrannyInput
{
    private const float ThrowSpeed = 20f;     // BombManager.Speed
    private const float AlignWindow = 0.25f;  // only plan throws that are this close
    private const float MaxDrift = 4f;        // how far it sidesteps from its row

    private readonly Grandmother self;
    private readonly GameController game;
    private readonly Func<Grandmother, bool> isOpponent;
    private readonly BotSettings settings;
    private readonly HashSet<int> noticedShots = new HashSet<int>();

    private LaneCar[] lanes = new LaneCar[0];
    private int laneCount;
    private Collider2D[] carBodies = new Collider2D[0];
    private Collider2D body;

    private MatchPhase lastPhase = MatchPhase.Title;
    private float nextDecision, freezeUntil;
    private bool waiting = true;
    private float fireAt = -1, nextThrow;
    private float dodgeAt = -1;
    private GrannyButtons dodgeKey;
    private int dodgeSteps;

    private bool hasAim;
    private float lastAim, turnRate;
    private Grandmother tracked;
    private Vector3 trackedPosition, trackedVelocity;

    public BotLevel Level { get; }

    public BotGrannyInput(Grandmother self, GameController game, BotLevel level,
        Func<Grandmother, bool> isOpponent = null)
    {
        this.self = self;
        this.game = game;
        Level = level;
        settings = BotSettings.For(level);
        this.isOpponent = isOpponent ?? (other => other != self);
    }

    public GrannyButtons Poll()
    {
        float now = Time.time;
        MatchPhase phase = game.Phase;
        if (phase != lastPhase)
        {
            lastPhase = phase;
            ResetRound(now);
        }
        if (phase != MatchPhase.Play || self.IsRecovering)
        {
            // Knocked back: forget plans and look again once it can move.
            hasAim = false;
            fireAt = dodgeAt = -1;
            waiting = true;
            nextDecision = Mathf.Max(nextDecision, now + Reaction());
            return GrannyButtons.None;
        }

        TrackAim(now);
        Grandmother target = PickTarget();
        TrackTarget(target);

        GrannyButtons keys = Throw(now, target);
        keys |= Dodge(now);
        if ((keys & ~GrannyButtons.Fire) == 0 && now >= nextDecision) keys |= Walk(now);
        return keys;
    }

    private void ResetRound(float now)
    {
        waiting = true;
        fireAt = dodgeAt = -1;
        dodgeSteps = 0;
        freezeUntil = 0;
        hasAim = false;
        tracked = null;
        noticedShots.Clear();
        nextDecision = now + Reaction();
        nextThrow = now + settings.ThrowGap * Random.Range(0.5f, 1f);
    }

    private float Reaction() =>
        Mathf.Max(0.02f, settings.ReactionDelay + Random.Range(-settings.ReactionJitter, settings.ReactionJitter));

    private int Forward
    {
        get
        {
            float start = self.StartPosition.x;
            if (Mathf.Abs(start) > 0.01f) return start < 0 ? 1 : -1;
            return self.Id == 2 ? -1 : 1;
        }
    }

    private static GrannyButtons Horizontal(int direction) =>
        direction > 0 ? GrannyButtons.Right : GrannyButtons.Left;

    private float StepTime =>
        Mathf.Max(settings.StepInterval * (1 + Random.Range(-settings.StepJitter, settings.StepJitter)),
            self.StepTime + 0.02f);

    // ---- Crossing -------------------------------------------------------

    private GrannyButtons Walk(float now)
    {
        if (now < freezeUntil) return GrannyButtons.None;

        Bounds me = Body();
        var bodyInfo = new BotBody { Y = me.center.y, HalfWidth = me.extents.x, HalfHeight = me.extents.y };
        float x = me.center.x;
        int forward = Forward;
        float step = Mathf.Max(0.01f, self.StepDistance);
        float stepTime = StepTime;

        // Perception lags by the reaction time: cars look further back than they are.
        int count = laneCount = SeeCars(Reaction());
        BotMove move = BotPlanner.Decide(lanes, count, bodyInfo, x, forward, step, stepTime,
            settings.SafetyMargin, settings.PredictRespawn, out bool blocked);

        if (blocked && move == BotMove.Wait && Random.value < settings.MistakeChance)
        {
            if (Random.value < 0.6f)
            {
                move = BotMove.Forward; // misjudged the car, goes anyway
                waiting = false;
            }
            else
            {
                freezeUntil = now + Random.Range(0.4f, 1.1f); // brain freeze
                return GrannyButtons.None;
            }
        }
        else if (move == BotMove.Forward && !blocked && Random.value < settings.MistakeChance * 0.3f &&
                 !BotPlanner.InLane(lanes, count, x - forward * step, bodyInfo.HalfWidth))
        {
            move = BotMove.Back; // a stray step the wrong way, never into a lane
        }

        switch (move)
        {
            case BotMove.Forward when waiting:
                // It just saw a gap: take a moment before going for it.
                waiting = false;
                nextDecision = now + Reaction() * Random.Range(0.5f, 1f);
                return GrannyButtons.None;
            case BotMove.Forward:
                nextDecision = now + stepTime;
                return Horizontal(forward);
            case BotMove.Back:
                waiting = true;
                nextDecision = now + stepTime;
                return Horizontal(-forward);
            default:
                waiting = true;
                GrannyButtons sidestep = blocked ? GrannyButtons.None : Recenter(me, step);
                nextDecision = now + (sidestep == GrannyButtons.None ? 0.05f : stepTime);
                return sidestep;
        }
    }

    // Drift back to its own row after a sidestep, while standing somewhere safe.
    private GrannyButtons Recenter(Bounds me, float step)
    {
        float offset = self.transform.position.y - self.StartPosition.y;
        if (Mathf.Abs(offset) < step) return GrannyButtons.None;
        if (BotPlanner.InLane(lanes, laneCount, me.center.x, me.extents.x)) return GrannyButtons.None;
        return offset > 0 ? GrannyButtons.Down : GrannyButtons.Up;
    }

    private int SeeCars(float lag)
    {
        Car[] cars = game.Cars;
        if (lanes.Length != cars.Length)
        {
            lanes = new LaneCar[cars.Length];
            carBodies = new Collider2D[cars.Length];
        }
        float limit = game.GetFieldLimit();
        int count = 0;
        for (int i = 0; i < cars.Length; i++)
        {
            Car car = cars[i];
            if (car == null || !car.isActiveAndEnabled) continue;
            if (carBodies[i] == null) carBodies[i] = SolidCollider(car.gameObject);
            Bounds b = carBodies[i] != null ? carBodies[i].bounds : car.GetComponent<SpriteRenderer>().bounds;
            float v = car.Velocity.y;
            float seenY = b.center.y - v * lag;
            lanes[count++] = new LaneCar
            {
                // A car that only just came back onto the road hasn't been noticed yet.
                Visible = Mathf.Abs(seenY) <= limit + b.extents.y,
                X = b.center.x, HalfWidth = b.extents.x,
                Y = seenY, HalfHeight = b.extents.y,
                VelocityY = v,
                WrapLimit = limit,
                RespawnY = car.StartPosition.y + (b.center.y - car.transform.position.y),
                RespawnSpeed = Mathf.Abs(v) * 1.25f
            };
        }
        return count;
    }

    private Bounds Body()
    {
        if (body == null) body = SolidCollider(self.gameObject);
        return body != null ? body.bounds : new Bounds(self.transform.position, new Vector3(2, 3.5f, 0));
    }

    private static Collider2D SolidCollider(GameObject owner)
    {
        foreach (Collider2D c in owner.GetComponents<Collider2D>())
            if (!c.isTrigger && c.enabled) return c;
        return owner.GetComponent<Collider2D>();
    }

    // ---- Throwing -------------------------------------------------------

    private Grandmother PickTarget()
    {
        Grandmother best = null;
        float bestDistance = float.MaxValue;
        foreach (Grandmother other in game.Players)
        {
            if (other == null || other == self || !isOpponent(other)) continue;
            float d = (other.transform.position - self.transform.position).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = other;
            }
        }
        return best;
    }

    private void TrackAim(float now)
    {
        Vector3 aim = self.AimDirection;
        float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        if (hasAim && Time.deltaTime > 0)
        {
            float rate = Mathf.DeltaAngle(lastAim, angle) / Time.deltaTime;
            turnRate = turnRate == 0 ? rate : Mathf.Lerp(turnRate, rate, 0.3f);
        }
        hasAim = true;
        lastAim = angle;
    }

    private void TrackTarget(Grandmother target)
    {
        if (target == null) return;
        Vector3 position = target.transform.position;
        if (tracked != target || Time.deltaTime <= 0 || (position - trackedPosition).sqrMagnitude > 25)
        {
            tracked = target;
            trackedVelocity = Vector3.zero;
        }
        else
        {
            trackedVelocity = Vector3.Lerp(trackedVelocity, (position - trackedPosition) / Time.deltaTime, 0.1f);
        }
        trackedPosition = position;
    }

    private GrannyButtons Throw(float now, Grandmother target)
    {
        if (fireAt >= 0)
        {
            // The arrow turns once more before this frame's throw leaves.
            if (now < fireAt - Time.deltaTime * 0.5f) return GrannyButtons.None;
            fireAt = -1;
            nextThrow = now + settings.ThrowGap * Random.Range(0.8f, 1.25f);
            return self.CanFire ? GrannyButtons.Fire : GrannyButtons.None;
        }
        if (target == null || target.IsRecovering || now < nextThrow || !self.CanFire || !hasAim) return GrannyButtons.None;

        Vector3 origin = self.transform.position;
        Vector3 aimAt = target.transform.position;
        float flight = (aimAt - origin).magnitude / ThrowSpeed;
        aimAt += trackedVelocity * (flight * settings.LeadFactor);
        Vector3 toTarget = aimAt - origin;
        if (toTarget.magnitude > settings.ThrowRange) return GrannyButtons.None;

        float aimAngle = Mathf.Atan2(self.AimDirection.y, self.AimDirection.x) * Mathf.Rad2Deg;
        float targetAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
        float wait = BotPlanner.TimeToAlign(aimAngle, targetAngle, turnRate);
        if (wait > AlignWindow) return GrannyButtons.None;

        if (Random.value > settings.ThrowChance)
        {
            nextThrow = now + 0.6f; // let this chance go by
            return GrannyButtons.None;
        }
        fireAt = now + Mathf.Max(0, wait + Gaussian() * settings.AimTimingError);
        return GrannyButtons.None;
    }

    private static float Gaussian()
    {
        float u = Mathf.Max(1e-6f, 1f - Random.value), v = Random.value;
        return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v);
    }

    // ---- Dodging --------------------------------------------------------

    private GrannyButtons Dodge(float now)
    {
        if (dodgeAt >= 0 && now >= dodgeAt)
        {
            if (dodgeSteps-- <= 0)
            {
                dodgeAt = -1;
                return GrannyButtons.None;
            }
            dodgeAt = now + StepTime;
            nextDecision = Mathf.Max(nextDecision, dodgeAt);
            return dodgeKey;
        }
        if (settings.DodgeChance <= 0 || dodgeAt >= 0) return GrannyButtons.None;

        Bounds me = Body();
        if (BotPlanner.InLane(lanes, laneCount, me.center.x, me.extents.x)) return GrannyButtons.None;
        if (Mathf.Abs(self.transform.position.y - self.StartPosition.y) >= MaxDrift) return GrannyButtons.None;

        int key = 0;
        foreach (Grandmother other in game.Players)
        {
            key += 1000;
            if (other == null || other == self || !isOpponent(other)) continue;
            for (int i = 0; i < other.ShotCapacity; i++)
            {
                if (!other.TryGetShot(i, out Vector3 p, out Vector3 v))
                {
                    noticedShots.Remove(key + i);
                    continue;
                }
                if (noticedShots.Contains(key + i)) continue;
                float t = BotPlanner.ClosestApproach(p.x, p.y, v.x, v.y, me.center.x, me.center.y, out float miss);
                if (t <= 0 || t > 1.2f || miss > me.extents.y + 0.8f || Mathf.Abs(v.x) < Mathf.Abs(v.y)) continue;
                noticedShots.Add(key + i);
                if (Random.value >= settings.DodgeChance) continue;

                // Step off the throw's line, away from where it will pass.
                float side = (me.center.y - p.y) - v.y * t;
                dodgeKey = side >= 0 ? GrannyButtons.Up : GrannyButtons.Down;
                dodgeSteps = 2;
                dodgeAt = now + Reaction() * Random.Range(0.4f, 0.8f);
                return GrannyButtons.None;
            }
        }
        return GrannyButtons.None;
    }
}
