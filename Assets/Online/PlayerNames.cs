using System;
using System.Text;

// Player names for all modes. Kept free of UnityEngine for Tools~/OnlineTests.
// Names are at most MaxLength characters, trimmed, with control characters removed.
// Online guests send "Name:<value>" once (and on change); the host validates it again
// and broadcasts "Names:<slot0>\t<slot1>...\t<slot7>" only when names change.
internal static class PlayerNames
{
    public const int MaxLength = 12;
    public const int MaxSlots = 8;
    public const int WireLimit = 2048;
    public const string RequestPrefix = "Name:";
    public const string WirePrefix = "Names:";
    public const int MaxRequestLength = 64;

    public static string Sanitize(string raw, string fallback = "")
    {
        if (string.IsNullOrEmpty(raw)) return fallback;
        var clean = new StringBuilder(Math.Min(raw.Length, MaxLength));
        bool space = false;
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (char.IsWhiteSpace(c))
            {
                if (clean.Length > 0) space = true;
                continue;
            }
            if (char.IsControl(c)) continue;
            if (space)
            {
                if (clean.Length >= MaxLength - 1) break;
                clean.Append(' ');
                space = false;
            }
            if (clean.Length >= MaxLength) break;
            clean.Append(c);
        }
        return clean.Length == 0 ? fallback : clean.ToString();
    }

    public static string BotName(GrannyCharacter character) => "Bot " + character;

    public static string Encode(string[] names)
    {
        var sb = new StringBuilder(WirePrefix);
        for (int i = 0; i < MaxSlots; i++)
        {
            if (i > 0) sb.Append('\t');
            if (names != null && i < names.Length) sb.Append(Sanitize(names[i]));
        }
        return sb.ToString();
    }

    public static bool TryDecode(string packet, string[] target)
    {
        if (packet == null || target == null || target.Length < MaxSlots) return false;
        if (packet.Length > WireLimit || !packet.StartsWith(WirePrefix, StringComparison.Ordinal))
            return false;
        string body = packet.Substring(WirePrefix.Length);
        string[] parts = body.Split('\t');
        if (parts.Length != MaxSlots) return false;
        for (int i = 0; i < MaxSlots; i++)
            target[i] = Sanitize(parts[i]);
        return true;
    }

    public static string EscapeJson(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var sb = new StringBuilder(value.Length + 4);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == '\\') sb.Append("\\\\");
            else if (c == '"') sb.Append("\\\"");
            else if (char.IsControl(c)) continue;
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public static string ToJsonArray(string[] names)
    {
        var sb = new StringBuilder("[");
        for (int i = 0; i < MaxSlots; i++)
        {
            if (i > 0) sb.Append(',');
            string item = names != null && i < names.Length ? Sanitize(names[i]) : "";
            sb.Append('"').Append(EscapeJson(item)).Append('"');
        }
        sb.Append(']');
        return sb.ToString();
    }
}
