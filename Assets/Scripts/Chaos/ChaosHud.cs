using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Minimal IMGUI HUD: a small panel in each player's bottom corner listing that granny's active powers (badge icon +
    /// timer bar, no text), drawn with the restyled panel and timer-bar art at an integer pixel scale. Nothing is drawn
    /// while a granny holds no power, and there is deliberately no traffic/chaos meter, clock, label or banner.
    /// The page's touch pads sit outside the canvas, so the corners are free. Teammates' panels stack upwards.
    /// Falls back to flat boxes and procedural icons if the art is missing.
    /// In the Editor and native builds, which have no HTML menu, the title screen says that Extended is on.
    /// </summary>
    public class ChaosHud : MonoBehaviour
    {
        private static readonly Color PurpleTeam = new Color32(177, 169, 219, 255);
        private static readonly Color YellowTeam = new Color32(255, 235, 18, 255);

        // Layout in art pixels (multiplied by GuiKit.PixelScale).
        private const int Margin = 16, PadLeft = 16, PadRight = 12, PadY = 10, Icon = 64, Gap = 6, BarW = 140, BarH = 16, RowH = 64;

        private GameController game;
        private ChaosDirector director;
        private Sprite panelPurple, panelYellow, timerBar;

        internal void Init(GameController controller, ChaosDirector owner)
        {
            game = controller;
            director = owner;
        }

        private void Awake()
        {
            panelPurple = ArtKit.Get(ArtKit.PanelPurple);
            panelYellow = ArtKit.Get(ArtKit.PanelYellow);
            timerBar = ArtKit.Get(ArtKit.TimerBar);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (game.ShowRulesHint)
            {
                Matrix4x4 old = GuiKit.Begin();
                GuiKit.Text(new Rect(0, 12, GuiKit.VirtualWidth, 50), "EXTENDED RULES  (X: Classic)", 34, Color.white,
                    TextAnchor.UpperCenter);
                GuiKit.End(old);
            }
            if (!director.InMatch) return;

            float purpleHeight = 0, yellowHeight = 0;
            foreach (Grandmother g in director.Grannies)
            {
                if (g.Powers.Active.Count == 0) continue;
                if (g.Id == 1) purpleHeight += DrawPanel(g, purpleHeight);
                else yellowHeight += DrawPanel(g, yellowHeight);
            }
        }

        // Returns the height taken up, including a gap. `below` is what is already stacked under it.
        private float DrawPanel(Grandmother g, float below)
        {
            var active = g.Powers.Active;
            int u = GuiKit.PixelScale;
            bool left = g.Id == 1; // purple granny on the left, yellow on the right
            float w = (PadLeft + Icon + Gap + BarW + PadRight) * u;
            float h = (PadY * 2 + active.Count * RowH) * u;
            float x = left ? Margin * u : Screen.width - Margin * u - w;
            float y = Screen.height - Margin * u - h - below;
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
            return h + Gap * u;
        }
    }
}
