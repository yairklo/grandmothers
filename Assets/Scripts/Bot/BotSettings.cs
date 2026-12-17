// Difficulty presets for the bot. Kept free of UnityEngine so the numbers,
// the planner and the brain can be exercised by Tools~/BotTests without Unity.
// The crossing-time targets (Easy 60-90 s, Medium 40-60 s, Hard 25-40 s on
// the standard field) are checked there by simulation.
internal enum BotLevel { Easy, Medium, Hard }

internal sealed class BotSettings
{
    // Walking: seconds between presses while a path is clear, and how far
    // ahead (seconds) it plans its way between the cars.
    public float StepInterval;
    public float PlanHorizon;

    // Reaction: a car that just came back onto the road is noticed this much
    // later, and the bot hesitates about as long before it walks again after
    // waiting or dodges a throw.
    public float ReactionDelay;
    public float ReactionJitter;

    // Judgement: each car's arrival is misjudged by a random error with this
    // standard deviation, in seconds, renewed every second or so.
    public float JudgementError;

    // Mistakes per second of play: misjudging the cars' speed for a step, or
    // freezing on the spot for a moment.
    public float MistakeRate;

    // Dawdling: pauses per second of walking on the grass, half a second to
    // a second and a half each. Slows a round down without more hits.
    public float PauseRate;

    // Caution: seconds of clearance wanted around each car, and whether it
    // expects a car that leaves the road to come right back.
    public float SafetyMargin;
    public bool PredictRespawn;

    // With no progress for this long it stops being careful: it plans with no
    // margin, and after twice as long it sidesteps to another row.
    public float StuckTime;

    // Throwing. The aim arrow turns on its own, so accuracy is timing: the
    // standard deviation, in seconds, of when the throw is pressed.
    public float AimTimingError;
    public float ThrowRange;
    public float ThrowChance;
    public float ThrowGap;
    public float LeadFactor;

    // Extended rules, cursed with reversed controls: how long it walks the wrong
    // way before it presses the opposite keys (and again when the curse ends),
    // and the chance to forget it on any press.
    public float ReversalTime;
    public float ReversalSlip;

    // Chance to sidestep a throw that is heading straight at it.
    public float DodgeChance;

    // In a team game every granny has several throwers against her, and a hit sends her all the way
    // back: with a 1v1 bot's throws nobody would ever get across. Bots in a team share the work, aim
    // worse the more they are, and look out for themselves more. Measured in Tools~/BotTests (brawl).
    public const float TeamGap = 1f, TeamError = 0.02f, TeamDodge = 0.5f;

    // mates: bots on her side, herself included. rivals: everyone on the other side.
    public BotSettings InTeam(int mates, int rivals, float gap = TeamGap, float error = TeamError, float dodge = TeamDodge)
    {
        ThrowGap *= 1 + gap * (mates - 1);
        AimTimingError += error * (mates - 1);
        if (rivals > 1) DodgeChance = 1 - (1 - DodgeChance) * (1 - dodge);
        return this;
    }

    public static BotSettings For(BotLevel level)
    {
        switch (level)
        {
            case BotLevel.Easy:
                return new BotSettings
                {
                    StepInterval = 0.19f, PlanHorizon = 5.5f,
                    ReactionDelay = 0.45f, ReactionJitter = 0.15f, JudgementError = 0.1f,
                    MistakeRate = 0.1f, PauseRate = 1f,
                    SafetyMargin = 0.1f, PredictRespawn = true,
                    StuckTime = 8f,
                    AimTimingError = 0.06f, ThrowRange = 32f, ThrowChance = 0.6f, ThrowGap = 2.2f,
                    LeadFactor = 0f, DodgeChance = 0f,
                    ReversalTime = 1.6f, ReversalSlip = 0.25f
                };
            case BotLevel.Hard:
                return new BotSettings
                {
                    StepInterval = 0.15f, PlanHorizon = 5f,
                    ReactionDelay = 0.16f, ReactionJitter = 0.05f, JudgementError = 0.04f,
                    MistakeRate = 0.03f, PauseRate = 0.01f,
                    SafetyMargin = 0.2f, PredictRespawn = true,
                    StuckTime = 4f,
                    AimTimingError = 0.015f, ThrowRange = 60f, ThrowChance = 1f, ThrowGap = 1.0f,
                    LeadFactor = 1f, DodgeChance = 0.6f,
                    ReversalTime = 0.6f, ReversalSlip = 0.06f
                };
            default:
                return new BotSettings
                {
                    StepInterval = 0.18f, PlanHorizon = 5.5f,
                    ReactionDelay = 0.28f, ReactionJitter = 0.08f, JudgementError = 0.07f,
                    MistakeRate = 0.08f, PauseRate = 0.04f,
                    SafetyMargin = 0.14f, PredictRespawn = true,
                    StuckTime = 6f,
                    AimTimingError = 0.035f, ThrowRange = 45f, ThrowChance = 0.8f, ThrowGap = 1.5f,
                    LeadFactor = 0.5f, DodgeChance = 0.3f,
                    ReversalTime = 1.0f, ReversalSlip = 0.14f
                };
        }
    }

    // Accepts "easy", "medium" or "hard" in any case.
    public static bool TryParse(string text, out BotLevel level)
    {
        switch (text == null ? "" : text.Trim().ToLowerInvariant())
        {
            case "easy": level = BotLevel.Easy; return true;
            case "medium": level = BotLevel.Medium; return true;
            case "hard": level = BotLevel.Hard; return true;
            default: level = BotLevel.Medium; return false;
        }
    }
}
