using System;

// Classic is the original game. Extended adds pickups and powers, day and
// night, and traffic that builds up (Assets/Scripts/Chaos).
internal enum GameRules : byte { Classic, Extended }

// The page asks for Extended by adding "+x" to a menu command, as in "local+x"
// or "bot:easy+x". Kept free of UnityEngine for Tools~/LogicTests.
internal static class RulesCommand
{
    public const string ExtendedSuffix = "+x";

    // Cut the suffix off, so that the command parses as it always has, and
    // return the rules it may be played with.
    public static GameRules Take(ref string command)
    {
        if (command == null || !command.EndsWith(ExtendedSuffix, StringComparison.Ordinal)) return GameRules.Classic;
        command = command.Substring(0, command.Length - ExtendedSuffix.Length);
        return SupportsExtended(command) ? GameRules.Extended : GameRules.Classic;
    }

    // Everything that starts a game or opens a room. Whoever joins a room plays
    // by its host's rules.
    public static bool SupportsExtended(string command) =>
        command == "local" || command.StartsWith("bot:", StringComparison.Ordinal) ||
        command == "create" || command.StartsWith("team:", StringComparison.Ordinal);
}
