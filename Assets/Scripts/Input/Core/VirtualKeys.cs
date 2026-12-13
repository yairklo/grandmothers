using System.Collections.Generic;

// Engine-independent input core (no UnityEngine reference; own assembly GrannyInputCore so the EditMode tests and the
// dotnet test runner in Tools~/LogicTests can use the exact same code the game runs).
namespace GrannyChaos.InputCore
{
    /// <summary>
    /// Key ids used by the game. The values are UnityEngine.KeyCode's numeric values (checked at start-up by GameKeys),
    /// so a touch button "holds" the very same key the keyboard does.
    /// </summary>
    public static class Keys
    {
        public const int Space = 32, Escape = 27;
        public const int A = 97, D = 100, G = 103, L = 108, S = 115, W = 119;
        public const int UpArrow = 273, DownArrow = 274, RightArrow = 275, LeftArrow = 276;

        /// <summary>Keys of a player (1 = left/purple: WASD + G, 2 = right/yellow: arrows + L): up, down, left, right, fire.</summary>
        public static int[] ForPlayer(int playerId)
        {
            return playerId == 1
                ? new[] { W, S, A, D, G }
                : new[] { UpArrow, DownArrow, LeftArrow, RightArrow, L };
        }
    }

    /// <summary>One frame of "button went down this frame" events for a granny (same semantics as Input.GetKeyDown).</summary>
    public struct GrannyInputFrame
    {
        public bool up, down, left, right, fire;

        public bool AnyMove { get { return up || down || left || right; } }

        /// <summary>Returns the frame with up/down and left/right swapped (reverse-controls curse).</summary>
        public static GrannyInputFrame Reversed(GrannyInputFrame f)
        {
            GrannyInputFrame r = f;
            r.up = f.down;
            r.down = f.up;
            r.left = f.right;
            r.right = f.left;
            return r;
        }

        /// <summary>
        /// The one mapping from keys to a granny's commands, used for keyboard and touch alike. keyDown is
        /// GameKeys.GetKeyDown in the game (Unity keyboard OR virtual keys).
        /// </summary>
        public static GrannyInputFrame FromKeys(int playerId, System.Func<int, bool> keyDown)
        {
            int[] k = Keys.ForPlayer(playerId);
            GrannyInputFrame f = new GrannyInputFrame();
            f.up = keyDown(k[0]);
            f.down = keyDown(k[1]);
            f.left = keyDown(k[2]);
            f.right = keyDown(k[3]);
            f.fire = keyDown(k[4]);
            return f;
        }
    }

    /// <summary>
    /// Virtual keys with exactly Unity's keyboard semantics: GetKey is true while held; GetKeyDown is true only on the
    /// first frame a key is held after a frame where it was not (holding = one key-down, however long).
    /// Call <see cref="BeginFrame"/> once per frame, before anything reads it, with the keys held this frame.
    /// </summary>
    public sealed class VirtualKeyState
    {
        private HashSet<int> prev = new HashSet<int>(), now = new HashSet<int>();
        private readonly List<int> pendingTaps = new List<int>();

        /// <summary>Frames processed so far (for logs).</summary>
        public int Frame { get; private set; }

        /// <summary>
        /// Queue a one-frame key tap (held for exactly one frame, then released), e.g. for a swipe. If the key is held
        /// on the previous frame the tap waits until it has been released for a frame, so it is always a real key-down.
        /// </summary>
        public void Tap(int key)
        {
            pendingTaps.Add(key);
        }

        public void BeginFrame(IEnumerable<int> heldThisFrame)
        {
            HashSet<int> t = prev;
            prev = now;
            now = t;
            now.Clear();
            if (heldThisFrame != null)
                foreach (int k in heldThisFrame) now.Add(k);
            for (int i = 0; i < pendingTaps.Count; i++)
            {
                int k = pendingTaps[i];
                if (prev.Contains(k) || now.Contains(k)) continue; // would not be a fresh key-down: keep waiting
                now.Add(k);
                pendingTaps.RemoveAt(i);
                i--;
            }
            Frame++;
        }

        public bool GetKey(int key) { return now.Contains(key); }

        public bool GetKeyDown(int key) { return now.Contains(key) && !prev.Contains(key); }

        public bool AnyKeyDown
        {
            get
            {
                foreach (int k in now)
                    if (!prev.Contains(k)) return true;
                return false;
            }
        }

        public void Clear()
        {
            prev.Clear();
            now.Clear();
            pendingTaps.Clear();
        }
    }

    /// <summary>One active touch as seen this frame (screen pixels, IMGUI orientation: y grows downwards).</summary>
    public struct TouchSample
    {
        public int fingerId;
        public float x, y;
        /// <summary>True for Ended/Canceled.</summary>
        public bool released;

        public TouchSample(int fingerId, float x, float y, bool released)
        {
            this.fingerId = fingerId;
            this.x = x;
            this.y = y;
            this.released = released;
        }
    }

    /// <summary>
    /// Turns touches into held virtual keys like fingers on a keyboard. A finger is bound to the key under it when it is
    /// first seen and holds that key until it lifts. Touch phases are NOT used to detect presses (some browsers report
    /// "Began" on several frames); a finger is new only if its id was not present on the previous frame. A finger that
    /// starts on no key can swipe: once it moves far enough it taps the direction key once (one key-down, like a
    /// quick key press).
    /// </summary>
    public sealed class TouchKeyMapper
    {
        /// <summary>Returns the key at a screen point, or -1.</summary>
        public delegate int HitTest(float x, float y);

        /// <summary>Returns the key for a swipe from a start point by (dx, dy) (y down), or -1.</summary>
        public delegate int SwipeKey(float startX, float startY, float dx, float dy);

        private class Finger
        {
            public int key;
            public float sx, sy;
            public bool swiped;
        }

        private readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
        private readonly HashSet<int> seen = new HashSet<int>();
        private readonly List<int> gone = new List<int>();
        private readonly List<int> held = new List<int>();

        /// <summary>Process this frame's touches, then feed <paramref name="keys"/>.BeginFrame. Call once per frame.</summary>
        public void Frame(IList<TouchSample> touches, HitTest hit, SwipeKey swipe, float swipeDistance, VirtualKeyState keys)
        {
            held.Clear();
            seen.Clear();
            for (int i = 0; touches != null && i < touches.Count; i++)
            {
                TouchSample t = touches[i];
                seen.Add(t.fingerId);
                Finger f;
                if (!fingers.TryGetValue(t.fingerId, out f))
                {
                    int k = hit != null ? hit(t.x, t.y) : -1;
                    if (t.released)
                    {
                        // Touched and lifted within one frame: still one press, like a very quick key tap.
                        if (k >= 0) keys.Tap(k);
                        continue;
                    }
                    f = new Finger { key = k, sx = t.x, sy = t.y };
                    fingers[t.fingerId] = f;
                }

                if (f.key >= 0)
                {
                    if (!t.released) held.Add(f.key); // like a key: up on the frame the finger lifts
                }
                else if (!f.swiped && swipe != null)
                {
                    float dx = t.x - f.sx, dy = t.y - f.sy;
                    if (dx * dx + dy * dy >= swipeDistance * swipeDistance)
                    {
                        f.swiped = true; // one swipe = one key tap
                        int k = swipe(f.sx, f.sy, dx, dy);
                        if (k >= 0) keys.Tap(k);
                    }
                }
                if (t.released) fingers.Remove(t.fingerId);
            }

            // Fingers that vanished without an Ended event are released too.
            gone.Clear();
            foreach (int id in fingers.Keys)
                if (!seen.Contains(id)) gone.Add(id);
            for (int i = 0; i < gone.Count; i++) fingers.Remove(gone[i]);

            keys.BeginFrame(held);
        }

        public void Reset()
        {
            fingers.Clear();
        }
    }
}
