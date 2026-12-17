using System;

internal enum TeamPick : byte { Random, Choose }

// Team rooms: purple and yellow, up to four grannies each. Even snapshot slots
// are purple and odd slots yellow, so slots 0 and 1 stay the scene's original
// grannies and a free-for-all frame is a team frame with only those two.
// The host owns the roster. Guests only see its occupied slots, as a snapshot mask.
internal sealed class TeamRoster
{
    public const int Slots = WorldSnapshot.MaxPlayers, PerTeam = Slots / 2;
    public const int Host = 0, Purple = 1, Yellow = 2, Free = -1, Bot = -2;

    private readonly int[] owner = new int[Slots];
    private readonly bool[] botSeat = new bool[Slots]; // the host put a bot here: it plays whenever no person does
    private readonly Func<int, int> random;
    public TeamPick Mode { get; }

    // random(n) returns 0..n-1 and only breaks ties between equal teams.
    public TeamRoster(TeamPick mode, Func<int, int> random)
    {
        Mode = mode;
        this.random = random;
        for (int i = 0; i < Slots; i++) owner[i] = Free;
        owner[0] = Host; // the room's creator starts as purple
    }

    public static int TeamOf(int slot) => slot % 2 == 0 ? Purple : Yellow;
    public static string Name(int slot) => (TeamOf(slot) == Purple ? "P" : "Y") + (slot / 2 + 1);

    public static int Count(int mask, int team)
    {
        int count = 0;
        for (int slot = team - 1; slot < Slots; slot += 2)
            if ((mask & (1 << slot)) != 0) count++;
        return count;
    }

    // A player on `current` (or Free) may move to `team` if it ends up with at
    // most four grannies and at most one more than the other team. A bot there
    // always makes way.
    public static bool CanPick(int mask, int current, int team, int bots = 0)
    {
        if (team != Purple && team != Yellow) return false;
        if (current != Free && TeamOf(current) == team) return false;
        if (Count(bots, team) > 0) return true;
        int mine = Count(mask, team) + 1;
        int other = Count(mask, 3 - team) - (current == Free ? 0 : 1);
        return mine <= PerTeam && mine - other <= 1;
    }

    public int Mask
    {
        get
        {
            int mask = 0;
            for (int i = 0; i < Slots; i++)
                if (owner[i] != Free) mask |= 1 << i;
            return mask;
        }
    }

    public int Bots
    {
        get
        {
            int mask = 0;
            for (int i = 0; i < Slots; i++)
                if (owner[i] == Bot) mask |= 1 << i;
            return mask;
        }
    }

    // The lobby's buttons. Bots may make the sides uneven: that's up to the host.
    public bool AddBot(int team)
    {
        if (team != Purple && team != Yellow) return false;
        int slot = First(team, Free);
        if (slot == Free) return false;
        owner[slot] = Bot;
        return botSeat[slot] = true;
    }

    public bool RemoveBot(int slot)
    {
        if (slot < 0 || slot >= Slots || owner[slot] != Bot) return false;
        owner[slot] = Free;
        botSeat[slot] = false;
        return true;
    }

    public void FillWithBots()
    {
        while (AddBot(Purple) | AddBot(Yellow)) { }
    }

    public void RemoveBots()
    {
        for (int slot = 0; slot < Slots; slot++)
        {
            if (owner[slot] == Bot) owner[slot] = Free;
            botSeat[slot] = false;
        }
    }

    public bool CanStart => Count(Mask, Purple) > 0 && Count(Mask, Yellow) > 0;
    public int OwnerOf(int slot) => owner[slot];
    public int SlotOf(int member) => Array.IndexOf(owner, member);

    // Random rooms seat a newcomer on the smaller team at once, or with bots
    // around on the team with fewer people. Choose rooms leave them unseated
    // until they pick a side. Returns the slot or Free.
    public int Join(int member)
    {
        if (SlotOf(member) != Free || Mode == TeamPick.Choose) return SlotOf(member);
        int bots = Bots, mask = Mask & ~bots, purple = Count(mask, Purple), yellow = Count(mask, Yellow);
        int team = purple < yellow ? Purple : yellow < purple ? Yellow : random(2) == 0 ? Purple : Yellow;
        int slot = Seat(member, team);
        return slot == Free && bots != 0 ? Seat(member, 3 - team) : slot;
    }

    public int Pick(int member, int team)
    {
        int current = SlotOf(member);
        if (!CanPick(Mask, current, team, Bots)) return Free;
        int bot = First(team, Bot);
        if (current == Free || bot == Free)
        {
            if (current != Free) Vacate(current);
            return Seat(member, team);
        }
        // Changing places with a bot keeps both teams as they are.
        owner[current] = Bot;
        owner[bot] = member;
        botSeat[bot] = botSeat[current];
        botSeat[current] = true;
        return bot;
    }

    public int Leave(int member)
    {
        int slot = SlotOf(member);
        if (slot != Free) Vacate(slot);
        return slot;
    }

    // The bot someone replaced comes back when they go.
    private void Vacate(int slot) => owner[slot] = botSeat[slot] ? Bot : Free;

    private int First(int team, int who)
    {
        for (int slot = team - 1; slot < Slots; slot += 2)
            if (owner[slot] == who) return slot;
        return Free;
    }

    private int Seat(int member, int team)
    {
        int slot = First(team, Bot);
        if (slot == Free) slot = First(team, Free);
        if (slot != Free) owner[slot] = member;
        return slot;
    }

    // Host to one guest: "Seat:R3" (random room, slot 3), "Seat:C-1" (choose a side).
    public static string SeatMessage(TeamPick mode, int slot) =>
        "Seat:" + (mode == TeamPick.Choose ? "C" : "R") + slot;

    public static bool TryParseSeat(string data, out TeamPick mode, out int slot)
    {
        mode = TeamPick.Random;
        slot = Free;
        if (data.Length < 7 || data.Length > 8 || !data.StartsWith("Seat:", StringComparison.Ordinal)) return false;
        char kind = data[5];
        if (kind != 'R' && kind != 'C') return false;
        mode = kind == 'C' ? TeamPick.Choose : TeamPick.Random;
        string number = data.Substring(6);
        if (number == "-1") return mode == TeamPick.Choose;
        if (number.Length != 1 || number[0] < '0' || number[0] >= '0' + Slots) return false;
        slot = number[0] - '0';
        return true;
    }
}
