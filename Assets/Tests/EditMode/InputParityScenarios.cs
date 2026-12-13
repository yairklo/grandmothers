using System;
using System.Collections.Generic;
using System.Text;
using GrannyChaos.InputCore;

namespace GrannyChaos.InputCore.Tests
{
    /// <summary>
    /// Plays the same press pattern twice, once on a simulated keyboard and once with fingers on the on-screen buttons,
    /// and records on which frames each granny steps and throws. Pure C#, used by the Unity EditMode test
    /// (InputParityTests) and by Tools~/LogicTests (dotnet run), so both run the game's real input core:
    /// TouchKeyMapper -> VirtualKeyState -> GrannyInputFrame.FromKeys.
    ///
    /// Granny model (Grandmother.cs with the scene's movementTime 0): every frame Update reads one GrannyInputFrame
    /// (GetKeyDown semantics); if any direction is down, moveDirection is set and the Move coroutine applies exactly one
    /// hop for that frame. Fire is a throw attempt on that frame (cooldown/item limits are applied identically to both
    /// sources afterwards, so they are left out).
    /// </summary>
    public static class InputParityScenarios
    {
        public enum Btn { Up = 0, Down = 1, Left = 2, Right = 3, Fire = 4 }

        public class Press
        {
            public int player;      // 1 or 2
            public Btn btn;
            public int start;       // first frame the key/finger is down
            public int frames;      // frames held (0 = pressed and released within one frame)
            public bool swipe;      // a swipe on the player's half instead of a button (keyboard: a one-frame tap)
            public bool jitter;     // finger wobbles, even across the button's edge onto a neighbour
            public bool dropEnded;  // the browser never reports the finger's Ended event (it just disappears)
        }

        public class Result
        {
            public readonly List<int>[] stepFrames = { null, new List<int>(), new List<int>() };
            public readonly List<int>[] throwFrames = { null, new List<int>(), new List<int>() };

            public int Steps(int p) { return stepFrames[p].Count; }
            public int Throws(int p) { return throwFrames[p].Count; }

            public override string ToString()
            {
                StringBuilder sb = new StringBuilder();
                for (int p = 1; p <= 2; p++)
                    sb.Append("P").Append(p).Append(": ").Append(Steps(p)).Append(" steps [").Append(string.Join(",", stepFrames[p]))
                      .Append("], ").Append(Throws(p)).Append(" throws [").Append(string.Join(",", throwFrames[p])).Append("]  ");
                return sb.ToString();
            }

            public bool SameAs(Result o)
            {
                for (int p = 1; p <= 2; p++)
                {
                    if (!Same(stepFrames[p], o.stepFrames[p]) || !Same(throwFrames[p], o.throwFrames[p])) return false;
                }
                return true;
            }

            private static bool Same(List<int> a, List<int> b)
            {
                if (a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
                return true;
            }
        }

        // ---- a 1000x500 screen with two halves; same arrangement as TouchControls (D-pad + throw per half) ----
        private const float W = 1000f, H = 500f, B = 80f; // button size

        private static void Centre(int player, Btn b, out float x, out float y)
        {
            float cx = 140f, cy = 330f;
            switch (b)
            {
                case Btn.Up: x = cx; y = cy - 84f; break;
                case Btn.Down: x = cx; y = cy + 84f; break;
                case Btn.Left: x = cx - 84f; y = cy; break;
                case Btn.Right: x = cx + 84f; y = cy; break;
                default: x = cx + 240f; y = cy + 20f; break;
            }
            if (player == 2)
            {
                if (b == Btn.Left) x = cx + 84f;
                else if (b == Btn.Right) x = cx - 84f;
                x = W - x;
            }
        }

        private static int HitKey(float x, float y)
        {
            for (int p = 1; p <= 2; p++)
                for (int b = 0; b < 5; b++)
                {
                    float cx, cy;
                    Centre(p, (Btn)b, out cx, out cy);
                    if (Math.Abs(x - cx) <= B * 0.5f && Math.Abs(y - cy) <= B * 0.5f) return Keys.ForPlayer(p)[b];
                }
            return -1;
        }

        private static int SwipeKey(float sx, float sy, float dx, float dy)
        {
            int p = sx < W * 0.5f ? 1 : 2;
            Btn d = Math.Abs(dx) > Math.Abs(dy) ? (dx > 0 ? Btn.Right : Btn.Left) : (dy > 0 ? Btn.Down : Btn.Up);
            return Keys.ForPlayer(p)[(int)d];
        }

        private static void Granny(Result r, int frame, Func<int, bool> keyDown)
        {
            for (int p = 1; p <= 2; p++)
            {
                GrannyInputFrame f = GrannyInputFrame.FromKeys(p, keyDown);
                if (f.AnyMove) r.stepFrames[p].Add(frame);
                if (f.fire) r.throwFrames[p].Add(frame);
            }
        }

        private static int KeyOf(Press p) { return Keys.ForPlayer(p.player)[(int)p.btn]; }

        /// <summary>Keyboard, modelled on Unity's documented semantics: GetKeyDown on the first frame a key is down.</summary>
        public static Result RunKeyboard(IList<Press> pattern, int frames)
        {
            Result r = new Result();
            HashSet<int> prev = new HashSet<int>(), now = new HashSet<int>(), tapped = new HashSet<int>();
            for (int f = 0; f < frames; f++)
            {
                now.Clear();
                tapped.Clear();
                foreach (Press p in pattern)
                {
                    int k = KeyOf(p);
                    // a swipe = the key tapped for one frame, on the frame the swipe is recognised (one frame after it starts)
                    int s = p.swipe ? p.start + 1 : p.start;
                    int len = p.swipe ? 1 : p.frames;
                    if (len == 0) { if (f == s) tapped.Add(k); }
                    else if (f >= s && f < s + len) now.Add(k);
                }
                HashSet<int> n = now, pv = prev, tp = tapped;
                Granny(r, f, k => (n.Contains(k) && !pv.Contains(k)) || (tp.Contains(k) && !pv.Contains(k)));
                HashSet<int> t = prev; prev = now; now = t;
            }
            return r;
        }

        /// <summary>Touch: fingers on the buttons, through the game's TouchKeyMapper and VirtualKeyState.</summary>
        public static Result RunTouch(IList<Press> pattern, int frames)
        {
            Result r = new Result();
            VirtualKeyState keys = new VirtualKeyState();
            TouchKeyMapper mapper = new TouchKeyMapper();
            List<TouchSample> samples = new List<TouchSample>();
            Random rng = new Random(1234);
            for (int f = 0; f < frames; f++)
            {
                samples.Clear();
                for (int i = 0; i < pattern.Count; i++)
                {
                    Press p = pattern[i];
                    int id = 100 + i;
                    float x, y;
                    if (p.swipe)
                    {
                        // starts in an empty spot of the player's half, moves 0.1*H per frame for 3 frames
                        x = p.player == 1 ? 300f : 700f;
                        y = 120f;
                        int k = f - p.start;
                        if (k < 0 || k > 3) continue;
                        float step = H * 0.1f * k;
                        switch (p.btn)
                        {
                            case Btn.Up: y -= step; break;
                            case Btn.Down: y += step; break;
                            case Btn.Left: x -= step; break;
                            default: x += step; break;
                        }
                        samples.Add(new TouchSample(id, x, y, k == 3));
                        continue;
                    }

                    Centre(p.player, p.btn, out x, out y);
                    if (p.frames == 0)
                    {
                        if (f == p.start) samples.Add(new TouchSample(id, x, y, true)); // began+ended in one frame
                        continue;
                    }
                    if (f < p.start || f > p.start + p.frames) continue;
                    if (p.jitter && f > p.start)
                    {
                        // wobble up to 70 % of a button: crosses onto the neighbouring button and back
                        x += (float)(rng.NextDouble() * 2 - 1) * B * 0.7f;
                        y += (float)(rng.NextDouble() * 2 - 1) * B * 0.7f;
                    }
                    bool end = f == p.start + p.frames;
                    if (end && p.dropEnded) continue; // finger just vanishes
                    samples.Add(new TouchSample(id, x, y, end));
                }
                mapper.Frame(samples, HitKey, SwipeKey, H * 0.07f, keys);
                Granny(r, f, keys.GetKeyDown);
            }
            return r;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Patterns
        // ---------------------------------------------------------------------------------------------------------

        public static Press P(int player, Btn b, int start, int frames)
        {
            return new Press { player = player, btn = b, start = start, frames = frames };
        }

        public static Dictionary<string, List<Press>> Patterns()
        {
            Dictionary<string, List<Press>> d = new Dictionary<string, List<Press>>();

            List<Press> taps = new List<Press>();
            int t = 5;
            foreach (int len in new[] { 1, 2, 3, 5, 10, 30 })
                for (int b = 0; b < 5; b++)
                {
                    taps.Add(P(1, (Btn)b, t, len));
                    taps.Add(P(2, (Btn)b, t + 1, len));
                    t += len + 4;
                }
            d["taps of every button, 1-30 frames, both players"] = taps;

            d["hold up for 4 seconds (240 frames) = one step"] = new List<Press> { P(1, Btn.Up, 10, 240), P(2, Btn.Up, 10, 240) };
            d["hold throw for 240 frames = one throw"] = new List<Press> { P(1, Btn.Fire, 10, 240), P(2, Btn.Fire, 12, 240) };

            List<Press> mash = new List<Press>();
            for (int i = 0; i < 40; i++) mash.Add(P(1 + i % 2, i % 4 < 2 ? Btn.Right : Btn.Left, 4 + i * 2, 1));
            d["mashing: a press every 2 frames"] = mash;

            d["overlapping fingers: W held while D tapped"] = new List<Press> { P(1, Btn.Up, 10, 60), P(1, Btn.Right, 20, 5), P(1, Btn.Right, 40, 5) };
            d["both players press on the same frames"] = new List<Press> { P(1, Btn.Down, 10, 3), P(2, Btn.Down, 10, 3), P(1, Btn.Fire, 20, 2), P(2, Btn.Fire, 20, 2) };
            d["quick taps shorter than a frame"] = new List<Press> { P(1, Btn.Up, 10, 0), P(2, Btn.Left, 12, 0), P(1, Btn.Fire, 14, 0) };
            d["browser drops the Ended event"] = new List<Press> { new Press { player = 1, btn = Btn.Up, start = 10, frames = 6, dropEnded = true }, P(1, Btn.Up, 30, 4) };
            d["finger wobbles across button edges while held"] = new List<Press>
            {
                new Press { player = 1, btn = Btn.Up, start = 10, frames = 90, jitter = true },
                new Press { player = 2, btn = Btn.Right, start = 15, frames = 90, jitter = true }
            };
            d["swipes"] = new List<Press>
            {
                new Press { player = 1, btn = Btn.Right, start = 10, swipe = true }, new Press { player = 2, btn = Btn.Up, start = 10, swipe = true },
                new Press { player = 1, btn = Btn.Down, start = 30, swipe = true }, new Press { player = 2, btn = Btn.Left, start = 31, swipe = true }
            };

            // a long random session: non-overlapping presses per button, random lengths and gaps
            List<Press> rnd = new List<Press>();
            Random r = new Random(42);
            for (int p = 1; p <= 2; p++)
                for (int b = 0; b < 5; b++)
                {
                    int f = r.Next(0, 20);
                    while (f < 3000)
                    {
                        int len = r.Next(1, 25);
                        rnd.Add(P(p, (Btn)b, f, len));
                        f += len + r.Next(1, 40);
                    }
                }
            d["random 3000-frame session (both players, all buttons)"] = rnd;
            return d;
        }

        public static int FramesFor(List<Press> pattern)
        {
            int end = 0;
            foreach (Press p in pattern) end = Math.Max(end, p.start + Math.Max(p.frames, 4) + 5);
            return end;
        }
    }
}
