using UnityEngine;

namespace GrannyChaos
{
    /// <summary>IMGUI heads-up display: chaos meter, day/night label, active powers per player, event banners.</summary>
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
            if (d.Released) DrawTop(d, w);
            if (d.Settings.chaosEnabled)
            {
                DrawPlayerPowers(gc, w);
                DrawBanner(d, w);
                DrawHint(d, w);
            }
            GuiKit.End(old);
        }

        private void DrawTop(ChaosDirector d, float w)
        {
            ChaosSettings s = d.Settings;
            float cx = w * 0.5f;
            float level = d.Level;

            if (s.chaosEnabled)
            {
                Color stageColor = Color.Lerp(new Color(0.6f, 1f, 0.5f), new Color(1f, 0.25f, 0.15f), level);
                GuiKit.Text(new Rect(cx - 300f, 8f, 600f, 52f), d.StageName, 40, stageColor, TextAnchor.MiddleCenter);

                float bw = 480f, bh = 16f;
                Rect bar = new Rect(cx - bw * 0.5f, 62f, bw, bh);
                GuiKit.Box(new Rect(bar.x - 3f, bar.y - 3f, bar.width + 6f, bar.height + 6f), new Color(0.05f, 0.03f, 0.1f, 0.85f));
                GuiKit.Box(new Rect(bar.x, bar.y, bar.width * level, bar.height), stageColor);
                float[] th = s.stageThresholds;
                for (int i = 0; th != null && i < th.Length; i++)
                    GuiKit.Box(new Rect(bar.x + bar.width * th[i] - 1f, bar.y, 2f, bar.height), new Color(1f, 1f, 1f, 0.7f));
            }

            string clockText = Mathf.FloorToInt(d.Clock / 60f) + ":" + Mathf.FloorToInt(d.Clock % 60f).ToString("00");
            string phase = s.dayNightEnabled ? d.DayNight.PhaseLabel + "   " : "";
            GuiKit.Text(new Rect(cx - 300f, 84f, 600f, 30f), phase + clockText, 24, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter);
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

        private void DrawBanner(ChaosDirector d, float w)
        {
            if (d.BannerLife <= 0f || string.IsNullOrEmpty(d.BannerTitle)) return;
            float age = d.BannerAge, life = d.BannerLife;
            float a = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((life - age) / 0.5f);
            float pop = age < 0.25f ? Mathf.Lerp(1.6f, 1f, age / 0.25f) : 1f;

            float bandY = 260f;
            GuiKit.Box(new Rect(0f, bandY, w, 190f), new Color(0.03f, 0.02f, 0.08f, 0.5f * a));
            Color c = d.BannerColor;
            c.a = a;
            GuiKit.Text(new Rect(w * 0.5f - 900f, bandY + 4f, 1800f, 130f), d.BannerTitle, Mathf.RoundToInt(104f * pop), c, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(d.BannerSub))
                GuiKit.Text(new Rect(w * 0.5f - 900f, bandY + 128f, 1800f, 50f), d.BannerSub, 38, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter);
        }

        private void DrawHint(ChaosDirector d, float w)
        {
            // Only teach for the first couple of matches.
            if (d.MatchesPlayed > 2 || d.Clock > 16f) return;
            float a = Mathf.Clamp01((16f - d.Clock) / 2f);
            GuiKit.Text(new Rect(w * 0.5f - 800f, 1080f - 70f, 1600f, 40f),
                "Walk into glowing badges for powers. Curses hit your rival!", 28, new Color(1f, 1f, 1f, 0.9f * a), TextAnchor.MiddleCenter);
        }
    }
}
