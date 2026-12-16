namespace GrannyChaos
{
    /// <summary>
    /// Watches the frame time and asks for the cheaper night (no haze layer, no insects) when the night itself makes the
    /// game slow: under 40 frames per second for a while, and clearly slower than the day was. It stays so for the session.
    /// </summary>
    internal sealed class NightPace
    {
        private const float Slow = 0.025f, Worse = 1.2f, Window = 2f;
        private const int WindowsNeeded = 2;
        private float day, sum, seconds;
        private int frames, slowWindows;
        private float held = -1f;
        private bool slow;

        internal bool Cheap { get { return held >= 0f ? held > 0.5f : slow; } }

        internal void Hold(float cheap) { held = cheap; }

        internal void Count(float frame, bool night)
        {
            if (slow || frame <= 0f || frame > 0.25f) return; // a pause or a hidden tab says nothing
            if (!night)
            {
                day = day == 0f ? frame : day + (frame - day) * 0.02f;
                sum = seconds = 0f;
                frames = slowWindows = 0;
                return;
            }
            sum += frame;
            seconds += frame;
            frames++;
            if (seconds < Window) return;
            float average = sum / frames;
            slowWindows = average > Slow && (day == 0f || average > day * Worse) ? slowWindows + 1 : 0;
            slow = slowWindows >= WindowsNeeded;
            sum = seconds = 0f;
            frames = 0;
        }
    }
}
