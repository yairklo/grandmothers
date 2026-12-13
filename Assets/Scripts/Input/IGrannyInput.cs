using GrannyChaos.InputCore;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Where a granny's commands come from. Grandmother polls this once per frame, so keyboard, touch buttons
    /// or a bot are interchangeable: put any component implementing this interface on the granny's GameObject
    /// and it is used instead of the default <see cref="KeyboardGrannyInput"/>.
    /// </summary>
    public interface IGrannyInput
    {
        GrannyInputFrame Poll();
    }

    /// <summary>
    /// The original local two-player scheme: P1 (left) WASD + G, P2 (right) arrows + L, read with GetKeyDown exactly like
    /// the original Grandmother.cs. Keys come from <see cref="GameKeys"/>, so the on-screen touch buttons (which hold
    /// these same keys) go through this very code path.
    /// </summary>
    public class KeyboardGrannyInput : MonoBehaviour, IGrannyInput
    {
        [SerializeField] private int playerId = 1;

        public void Configure(int id)
        {
            playerId = id;
        }

        public int PlayerId { get { return playerId; } }

        public GrannyInputFrame Poll()
        {
            GrannyInputFrame f = GrannyInputFrame.FromKeys(playerId, GameKeys.GetKeyDown);
            if (InputLog.Enabled && (f.AnyMove || f.fire))
            {
                int[] keys = Keys.ForPlayer(playerId);
                for (int i = 0; i < keys.Length; i++)
                    if (GameKeys.GetKeyDown(keys[i])) InputLog.KeyDown(playerId, GameKeys.SourceOf(keys[i]));
            }
            return f;
        }
    }

    /// <summary>
    /// Plumbing for touch buttons or a bot: call PressUp()/PressFire()/... from anywhere (UI button, AI script);
    /// the presses are delivered on the granny's next Poll. Not used by default (touch goes through GameKeys instead).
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

    /// <summary>Combines several input sources (e.g. keyboard + touch): a press from any of them counts.</summary>
    public class MergedGrannyInput : IGrannyInput
    {
        private readonly IGrannyInput[] parts;

        public MergedGrannyInput(params IGrannyInput[] parts)
        {
            this.parts = parts;
        }

        public GrannyInputFrame Poll()
        {
            GrannyInputFrame f = new GrannyInputFrame();
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null) continue;
                GrannyInputFrame p = parts[i].Poll(); // poll every part so each one clears its own presses
                f.up |= p.up;
                f.down |= p.down;
                f.left |= p.left;
                f.right |= p.right;
                f.fire |= p.fire;
            }
            return f;
        }
    }
}
