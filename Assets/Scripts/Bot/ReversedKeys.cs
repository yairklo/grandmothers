// The "backwards" curse. Shared by GrannyPowers, which flips the victim's
// presses, and by the bot, which learns to press the opposite way.
internal static class ReversedKeys
{
    public static GrannyButtons Flip(GrannyButtons keys)
    {
        GrannyButtons flipped = keys & GrannyButtons.Fire;
        if ((keys & GrannyButtons.Up) != 0) flipped |= GrannyButtons.Down;
        if ((keys & GrannyButtons.Down) != 0) flipped |= GrannyButtons.Up;
        if ((keys & GrannyButtons.Right) != 0) flipped |= GrannyButtons.Left;
        if ((keys & GrannyButtons.Left) != 0) flipped |= GrannyButtons.Right;
        return flipped;
    }
}
