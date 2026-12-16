using System;

// Who a granny is. The number travels in snapshots and in the page's picker, so keep the order.
internal enum GrannyCharacter : byte { Shoshana, Zelda, Rosa, Pnina, Mazal, Tzipora }

// What makes a character different in an Extended round. Classic only shows the looks and never
// creates one. Each power works by itself, without a button. Kept free of UnityEngine, so that
// Tools~/LogicTests and the balance simulation in Tools~/BotTests run the same numbers as the game.
internal sealed class CharacterPower
{
    public const int Count = 6;

    public const float ShoshanaPickups = 1.5f;  // good pickups last longer
    public const float ZeldaEvery = 8f, ZeldaHop = 2f; // every so many seconds, the next hop is this long
    public const float RosaArrow = 0.75f, RosaWindow = 70f; // her aim arrow slows down within so many degrees of a rival
    public const int PninaEvery = 3;             // every third throw is a pair
    public const float PninaSpread = 14f;        // degrees between the two: 7 to each side of the aim
    public const float PninaCooldown = 1.15f;
    public const int MazalRenews = 2;            // a new helmet: 0 only next round, 1 after a throw sent her back, 2 after any knock-back
    public const float MazalEvery = 0f;         // and also this many seconds after it broke, 0 for never
    public const float TziporaRecovery = 0.6f;   // back on her feet in 1.2 seconds instead of 2

    public GrannyCharacter Who { get; private set; }
    private float caneIn;
    private int throws;
    private bool helmet;
    private float helmetIn;

    public CharacterPower(GrannyCharacter who) { Reset(who); }

    // A new round, or a new character between rounds.
    public void Reset(GrannyCharacter who)
    {
        Who = who;
        caneIn = ZeldaEvery;
        throws = 0;
        helmet = who == GrannyCharacter.Mazal;
    }

    public void Tick(float seconds)
    {
        if (caneIn > 0) caneIn -= seconds;
        if (helmetIn > 0 && (helmetIn -= seconds) <= 0) helmet = Who == GrannyCharacter.Mazal;
    }

    // Something got through and sent her back, a throw or a car.
    public void Knocked(bool thrown)
    {
        if (Who == GrannyCharacter.Mazal && (MazalRenews == 2 || MazalRenews == 1 && thrown)) helmet = true;
    }

    public float PickupFactor => Who == GrannyCharacter.Shoshana ? ShoshanaPickups : 1;
    public float ArrowFactor(float degreesOff) => Who == GrannyCharacter.Rosa && degreesOff <= RosaWindow ? RosaArrow : 1;
    public float RecoveryFactor => Who == GrannyCharacter.Tzipora ? TziporaRecovery : 1;
    public float CooldownFactor => Who == GrannyCharacter.Pnina ? PninaCooldown : 1;

    private bool CaneReady => Who == GrannyCharacter.Zelda && caneIn <= 0;

    // How far the next hop goes. A speed pickup and the cane don't multiply: the longer one counts.
    public float Hop(float pickup) => CaneReady ? Math.Max(pickup, ZeldaHop) : pickup;

    // She hopped. The cane is spent only if it made the hop longer.
    public void Hopped(float pickup)
    {
        if (CaneReady && pickup < ZeldaHop) caneIn = ZeldaEvery;
    }

    // How many things fly in the next throw. A fan from a pickup goes out as it is, and keeps the pair for later.
    public int Throws(int pickup) => pickup > 1 ? pickup : PairNext ? 2 : 1;
    private bool PairNext => Who == GrannyCharacter.Pnina && throws % PninaEvery == PninaEvery - 1;

    public void Threw(int pickup) { if (pickup <= 1) throws++; }

    // A car hit her and no shield took it. True once a round, for the helmet.
    public bool TryHelmet()
    {
        if (!helmet) return false;
        helmet = false;
        helmetIn = MazalEvery;
        return true;
    }

    // The small sign next to her: the cane is charged, the next throw is a pair, the helmet is still good.
    public bool Ready => CaneReady || PairNext || helmet;
}

// A player's byte in a snapshot: who she is, and whether the sign next to her shows.
internal static class CharacterByte
{
    private const int Sign = 8;

    public static byte Pack(GrannyCharacter who, bool ready) => (byte)((int)who | (ready ? Sign : 0));
    public static GrannyCharacter Who(byte packed) => Valid(packed & (Sign - 1));
    public static bool Ready(byte packed) => (packed & Sign) != 0;

    // Numbers come from a page or another device. An unknown one is the original granny.
    public static GrannyCharacter Valid(int number) =>
        number > 0 && number < CharacterPower.Count ? (GrannyCharacter)number : GrannyCharacter.Shoshana;
}

// Who plays whom. Everyone asks for a character. Two on the same team never get the same one.
internal static class CharacterPicks
{
    // taken[i]: the character slot i plays now. Slots of one side are two apart (see TeamRoster).
    public static GrannyCharacter Resolve(int slot, GrannyCharacter wish, GrannyCharacter[] taken, int mask, bool teams)
    {
        if (!teams || Free(slot, wish, taken, mask)) return wish;
        if (Free(slot, taken[slot], taken, mask)) return taken[slot];
        for (int i = 0; i < CharacterPower.Count; i++)
            if (Free(slot, (GrannyCharacter)i, taken, mask)) return (GrannyCharacter)i;
        return wish;
    }

    private static bool Free(int slot, GrannyCharacter who, GrannyCharacter[] taken, int mask)
    {
        for (int mate = slot % 2; mate < taken.Length; mate += 2)
            if (mate != slot && (mask & (1 << mate)) != 0 && taken[mate] == who) return false;
        return true;
    }
}
