using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Opt-in input diagnostics to compare keyboard and touch on a real device. On in the Editor and development builds,
    /// or in any WebGL build when the page URL contains "inputlog" (e.g. https://.../grandmothers/?inputlog).
    /// Shows a small overlay in the top-left corner (steps, throws and key-downs per source for each player) and logs
    /// every step/throw to the console with its frame number and input source.
    /// Off in normal builds: nothing is drawn or logged.
    /// </summary>
    public static class InputLog
    {
        private static int enabledState = -1;
        private static readonly int[] steps = new int[3], throws = new int[3];
        private static readonly int[] kbDowns = new int[3], touchDowns = new int[3];
        private static readonly string[] lastSource = { "-", "-", "-" };

        public static bool Enabled
        {
            get
            {
                if (enabledState < 0)
                {
                    string url = Application.absoluteURL ?? "";
                    enabledState = Application.isEditor || Debug.isDebugBuild || url.Contains("inputlog") ? 1 : 0;
                }
                return enabledState == 1;
            }
        }

        /// <summary>Called by KeyboardGrannyInput for each key-down it reads (source: keyboard / touch / both).</summary>
        public static void KeyDown(int player, string source)
        {
            if (player < 1 || player > 2) return;
            if (source.Contains("keyboard")) kbDowns[player]++;
            if (source.Contains("touch")) touchDowns[player]++;
            lastSource[player] = source;
        }

        public static void Step(int player, Vector3 dir)
        {
            if (!Enabled || player < 1 || player > 2) return;
            steps[player]++;
            Debug.Log("[InputLog] frame " + Time.frameCount + " P" + player + " step #" + steps[player] + " " + dir + " via " + lastSource[player]);
        }

        public static void Throw(int player)
        {
            if (!Enabled || player < 1 || player > 2) return;
            throws[player]++;
            Debug.Log("[InputLog] frame " + Time.frameCount + " P" + player + " throw #" + throws[player] + " via " + lastSource[player]);
        }

        public static void Reset()
        {
            for (int i = 0; i < 3; i++) steps[i] = throws[i] = kbDowns[i] = touchDowns[i] = 0;
        }

        public static void FrameDone() { }

        /// <summary>Draws the overlay (call from OnGUI).</summary>
        public static void DrawOverlay()
        {
            if (!Enabled || Event.current.type != EventType.Repaint) return;
            string text = "INPUT LOG (frame " + Time.frameCount + ")\n";
            for (int p = 1; p <= 2; p++)
                text += "P" + p + ": steps " + steps[p] + "  throws " + throws[p] + "  key-downs: keyboard " + kbDowns[p] + ", touch " + touchDowns[p] + "\n";
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(4, 4, 520, 64), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(10, 6, 520, 64), text);
        }
    }
}
