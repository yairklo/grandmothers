using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Minimal IMGUI HUD: a small panel in each player's bottom corner (top corner on touch devices) listing that granny's active powers (badge icon +
    /// timer bar, no text), drawn with the restyled panel and timer-bar art at an integer pixel scale. Nothing is drawn
    /// while a granny holds no power, and there is deliberately no traffic/chaos meter, clock, label or banner.
    /// Only added when pickups are enabled. Falls back to flat boxes and procedural icons if the art is missing.
    /// </summary>
    public class ChaosHud : MonoBehaviour
    {
        private static readonly Color PurpleTeam = new Color32(177, 169, 219, 255);
        private static readonly Color YellowTeam = new Color32(255, 235, 18, 255);

        // Layout in art pixels (multiplied by GuiKit.PixelScale).
        private const int Margin = 16, PadLeft = 16, PadRight = 12, PadY = 10, Icon = 64, Gap = 6, BarW = 140, BarH = 16, RowH = 64;

        private Sprite panelPurple, panelYellow, timerBar;

        private void Awake()
        {
            panelPurple = ArtKit.Get(ArtKit.PanelPurple);
            panelYellow = ArtKit.Get(ArtKit.PanelYellow);
            timerBar = ArtKit.Get(ArtKit.TimerBar);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            ChaosDirector d = ChaosDirector.Instance;
            GameController gc = GameController.Instance;
            if (d == null || gc == null || !gc.IsReady) return;
            if (!d.InMatch || !gc.IsGameRunning || gc.IsGameOver || !d.Settings.pickupsEnabled) return;

            Grandmother[] gs = gc.Grandmothers;
            for (int i = 0; i < gs.Length; i++)
                if (gs[i] != null && gs[i].Powers != null && gs[i].Powers.Active.Count > 0) DrawPanel(gs[i]);
        }

        private void DrawPanel(Grandmother g)
        {
            var active = g.Powers.Active;
            int u = GuiKit.PixelScale;
            bool left = g.Id == 1; // purple granny on the left, yellow on the right
            float w = (PadLeft + Icon + Gap + BarW + PadRight) * u;
            float h = (PadY * 2 + active.Count * RowH) * u;
            float x = left ? Margin * u : Screen.width - Margin * u - w;
            // bottom corners normally; top corners while the touch buttons occupy the bottom of the screen
            float y = TouchControls.Visible ? Margin * u : Screen.height - Margin * u - h;
            Rect panel = new Rect(x, y, w, h);

            Sprite ps = left ? panelPurple : panelYellow;
            if (ps != null) GuiKit.NineSlice(panel, ps, u, Color.white);
            else
            {
                GuiKit.Box(panel, Color.black);
                GuiKit.Box(new Rect(x + 3 * u, y + 3 * u, w - 6 * u, h - 6 * u), new Color(0.85f, 0.85f, 0.85f));
                GuiKit.Box(new Rect(x + 3 * u, y + 3 * u, 6 * u, h - 6 * u), left ? PurpleTeam : YellowTeam);
            }

            for (int r = 0; r < active.Count; r++)
            {
                PowerKind k = active[r];
                float ry = y + (PadY + r * RowH) * u;
                Rect iconRect = new Rect(x + PadLeft * u, ry, Icon * u, Icon * u);
                bool lowTime = g.Powers.Remaining(k) < 2f && Mathf.Repeat(Time.unscaledTime * 6f, 1f) < 0.5f;
                Color iconTint = lowTime ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                Sprite icon = ArtKit.PickupIcon(k);
                if (icon != null) GuiKit.DrawSprite(iconRect, icon, iconTint);
                else
                {
                    Color old = GUI.color;
                    GUI.color = iconTint;
                    GUI.DrawTexture(iconRect, ProcArt.IconTexture(k), ScaleMode.ScaleToFit);
                    GUI.color = old;
                }

                // timer bar, vertically centred on the icon
                Rect bar = new Rect(iconRect.xMax + Gap * u, ry + (RowH - BarH) * 0.5f * u, BarW * u, BarH * u);
                if (timerBar != null) GuiKit.NineSlice(bar, timerBar, u, Color.white);
                else
                {
                    GuiKit.Box(bar, Color.black);
                    GuiKit.Box(new Rect(bar.x + 2 * u, bar.y + 2 * u, bar.width - 4 * u, bar.height - 4 * u), Color.white);
                }
                float frac = g.Powers.Fraction(k);
                float inner = bar.width - 8 * u;
                float fillW = Mathf.Round(inner * frac / u) * u; // whole art pixels
                Color pc = ProcArt.PowerColor(k);
                pc.a = 1f;
                if (fillW > 0f) GuiKit.Box(new Rect(bar.x + 4 * u, bar.y + 4 * u, fillW, bar.height - 8 * u), lowTime ? Color.white : pc);

                // shield: one small square per hit left, under the bar
                if (k == PowerKind.Shield)
                {
                    for (int p = 0; p < g.Powers.ShieldHitsLeft; p++)
                    {
                        Rect pip = new Rect(bar.x + p * 12 * u, bar.yMax + 4 * u, 8 * u, 8 * u);
                        GuiKit.Box(pip, Color.black);
                        GuiKit.Box(new Rect(pip.x + 2 * u, pip.y + 2 * u, 4 * u, 4 * u), pc);
                    }
                }
            }
        }
    }
}
