using System;
using System.Collections.Generic;
using UnityEngine;

// An AI player that drives a granny through the same IGrannyInput a keyboard,
// a touch pad or a remote guest uses. It only ever returns the buttons a
// person could press, so every rule (step size, walls, the river, cooldowns,
// aim arrow, recovery) still applies to it.
//
// This class reads the scene into a BotView each frame; BotBrain decides.
// The bot works out its goal flag and direction from its own granny and treats
// every other granny as an opponent unless told otherwise, so it can drive any
// granny, including in a team mode with more than two players.
internal sealed class BotGrannyInput : IGrannyInput
{
    private readonly Grandmother self;
    private readonly GameController game;
    private readonly Func<Grandmother, bool> isOpponent;
    private readonly BotSettings settings;
    private readonly BotView view = new BotView();
    private readonly Collider2D[] hits = new Collider2D[16];
    private Collider2D body;
    private Collider2D[] carBodies = new Collider2D[0];
    private LaneCar[] lastSeen = new LaneCar[0];
    private BotBrain brain;
    private float aheadOfGame;
    private static int lastMap = -1;

    public BotLevel Level { get; }
    public bool Crowd { get; } // a team game with more than one on a side

    public BotGrannyInput(Grandmother self, GameController game, BotLevel level,
        Func<Grandmother, bool> isOpponent = null, bool crowd = false)
    {
        this.self = self;
        this.game = game;
        Level = level;
        Crowd = crowd;
        settings = BotSettings.For(level);
        if (crowd) settings.InTeam();
        this.isOpponent = isOpponent ?? (other => other != self);
    }

    public GrannyButtons Poll()
    {
        Read();
        if (!view.Playing) return GrannyButtons.None;
        if (brain == null)
        {
            // Built once, the first time she's held at her start position, or wherever she is when the bot
            // takes over from a person. A team of bots takes turns, one map a frame.
            if (lastMap == Time.frameCount) return GrannyButtons.None;
            lastMap = Time.frameCount;
            brain = new BotBrain(settings, BuildNavField(), UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            if (Debug.isDebugBuild) brain.Log = message => Debug.Log($"[Bot {Level}] {Time.time:0.0}s {message}");
        }
        // Extended rules: Slow-Mo slows the world, not the player, so the bot
        // goes by real seconds too. In Classic the two are the same.
        float dt = Time.deltaTime;
        if (game.Rules == GameRules.Extended)
        {
            dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            aheadOfGame += dt - Time.deltaTime;
        }
        return brain.Think(view, Time.time + aheadOfGame, dt);
    }

    private void Read()
    {
        view.Playing = game.Phase == MatchPhase.Play;
        view.Recovering = self.IsRecovering || self.IsHeld;
        view.CanFire = self.CanFire;
        Bounds me = Body();
        view.X = me.center.x;
        view.Y = me.center.y;
        view.HalfWidth = me.extents.x;
        view.HalfHeight = me.extents.y;
        Vector3 pivot = self.transform.position;
        view.OriginX = pivot.x;
        view.OriginY = pivot.y;
        Vector3 aim = self.AimDirection;
        view.AimDegrees = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        view.StepDistance = Mathf.Max(0.01f, self.SteadyStepDistance);
        view.NextHop = self.StepDistance;
        view.StepTime = self.StepTime;
        view.WorldSpeed = game.WorldSpeed;
        view.Frozen = self.Powers != null && self.Powers.IsFrozen;
        view.Reversed = self.Powers != null && self.Powers.IsReversed;
        ReadCars();
        ReadOpponents();
    }

    private void ReadCars()
    {
        // Every car on the road, with the extra ones of an Extended round.
        List<Car> cars = game.Traffic;
        if (carBodies.Length != cars.Count)
        {
            Array.Resize(ref carBodies, cars.Count);
            Array.Resize(ref lastSeen, cars.Count);
        }
        if (view.Cars.Length < cars.Count) view.Cars = new LaneCar[cars.Count * 2];
        float limit = game.GetFieldLimit();
        int count = 0;
        for (int i = 0; i < cars.Count; i++)
        {
            Car car = cars[i];
            if (car == null || !car.isActiveAndEnabled) continue;
            if (car.IsExploded)
            {
                // Harmless until it drives in again, but its lane is still a lane.
                lastSeen[i].Visible = false;
                view.Cars[count++] = lastSeen[i];
                continue;
            }
            if (carBodies[i] == null) carBodies[i] = SolidCollider(car.gameObject);
            Bounds b = carBodies[i] != null ? carBodies[i].bounds : car.GetComponent<SpriteRenderer>().bounds;
            float v = car.Velocity.y * view.WorldSpeed;
            view.Cars[count++] = lastSeen[i] = new LaneCar
            {
                Visible = true,
                X = b.center.x, HalfWidth = b.extents.x,
                Y = b.center.y, HalfHeight = b.extents.y,
                VelocityY = v,
                WrapLimit = limit,
                RespawnY = car.StartPosition.y + (b.center.y - car.transform.position.y),
                RespawnSpeed = car.FreeSpeed * view.WorldSpeed * 1.25f
            };
        }
        view.CarCount = count;
    }

    private void ReadOpponents()
    {
        int targets = 0, shots = 0, key = 0;
        foreach (Grandmother other in game.Everyone)
        {
            key += 1000;
            if (other == null || other == self || !game.InPlay(other) || !isOpponent(other)) continue;
            if (targets < view.Targets.Length)
            {
                Collider2D c = SolidCollider(other.gameObject);
                Vector3 centre = c != null ? c.bounds.center : other.transform.position;
                view.Targets[targets++] = new BotTarget { X = centre.x, Y = centre.y, Recovering = other.IsRecovering };
            }
            for (int i = 0; i < other.ShotCapacity && shots < view.Shots.Length; i++)
            {
                if (!other.TryGetShot(i, out Vector3 p, out Vector3 v)) continue;
                view.Shots[shots++] = new BotShot { Key = key + i, X = p.x, Y = p.y, VX = v.x * view.WorldSpeed, VY = v.y * view.WorldSpeed };
            }
        }
        view.TargetCount = targets;
        view.ShotCount = shots;
    }

    // ---- The walking map ------------------------------------------------

    private BotNavField BuildNavField()
    {
        int forward = self.StartPosition.x < 0 ? 1 : self.StartPosition.x > 0 ? -1 : self.Id == 2 ? -1 : 1;
        float goalX = GoalX(forward);
        float limit = game.GetFieldLimit();
        float startX = self.StartPosition.x;
        float minX = Mathf.Min(view.X, startX, goalX) - 6, maxX = Mathf.Max(view.X, startX, goalX) + 6;
        // A little larger than her body, since physics can leave her between steps.
        var size = new Vector2(view.HalfWidth * 2 + 0.4f, view.HalfHeight * 2 + 0.4f);
        var filter = new ContactFilter2D { useTriggers = false };
        LaneCar[] lanes = view.Cars;
        int laneCount = view.CarCount;
        float halfWidth = view.HalfWidth;

        var field = new BotNavField(view.X, view.Y, view.StepDistance, minX, maxX, -limit - 2, limit + 2,
            goalX, forward,
            (x, y) => Walled(new Vector2(x, y), size, filter),
            x => BotPlanner.InLane(lanes, laneCount, x, halfWidth));
        if (Debug.isDebugBuild)
            Debug.Log($"[Bot {Level}] map from ({view.X:0.0}, {view.Y:0.0}) to x = {goalX:0.0}: " +
                      $"{field.Distance(view.X, view.Y):0} steps");
        return field;
    }

    // Solid scenery only: walls, the river banks, bushes. Cars, grannies and throws move.
    private bool Walled(Vector2 point, Vector2 size, ContactFilter2D filter)
    {
        int count = Physics2D.OverlapBox(point, size, 0, filter, hits);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = hits[i];
            if (c == null || c.isTrigger) continue;
            if (c.GetComponentInParent<Car>() != null || c.GetComponentInParent<Grandmother>() != null ||
                c.GetComponentInParent<BombManager>() != null) continue;
            return true;
        }
        return false;
    }

    // The near edge of her own flag (the one Grandmother checks for a win), a
    // little inside it; without one, the mirror of her start.
    private float GoalX(int forward)
    {
        string colour = self.Id == 1 ? "purple" : "yellow";
        foreach (Collider2D c in UnityEngine.Object.FindObjectsOfType<Collider2D>())
        {
            string name = c.gameObject.name;
            if (!c.isTrigger || !name.StartsWith(colour) || !name.EndsWith("flag HD")) continue;
            Bounds b = c.bounds;
            return (forward > 0 ? b.min.x : b.max.x) + forward * 0.5f;
        }
        return -self.StartPosition.x;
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
}
