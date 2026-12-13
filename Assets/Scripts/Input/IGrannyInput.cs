using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// One frame of "button went down this frame" events for a granny (same semantics as Input.GetKeyDown).
    /// </summary>
    public struct GrannyInputFrame
    {
        public bool up, down, left, right, fire;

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
    }

    /// <summary>
    /// Where a granny's commands come from. Grandmother polls this once per frame, so keyboard, touch buttons
    /// or a bot are interchangeable: put any component implementing this interface on the granny's GameObject
    /// and it is used instead of the default <see cref="KeyboardGrannyInput"/>.
    /// </summary>
    public interface IGrannyInput
    {
        GrannyInputFrame Poll();
    }

    /// <summary>The original local two-player scheme: P1 (left) WASD + G, P2 (right) arrows + L.</summary>
    public class KeyboardGrannyInput : MonoBehaviour, IGrannyInput
    {
        [SerializeField] private int playerId = 1;

        public void Configure(int id)
        {
            playerId = id;
        }

        public GrannyInputFrame Poll()
        {
            GrannyInputFrame f = new GrannyInputFrame();
            if (playerId == 1)
            {
                f.up = Input.GetKeyDown(KeyCode.W);
                f.down = Input.GetKeyDown(KeyCode.S);
                f.right = Input.GetKeyDown(KeyCode.D);
                f.left = Input.GetKeyDown(KeyCode.A);
                f.fire = Input.GetKeyDown(KeyCode.G);
            }
            else
            {
                f.up = Input.GetKeyDown(KeyCode.UpArrow);
                f.down = Input.GetKeyDown(KeyCode.DownArrow);
                f.right = Input.GetKeyDown(KeyCode.RightArrow);
                f.left = Input.GetKeyDown(KeyCode.LeftArrow);
                f.fire = Input.GetKeyDown(KeyCode.L);
            }
            return f;
        }
    }

    /// <summary>
    /// Plumbing for touch buttons or a bot: call PressUp()/PressFire()/... from anywhere (UI button, AI script);
    /// the presses are delivered on the granny's next Poll. Not used by default.
    /// </summary>
    public class VirtualGrannyInput : MonoBehaviour, IGrannyInput
    {
        private GrannyInputFrame pending;

        public void PressUp() { pending.up = true; }
        public void PressDown() { pending.down = true; }
        public void PressLeft() { pending.left = true; }
        public void PressRight() { pending.right = true; }
        public void PressFire() { pending.fire = true; }

        public GrannyInputFrame Poll()
        {
            GrannyInputFrame f = pending;
            pending = new GrannyInputFrame();
            return f;
        }
    }
}
