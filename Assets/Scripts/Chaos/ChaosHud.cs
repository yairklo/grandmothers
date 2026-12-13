using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// IMGUI panels listing each player's active powers. Only added when pickups are enabled, and it draws nothing
    /// until a granny actually holds a power. There is deliberately no traffic/chaos meter, clock, label or banner.
    /// </summary>
    public class ChaosHud : MonoBehaviour
    {
        private static readonly Color PurpleTeam = new Color(0.78f, 0.55f, 1f);
        private static readonly Color YellowTeam = new Color(1f, 0.88f, 0.3f);

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            ChaosDirector d = ChaosDirector.Instance;
            GameController gc = GameController.Instance;
            if (d == null || gc == null || !gc.IsReady) return;
            if (!d.InMatch || !gc.IsGameRunning || gc.IsGameOver) return;

            Matrix4x4 old = GuiKit.Begin();
            float w = GuiKit.VirtualWidth;
            if (d.Settings.pickupsEnabled) DrawPlayerPowers(gc, w);
            GuiKit.End(old);
        }

        private void DrawPlayerPowers(GameController gc, float w)
        {
            Grandmother[] gs = gc.Grandmothers;
            for (int i = 0; i < gs.Length; i++)
            {
                Grandmother g = gs[i];
                if (g == null || g.Powers == null) continue;
                var active = g.Powers.Active;
                if (active.Count == 0) continue;

                bool left = g.Id == 1;
                float panelW = 380f, rowH = 58f;
                float x = left ? 24f : w - 24f - panelW;
                float y = 1080f - 24f - active.Count * rowH;
                Color team = left ? PurpleTeam : YellowTeam;

                GuiKit.Box(new Rect(x - 8f, y - 8f, panelW + 16f, active.Count * rowH + 12f), new Color(0.05f, 0.03f, 0.1f, 0.55f));
                GuiKit.Box(new Rect(x - 8f, y - 8f, 5f, active.Count * rowH + 12f), team);

                for (int r = 0; r < active.Count; r++)
                {
                    PowerKind k = active[r];
                    float ry = y + r * rowH;
                    Texture2D icon = ProcArt.IconTexture(k);
                    GUI.DrawTexture(new Rect(x + 4f, ry + 2f, 46f, 46f), icon, ScaleMode.ScaleToFit);

                    string title = PowerInfo.Title(k);
                    if (k == PowerKind.Shield) title += "  x" + g.Powers.ShieldHitsLeft;
                    Color tc = PowerInfo.IsCurse(k) ? new Color(1f, 0.45f, 0.4f) : Color.white;
                    GuiKit.Text(new Rect(x + 60f, ry - 4f, panelW - 60f, 30f), title, 24, tc, TextAnchor.MiddleLeft);

                    float frac = g.Powers.Fraction(k);
                    Rect bar = new Rect(x + 62f, ry + 31f, panelW - 74f, 10f);
                    GuiKit.Box(bar, new Color(0f, 0f, 0f, 0.6f));
                    Color pc = ProcArt.PowerColor(k);
                    if (g.Powers.Remaining(k) < 2f) pc = Color.Lerp(pc, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f));
                    GuiKit.Box(new Rect(bar.x, bar.y, bar.width * frac, bar.height), pc);
                }
            }
        }
    }
}
