using GrannyChaos.InputCore;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// The one place the game reads keys from: the physical keyboard (UnityEngine.Input) OR the virtual keys held by
    /// on-screen touch buttons. Both have identical semantics (GetKeyDown = first frame held, once per press, holding
    /// does not repeat), so a touch press/hold produces exactly the events of pressing/holding the same key.
    /// The virtual keys are advanced once per frame by <see cref="TouchControls"/>, which runs before all game scripts.
    /// </summary>
    public static class GameKeys
    {
        public static readonly VirtualKeyState Virtual = new VirtualKeyState();

        static GameKeys()
        {
            // The pure input core uses KeyCode's numeric values; make sure they agree.
            Debug.Assert((int)KeyCode.W == Keys.W && (int)KeyCode.A == Keys.A && (int)KeyCode.S == Keys.S && (int)KeyCode.D == Keys.D
                         && (int)KeyCode.G == Keys.G && (int)KeyCode.L == Keys.L && (int)KeyCode.Space == Keys.Space
                         && (int)KeyCode.Escape == Keys.Escape && (int)KeyCode.UpArrow == Keys.UpArrow
                         && (int)KeyCode.DownArrow == Keys.DownArrow && (int)KeyCode.LeftArrow == Keys.LeftArrow
                         && (int)KeyCode.RightArrow == Keys.RightArrow, "[GameKeys] KeyCode values changed");
        }

        public static bool GetKey(KeyCode k)
        {
            return Input.GetKey(k) || Virtual.GetKey((int)k);
        }

        public static bool GetKeyDown(KeyCode k)
        {
            return Input.GetKeyDown(k) || Virtual.GetKeyDown((int)k);
        }

        public static bool GetKeyDown(int k)
        {
            return Input.GetKeyDown((KeyCode)k) || Virtual.GetKeyDown(k);
        }

        /// <summary>Same as Input.anyKeyDown, plus virtual keys.</summary>
        public static bool AnyKeyDown
        {
            get { return Input.anyKeyDown || Virtual.AnyKeyDown; }
        }

        /// <summary>Which source produced a key-down this frame (for the input log).</summary>
        public static string SourceOf(int k)
        {
            bool kb = Input.GetKeyDown((KeyCode)k), v = Virtual.GetKeyDown(k);
            return kb && v ? "keyboard+touch" : (kb ? "keyboard" : (v ? "touch" : "-"));
        }
    }
}
