// Difficulty presets for BotGrannyInput. Kept free of UnityEngine so the
// numbers and the planner can be exercised by Tools~/BotTests without Unity.
internal enum BotLevel { Easy, Medium, Hard }

internal sealed class BotSettings
{
    // Walking: seconds between presses while a path is clear, +/- a fraction.
    public float StepInterval;
    public float StepJitter;

    // Reaction: the bot sees cars where they were this long ago, and hesitates
    // about as long before it starts walking again after waiting.
    public float ReactionDelay;
    public float ReactionJitter;

    // Chance per decision, while a car blocks the way, to misjudge it and walk
    // anyway or to freeze for a moment. A third of it is a stray step back.
    public float MistakeChance;

    // Caution: seconds of clearance wanted before and after a car passes, and
    // whether the bot expects a car that leaves the road to come right back.
    public float SafetyMargin;
    public bool PredictRespawn;

    // Throwing. The aim arrow turns on its own, so accuracy is timing: the
    // standard deviation, in seconds, of when the throw is pressed.
    public float AimTimingError;
    public float ThrowRange;
    public float ThrowChance;
    public float ThrowGap;
    public float LeadFactor;

    // Chance to sidestep a throw that is heading straight at it.
    public float DodgeChance;

    public static BotSettings For(BotLevel level)
    {
        switch (level)
        {
            case BotLevel.Easy:
                return new BotSettings
                {
                    StepInterval = 0.22f, StepJitter = 0.25f,
                    ReactionDelay = 0.45f, ReactionJitter = 0.15f,
                    MistakeChance = 0.05f,
                    SafetyMargin = 0.12f, PredictRespawn = false,
                    AimTimingError = 0.07f, ThrowRange = 22f, ThrowChance = 0.45f, ThrowGap = 2.4f,
                    LeadFactor = 0f, DodgeChance = 0f
                };
            case BotLevel.Hard:
                return new BotSettings
                {
                    StepInterval = 0.115f, StepJitter = 0.1f,
                    ReactionDelay = 0.16f, ReactionJitter = 0.05f,
                    MistakeChance = 0.006f,
                    SafetyMargin = 0.3f, PredictRespawn = true,
                    AimTimingError = 0.015f, ThrowRange = 42f, ThrowChance = 1f, ThrowGap = 1.0f,
                    LeadFactor = 1f, DodgeChance = 0.6f
                };
            default:
                return new BotSettings
                {
                    StepInterval = 0.155f, StepJitter = 0.18f,
                    ReactionDelay = 0.28f, ReactionJitter = 0.08f,
                    MistakeChance = 0.02f,
                    SafetyMargin = 0.22f, PredictRespawn = true,
                    AimTimingError = 0.035f, ThrowRange = 32f, ThrowChance = 0.8f, ThrowGap = 1.5f,
                    LeadFactor = 0.5f, DodgeChance = 0.3f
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
