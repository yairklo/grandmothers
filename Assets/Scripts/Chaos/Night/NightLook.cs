using System;

namespace GrannyChaos
{
    /// <summary>
    /// The colours of the day: key looks over the cycle position, blended in between. No UnityEngine on purpose, so it can
    /// be tested outside the editor (Tools~/LogicTests). The numbers come from Docs~/night/nightmock.py (see spec.md).
    /// </summary>
    public sealed class NightLook
    {
        // Where each value starts in a key. Colours are three numbers, W and E are the left and right edge of the board.
        public const int
            GroundW = 0, GroundE = 3, ActorW = 6, ActorE = 9, Haze = 12, Shadow = 15, ShadowTint = 18, Lift = 21,
            Bush = 24, Rim = 27, Water = 30, Glint = 33, Night = 36, LampsUp = 37, Window = 38, Lamp = 39,
            RimK = 40, Contact = 41, Moon = 42, Sun = 43, MoonY = 44, SunY = 45,
            Count = 46;

        /// <summary>From the last to the first of these the picture is the original one, with nothing of the night in it.</summary>
        public const float DayEnds = 0.13f, DayStarts = 0.95f;

        private static readonly float[] Times = { 0, .13f, .22f, .29f, .35f, .42f, .74f, .8f, .87f, .95f, 1 };

        // Shadow: direction x, y per unit of height, strength.
        private static readonly float[][] Keys =
        {
            new[] { // 0.00 Day
                1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 1, -.2f, 0, .6f, .52f, .8f, 0, 0, 0, 1, 1, 1,
                .549f, .69f, 1, 0, 0, 0, 1, .839f, .471f, 0, 0, 0, 0, 0, 0, 0, 0, 14, -5
            },
            new[] { // 0.13 Day
                1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 1, -.2f, 0, .6f, .52f, .8f, 0, 0, 0, 1, 1, 1,
                .549f, .69f, 1, 0, 0, 0, 1, .839f, .471f, 0, 0, 0, 0, 0, 0, 0, 0, 14, -5
            },
            new[] { // 0.22 Golden hour
                1.13f, .95f, .9f, .98f, .82f, .92f, 1.14f, 1, .88f, 1.02f, .92f, .95f, .035f, .005f, .01f,
                1.7f, -.3f, .8f, .62f, .55f, .86f, 0, 0, 0, 1, 1, 1, .549f, .69f, 1, 0, 0, 0, 1, .847f, .471f, 0, 0,
                0, 0, 0, 0, 0, 1, 14, -13
            },
            new[] { // 0.29 Rose
                .98f, .73f, .84f, .62f, .5f, .8f, 1.1f, .86f, .88f, .96f, .8f, .98f, .05f, .005f, .04f,
                2.6f, -.4f, .55f, .56f, .5f, .86f, .04f, .08f, .08f, 1, 1, 1, 1, .667f, .627f, 0, 0, 0,
                1, .588f, .51f, .3f, .75f, .6f, .6f, .2f, .2f, 0, 1, 14, -21
            },
            new[] { // 0.35 Dusk
                .56f, .44f, .68f, .32f, .29f, .56f, 1, .8f, .96f, .9f, .78f, 1.02f, .035f, 0, .04f, 2.8f, -.4f, 0,
                .6f, .52f, .8f, .04f, .08f, .08f, 1, 1, 1, .941f, .588f, .784f, .059f, .024f, .055f, 1, .51f, .549f,
                .75f, 1, .95f, 1, .6f, .35f, 0, 0, 24, -26
            },
            new[] { // 0.42 Night
                .22f, .23f, .44f, .22f, .23f, .44f, .86f, .78f, 1.02f, .86f, .78f, 1.02f, 0, 0, 0, 0, 0, 0,
                .471f, .431f, .667f, .05f, .1f, .1f, .95f, 1.08f, .9f, .549f, .69f, 1, .025f, .056f, .119f,
                1, .839f, .471f, 1, 1, .95f, 1, .85f, .45f, 1, 0, 21, 14
            },
            new[] { // 0.74 Night
                .22f, .23f, .44f, .22f, .23f, .44f, .86f, .78f, 1.02f, .86f, .78f, 1.02f, 0, 0, 0, 0, 0, 0,
                .471f, .431f, .667f, .05f, .1f, .1f, .95f, 1.08f, .9f, .549f, .69f, 1, .025f, .056f, .119f,
                1, .839f, .471f, 1, 1, .95f, 1, .85f, .45f, 1, 0, -19, 14
            },
            new[] { // 0.80 Before dawn
                .36f, .38f, .62f, .62f, .48f, .68f, .88f, .82f, 1.04f, 1, .86f, .98f, .02f, .015f, .045f,
                -2.6f, -.4f, 0, .6f, .52f, .8f, .04f, .09f, .09f, 1, 1, 1, 1, .667f, .745f, .035f, .031f, .067f,
                1, .706f, .667f, .6f, 1, .8f, 1, .6f, .3f, 0, 0, -22, 22
            },
            new[] { // 0.87 Dawn
                .76f, .74f, .96f, 1.1f, .86f, .84f, .94f, .9f, 1.04f, 1.1f, .96f, .92f, .04f, .025f, .045f,
                -1.9f, -.3f, .6f, .62f, .62f, .92f, .03f, .07f, .07f, 1, 1, 1, .549f, .69f, 1, 0, 0, 0,
                1, .808f, .667f, .12f, .6f, .3f, .3f, 0, 0, 0, 1, 14, 15
            },
            new[] { // 0.95 Day
                1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, -1, -.2f, 0, .6f, .52f, .8f, 0, 0, 0, 1, 1, 1,
                .549f, .69f, 1, 0, 0, 0, 1, .839f, .471f, 0, 0, 0, 0, 0, 0, 0, 0, 14, 8
            },
            new[] { // 1.00 Day
                1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, -1, -.2f, 0, .6f, .52f, .8f, 0, 0, 0, 1, 1, 1,
                .549f, .69f, 1, 0, 0, 0, 1, .839f, .471f, 0, 0, 0, 0, 0, 0, 0, 0, 14, 8
            }
        };

        private readonly float[] values = new float[Count];

        public float this[int index] { get { return values[index]; } }

        public static bool IsDay(float position)
        {
            return position <= DayEnds || position >= DayStarts;
        }

        public void Set(float position)
        {
            float t = position - (float)Math.Floor(position);
            int i = 0;
            while (i < Times.Length - 2 && t > Times[i + 1]) i++;
            float f = (t - Times[i]) / (Times[i + 1] - Times[i]);
            float[] a = Keys[i], b = Keys[i + 1];
            // The moon drifts evenly all night. Everything else eases from key to key.
            if (a[Moon] < 1f || b[Moon] < 1f) f = f * f * (3f - 2f * f);
            for (int k = 0; k < Count; k++) values[k] = a[k] + (b[k] - a[k]) * f;
        }
    }
}
