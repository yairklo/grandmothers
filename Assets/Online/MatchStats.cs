using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// Host-counted per-round and session statistics, team totals, awards and wire encoding.
// Kept free of UnityEngine for Tools~/OnlineTests.
internal struct PlayerRoundStats
{
    public int throwHits;
    public int knockedByThrow;
    public int hitByCar;
    public int pickups;
    public int curses;
}

internal struct PlayerSessionStats
{
    public int wins;
    public int bestTimeTenths; // 0 until first crossing; otherwise >= 1 (tenths of a second)
    public int throwHits;
    public int knockedByThrow;
    public int hitByCar;
    public int pickups;
    public int curses;
    public byte character;
}

internal struct RoundAward
{
    public string title;
    public string detail;
    public int slot;
}

internal sealed class MatchStatsSnapshot
{
    public const string WirePrefix = "Stats:";
    public const int MaxAwards = 4;

    public bool extended;
    public bool teams;
    public int roundNumber;
    public int winnerSlot = -1;
    public int winnerTeam; // 1 purple, 2 yellow
    public int crossTimeTenths;
    public int roundMask;
    public int sessionMask;
    public readonly PlayerRoundStats[] round = new PlayerRoundStats[WorldSnapshot.MaxPlayers];
    public readonly PlayerSessionStats[] session = new PlayerSessionStats[WorldSnapshot.MaxPlayers];

    public static string FormatTenths(int tenths)
    {
        if (tenths <= 0) return "";
        int whole = tenths / 10;
        int frac = tenths % 10;
        if (whole >= 60)
        {
            int mins = whole / 60;
            int secs = whole % 60;
            return mins + ":" + (secs < 10 ? "0" : "") + secs + "." + frac;
        }
        return whole + "." + frac + "s";
    }

    public PlayerRoundStats TeamRoundTotal(int team)
    {
        var total = new PlayerRoundStats();
        for (int slot = team - 1; slot < WorldSnapshot.MaxPlayers; slot += 2)
        {
            if ((roundMask & (1 << slot)) == 0) continue;
            total.throwHits += round[slot].throwHits;
            total.knockedByThrow += round[slot].knockedByThrow;
            total.hitByCar += round[slot].hitByCar;
            total.pickups += round[slot].pickups;
            total.curses += round[slot].curses;
        }
        return total;
    }

    public PlayerSessionStats TeamSessionTotal(int team)
    {
        var total = new PlayerSessionStats();
        for (int slot = team - 1; slot < WorldSnapshot.MaxPlayers; slot += 2)
        {
            if ((sessionMask & (1 << slot)) == 0) continue;
            total.wins += session[slot].wins;
            if (session[slot].bestTimeTenths > 0 &&
                (total.bestTimeTenths == 0 || session[slot].bestTimeTenths < total.bestTimeTenths))
                total.bestTimeTenths = session[slot].bestTimeTenths;
            total.throwHits += session[slot].throwHits;
            total.knockedByThrow += session[slot].knockedByThrow;
            total.hitByCar += session[slot].hitByCar;
            total.pickups += session[slot].pickups;
            total.curses += session[slot].curses;
        }
        return total;
    }

    // 2-4 fun, kind awards per round. An award is only included if someone actually earned it.
    public List<RoundAward> ComputeAwards()
    {
        var list = new List<RoundAward>(MaxAwards);

        // 1. Speed Granny: the granny who crossed first, with her crossing time.
        if (winnerSlot >= 0 && winnerSlot < WorldSnapshot.MaxPlayers &&
            (roundMask & (1 << winnerSlot)) != 0 && crossTimeTenths > 0)
        {
            list.Add(new RoundAward {
                title = "Speed Granny",
                detail = FormatTenths(crossTimeTenths),
                slot = winnerSlot
            });
        }

        // 2. Sharpshooter: unique highest throw knockbacks (>= 1).
        int sharp = UniqueMax(s => round[s].throwHits, 1);
        if (sharp >= 0 && list.Count < MaxAwards)
        {
            int n = round[sharp].throwHits;
            list.Add(new RoundAward {
                title = "Sharpshooter",
                detail = n + (n == 1 ? " hit" : " hits"),
                slot = sharp
            });
        }

        // 3. Untouchable: never hit by a car or throw.
        // Prefer the winner (a flawless crossing); otherwise a unique active player who was never hit.
        if (list.Count < MaxAwards)
        {
            int untouchable = -1;
            if (winnerSlot >= 0 && winnerSlot < WorldSnapshot.MaxPlayers &&
                (roundMask & (1 << winnerSlot)) != 0 &&
                round[winnerSlot].knockedByThrow == 0 && round[winnerSlot].hitByCar == 0)
            {
                untouchable = winnerSlot;
            }
            else
            {
                int found = -1, count = 0;
                for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
                {
                    if ((roundMask & (1 << slot)) == 0) continue;
                    var r = round[slot];
                    if (r.knockedByThrow == 0 && r.hitByCar == 0 && (r.throwHits > 0 || r.pickups > 0))
                    {
                        found = slot;
                        count++;
                    }
                }
                if (count == 1) untouchable = found;
            }
            if (untouchable >= 0)
            {
                list.Add(new RoundAward {
                    title = "Untouchable",
                    detail = untouchable == winnerSlot ? "Clean run" : "No hits",
                    slot = untouchable
                });
            }
        }

        // 4. Car Magnet: unique most times hit by cars (>= 1).
        int magnet = UniqueMax(s => round[s].hitByCar, 1);
        if (magnet >= 0 && list.Count < MaxAwards)
        {
            int n = round[magnet].hitByCar;
            list.Add(new RoundAward {
                title = "Car Magnet",
                detail = n + (n == 1 ? " car" : " cars"),
                slot = magnet
            });
        }

        // 5. Extended: Curse Caster (unique most curses cast >= 1).
        if (extended && list.Count < MaxAwards)
        {
            int hex = UniqueMax(s => round[s].curses, 1);
            if (hex >= 0)
            {
                int n = round[hex].curses;
                list.Add(new RoundAward {
                    title = "Curse Caster",
                    detail = n + (n == 1 ? " curse" : " curses"),
                    slot = hex
                });
            }
        }

        // 6. Extended: Badge Hunter (unique most pickups >= 2).
        if (extended && list.Count < MaxAwards)
        {
            int hunter = UniqueMax(s => round[s].pickups, 2);
            if (hunter >= 0)
            {
                list.Add(new RoundAward {
                    title = "Badge Hunter",
                    detail = round[hunter].pickups + " badges",
                    slot = hunter
                });
            }
        }

        // 7. Bounce-Back: kept getting up after throw knockbacks (>= 2).
        if (list.Count < MaxAwards)
        {
            int resilient = UniqueMax(s => round[s].knockedByThrow, 2);
            if (resilient >= 0)
            {
                list.Add(new RoundAward {
                    title = "Bounce-Back",
                    detail = round[resilient].knockedByThrow + " falls",
                    slot = resilient
                });
            }
        }

        return list;
    }

    private int UniqueMax(Func<int, int> selector, int minimum)
    {
        int best = minimum - 1, bestSlot = -1, count = 0;
        for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
        {
            if ((roundMask & (1 << slot)) == 0) continue;
            int value = selector(slot);
            if (value > best)
            {
                best = value;
                bestSlot = slot;
                count = 1;
            }
            else if (value == best && value >= minimum)
            {
                count++;
            }
        }
        return count == 1 ? bestSlot : -1;
    }

    // Compact wire format sent once at round end. Always well under WorldSnapshot.PacketLimit.
    public string Encode()
    {
        var sb = new StringBuilder(256);
        sb.Append(WirePrefix);
        sb.Append(extended ? '1' : '0').Append(',');
        sb.Append(teams ? '1' : '0').Append(',');
        sb.Append(roundNumber).Append(',');
        sb.Append(winnerSlot).Append(',');
        sb.Append(winnerTeam).Append(',');
        sb.Append(crossTimeTenths).Append(',');
        sb.Append(roundMask).Append(',');
        sb.Append(sessionMask).Append(';');

        bool first = true;
        for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
        {
            if ((roundMask & (1 << slot)) == 0) continue;
            if (!first) sb.Append('|');
            first = false;
            var r = round[slot];
            sb.Append(r.throwHits).Append(',').Append(r.knockedByThrow).Append(',').Append(r.hitByCar);
            if (extended) sb.Append(',').Append(r.pickups).Append(',').Append(r.curses);
        }

        sb.Append(';');
        first = true;
        for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
        {
            if ((sessionMask & (1 << slot)) == 0) continue;
            if (!first) sb.Append('|');
            first = false;
            var s = session[slot];
            sb.Append(s.wins).Append(',').Append(s.bestTimeTenths).Append(',')
              .Append(s.throwHits).Append(',').Append(s.knockedByThrow).Append(',').Append(s.hitByCar);
            if (extended) sb.Append(',').Append(s.pickups).Append(',').Append(s.curses);
            sb.Append(',').Append(s.character);
        }
        return sb.ToString();
    }

    public static bool TryDecode(string packet, out MatchStatsSnapshot snapshot)
    {
        snapshot = null;
        if (packet == null || packet.Length > WorldSnapshot.PacketLimit ||
            !packet.StartsWith(WirePrefix, StringComparison.Ordinal))
            return false;
        string[] sections = packet.Substring(WirePrefix.Length).Split(';');
        if (sections.Length != 3) return false;

        string[] header = sections[0].Split(',');
        if (header.Length != 8) return false;
        if (!TryInt(header[0], 0, 1, out int ext) ||
            !TryInt(header[1], 0, 1, out int tms) ||
            !TryInt(header[2], 1, 99999, out int rnum) ||
            !TryInt(header[3], -1, WorldSnapshot.MaxPlayers - 1, out int wslot) ||
            !TryInt(header[4], 1, 2, out int wteam) ||
            !TryInt(header[5], 0, 360000, out int ctime) ||
            !TryInt(header[6], 0, 255, out int rmask) ||
            !TryInt(header[7], 0, 255, out int smask))
            return false;

        var result = new MatchStatsSnapshot {
            extended = ext == 1,
            teams = tms == 1,
            roundNumber = rnum,
            winnerSlot = wslot,
            winnerTeam = wteam,
            crossTimeTenths = ctime,
            roundMask = rmask,
            sessionMask = smask
        };

        int expectedRound = BitCount(rmask);
        string[] roundEntries = sections[1].Length == 0 ? Array.Empty<string>() : sections[1].Split('|');
        if (roundEntries.Length != expectedRound) return false;
        int idx = 0;
        int roundFields = result.extended ? 5 : 3;
        for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
        {
            if ((rmask & (1 << slot)) == 0) continue;
            string[] cols = roundEntries[idx++].Split(',');
            if (cols.Length != roundFields) return false;
            if (!TryInt(cols[0], 0, 99999, out int hits) ||
                !TryInt(cols[1], 0, 99999, out int ko) ||
                !TryInt(cols[2], 0, 99999, out int cars))
                return false;
            int pickups = 0, curses = 0;
            if (result.extended && (!TryInt(cols[3], 0, 99999, out pickups) || !TryInt(cols[4], 0, 99999, out curses)))
                return false;
            result.round[slot] = new PlayerRoundStats {
                throwHits = hits, knockedByThrow = ko, hitByCar = cars, pickups = pickups, curses = curses
            };
        }

        int expectedSession = BitCount(smask);
        string[] sessionEntries = sections[2].Length == 0 ? Array.Empty<string>() : sections[2].Split('|');
        if (sessionEntries.Length != expectedSession) return false;
        idx = 0;
        int sessionFields = result.extended ? 8 : 6;
        for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
        {
            if ((smask & (1 << slot)) == 0) continue;
            string[] cols = sessionEntries[idx++].Split(',');
            if (cols.Length != sessionFields) return false;
            if (!TryInt(cols[0], 0, 99999, out int wins) ||
                !TryInt(cols[1], 0, 360000, out int best) ||
                !TryInt(cols[2], 0, 99999, out int hits) ||
                !TryInt(cols[3], 0, 99999, out int ko) ||
                !TryInt(cols[4], 0, 99999, out int cars))
                return false;
            int pickups = 0, curses = 0;
            if (result.extended && (!TryInt(cols[5], 0, 99999, out pickups) || !TryInt(cols[6], 0, 99999, out curses)))
                return false;
            if (!TryInt(cols[sessionFields - 1], 0, CharacterPower.Count - 1, out int ch))
                return false;
            result.session[slot] = new PlayerSessionStats {
                wins = wins, bestTimeTenths = best, throwHits = hits, knockedByThrow = ko,
                hitByCar = cars, pickups = pickups, curses = curses, character = (byte)ch
            };
        }

        snapshot = result;
        return true;
    }

    public string ToJson(string[] names, int localSlot)
    {
        var pt = TeamSessionTotal(TeamRoster.Purple);
        var yt = TeamSessionTotal(TeamRoster.Yellow);
        var sb = new StringBuilder(512);
        sb.Append("{\"extended\":").Append(extended ? "true" : "false")
          .Append(",\"teams\":").Append(teams ? "true" : "false")
          .Append(",\"round\":").Append(roundNumber)
          .Append(",\"winnerSlot\":").Append(winnerSlot)
          .Append(",\"winnerTeam\":").Append(winnerTeam)
          .Append(",\"crossTime\":").Append(crossTimeTenths)
          .Append(",\"you\":").Append(localSlot)
          .Append(",\"purpleWins\":").Append(pt.wins)
          .Append(",\"yellowWins\":").Append(yt.wins)
          .Append(",\"players\":[");

        int mask = roundMask | sessionMask;
        bool first = true;
        for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
        {
            if ((mask & (1 << slot)) == 0) continue;
            if (!first) sb.Append(',');
            first = false;
            string name = ResolveName(names, slot);
            bool inRound = (roundMask & (1 << slot)) != 0;
            var r = round[slot];
            var s = session[slot];
            sb.Append("{\"slot\":").Append(slot)
              .Append(",\"team\":").Append(TeamRoster.TeamOf(slot))
              .Append(",\"name\":\"").Append(PlayerNames.EscapeJson(name)).Append('"')
              .Append(",\"character\":").Append(s.character)
              .Append(",\"inRound\":").Append(inRound ? "true" : "false")
              .Append(",\"round\":{\"hits\":").Append(r.throwHits)
              .Append(",\"ko\":").Append(r.knockedByThrow)
              .Append(",\"cars\":").Append(r.hitByCar)
              .Append(",\"pickups\":").Append(r.pickups)
              .Append(",\"curses\":").Append(r.curses).Append('}')
              .Append(",\"total\":{\"wins\":").Append(s.wins)
              .Append(",\"best\":").Append(s.bestTimeTenths)
              .Append(",\"hits\":").Append(s.throwHits)
              .Append(",\"ko\":").Append(s.knockedByThrow)
              .Append(",\"cars\":").Append(s.hitByCar)
              .Append(",\"pickups\":").Append(s.pickups)
              .Append(",\"curses\":").Append(s.curses).Append("}}");
        }
        sb.Append(']');

        if (teams)
        {
            var pr = TeamRoundTotal(TeamRoster.Purple);
            var yr = TeamRoundTotal(TeamRoster.Yellow);
            sb.Append(",\"teamTotals\":{")
              .Append("\"purple\":{\"round\":"); AppendRoundJson(sb, pr);
            sb.Append(",\"total\":"); AppendSessionJson(sb, pt);
            sb.Append("},\"yellow\":{\"round\":"); AppendRoundJson(sb, yr);
            sb.Append(",\"total\":"); AppendSessionJson(sb, yt);
            sb.Append("}}");
        }

        var awards = ComputeAwards();
        sb.Append(",\"awards\":[");
        for (int i = 0; i < awards.Count; i++)
        {
            if (i > 0) sb.Append(',');
            var a = awards[i];
            sb.Append("{\"title\":\"").Append(PlayerNames.EscapeJson(a.title)).Append('"')
              .Append(",\"detail\":\"").Append(PlayerNames.EscapeJson(a.detail)).Append('"')
              .Append(",\"slot\":").Append(a.slot)
              .Append(",\"team\":").Append(TeamRoster.TeamOf(a.slot))
              .Append(",\"name\":\"").Append(PlayerNames.EscapeJson(ResolveName(names, a.slot))).Append("\"}");
        }
        sb.Append("]}");
        return sb.ToString();
    }

    private string ResolveName(string[] names, int slot)
    {
        if (names != null && slot >= 0 && slot < names.Length)
        {
            string clean = PlayerNames.Sanitize(names[slot]);
            if (clean.Length > 0) return clean;
        }
        return teams ? TeamRoster.Name(slot) : (slot == 0 ? "Purple" : "Yellow");
    }

    private static void AppendRoundJson(StringBuilder sb, PlayerRoundStats r)
    {
        sb.Append("{\"hits\":").Append(r.throwHits)
          .Append(",\"ko\":").Append(r.knockedByThrow)
          .Append(",\"cars\":").Append(r.hitByCar)
          .Append(",\"pickups\":").Append(r.pickups)
          .Append(",\"curses\":").Append(r.curses).Append('}');
    }

    private static void AppendSessionJson(StringBuilder sb, PlayerSessionStats s)
    {
        sb.Append("{\"wins\":").Append(s.wins)
          .Append(",\"best\":").Append(s.bestTimeTenths)
          .Append(",\"hits\":").Append(s.throwHits)
          .Append(",\"ko\":").Append(s.knockedByThrow)
          .Append(",\"cars\":").Append(s.hitByCar)
          .Append(",\"pickups\":").Append(s.pickups)
          .Append(",\"curses\":").Append(s.curses).Append('}');
    }

    private static bool TryInt(string text, int min, int max, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;

    private static int BitCount(int mask)
    {
        int n = 0;
        for (int i = 0; i < WorldSnapshot.MaxPlayers; i++)
            if ((mask & (1 << i)) != 0) n++;
        return n;
    }
}

// Host-only stateful accumulator for a room/session.
internal sealed class MatchStatsTracker
{
    private readonly PlayerRoundStats[] current = new PlayerRoundStats[WorldSnapshot.MaxPlayers];
    private readonly PlayerSessionStats[] totals = new PlayerSessionStats[WorldSnapshot.MaxPlayers];
    private bool inRound;
    private bool extended;
    private bool teams;
    private int roundNumber;
    private int roundMask;
    private int sessionMask;

    public MatchStatsSnapshot Last { get; private set; }

    public void StartRound(int activeMask, bool extended, bool teams)
    {
        Array.Clear(current, 0, current.Length);
        this.extended = extended;
        this.teams = teams;
        roundMask = activeMask & 0xFF;
        sessionMask |= roundMask;
        inRound = true;
    }

    public void MarkActive(int slot, GrannyCharacter character)
    {
        if (slot < 0 || slot >= WorldSnapshot.MaxPlayers) return;
        totals[slot].character = (byte)character;
        if (inRound)
        {
            roundMask |= 1 << slot;
            sessionMask |= 1 << slot;
        }
    }

    public void RecordThrowKnockback(int shooterSlot, int victimSlot)
    {
        if (!inRound) return;
        if (shooterSlot >= 0 && shooterSlot < WorldSnapshot.MaxPlayers)
            current[shooterSlot].throwHits++;
        if (victimSlot >= 0 && victimSlot < WorldSnapshot.MaxPlayers)
            current[victimSlot].knockedByThrow++;
    }

    public void RecordCarHit(int victimSlot)
    {
        if (!inRound || victimSlot < 0 || victimSlot >= WorldSnapshot.MaxPlayers) return;
        current[victimSlot].hitByCar++;
    }

    public void RecordPickup(int collectorSlot)
    {
        if (!inRound || !extended || collectorSlot < 0 || collectorSlot >= WorldSnapshot.MaxPlayers) return;
        current[collectorSlot].pickups++;
    }

    public void RecordCurseCast(int casterSlot)
    {
        if (!inRound || !extended || casterSlot < 0 || casterSlot >= WorldSnapshot.MaxPlayers) return;
        current[casterSlot].curses++;
    }

    public void CancelRound()
    {
        inRound = false;
    }

    public MatchStatsSnapshot FinishRound(int winnerSlot, int winnerTeam, float crossSeconds, GrannyCharacter[] characters = null)
    {
        inRound = false;
        roundNumber++;
        int tenths = Math.Min(360000, Math.Max(1, (int)Math.Round(Math.Max(0f, crossSeconds) * 10f)));
        if (winnerSlot >= 0 && winnerSlot < WorldSnapshot.MaxPlayers)
        {
            roundMask |= 1 << winnerSlot;
            sessionMask |= 1 << winnerSlot;
            totals[winnerSlot].wins++;
            if (totals[winnerSlot].bestTimeTenths == 0 || tenths < totals[winnerSlot].bestTimeTenths)
                totals[winnerSlot].bestTimeTenths = tenths;
        }

        var snap = new MatchStatsSnapshot {
            extended = extended,
            teams = teams,
            roundNumber = roundNumber,
            winnerSlot = winnerSlot,
            winnerTeam = winnerTeam,
            crossTimeTenths = tenths,
            roundMask = roundMask,
            sessionMask = sessionMask
        };

        for (int slot = 0; slot < WorldSnapshot.MaxPlayers; slot++)
        {
            if (characters != null && slot < characters.Length && (roundMask & (1 << slot)) != 0)
                totals[slot].character = (byte)characters[slot];
            if ((roundMask & (1 << slot)) != 0)
            {
                totals[slot].throwHits += current[slot].throwHits;
                totals[slot].knockedByThrow += current[slot].knockedByThrow;
                totals[slot].hitByCar += current[slot].hitByCar;
                if (extended)
                {
                    totals[slot].pickups += current[slot].pickups;
                    totals[slot].curses += current[slot].curses;
                }
            }
            snap.round[slot] = current[slot];
            snap.session[slot] = totals[slot];
        }

        Last = snap;
        return snap;
    }
}
