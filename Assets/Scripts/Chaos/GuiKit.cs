using UnityEngine;

namespace GrannyChaos
{
    /// <summary>IMGUI helpers: a 1920x1080 virtual canvas and outlined text. (No font assets needed, works in WebGL.)</summary>
    public static class GuiKit
    {
        public const float RefHeight = 1080f;
        private static GUIStyle style;

        public static float Scale
        {
            get { return Screen.height / RefHeight; }
        }

        public static float VirtualWidth
        {
            get { return Screen.width / Scale; }
        }

        /// <summary>Call at the start of OnGUI (Repaint) to draw in 1080p units. Returns the previous matrix.</summary>
        public static Matrix4x4 Begin()
        {
            Matrix4x4 old = GUI.matrix;
            float s = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            return old;
        }

        public static void End(Matrix4x4 old)
        {
            GUI.matrix = old;
        }

        public static Vector2 WorldToGui(Camera cam, Vector3 world)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            float s = Scale;
            return new Vector2(sp.x / s, (Screen.height - sp.y) / s);
        }

        private static GUIStyle Style(int size, TextAnchor anchor)
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.fontStyle = FontStyle.Bold;
                style.wordWrap = false;
                style.clipping = TextClipping.Overflow;
            }
            style.fontSize = size;
            style.alignment = anchor;
            return style;
        }

        public static void Text(Rect r, string text, int size, Color color, TextAnchor anchor)
        {
            GUIStyle st = Style(size, anchor);
            Color old = GUI.contentColor;
            float o = Mathf.Max(1.5f, size * 0.07f);
            Color shadow = new Color(0.05f, 0.03f, 0.1f, color.a);
            GUI.contentColor = shadow;
            GUI.Label(new Rect(r.x - o, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x + o, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y - o, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y + o * 1.6f, r.width, r.height), text, st);
            GUI.contentColor = color;
            GUI.Label(r, text, st);
            GUI.contentColor = old;
        }

        public static void Box(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Integer pixel scale for pixel-art UI drawn with an identity GUI.matrix (1 at 1080p and below, 2 at 4K).</summary>
        public static int PixelScale
        {
            get { return Mathf.Max(1, Mathf.FloorToInt(Screen.height / RefHeight + 0.25f)); }
        }

        /// <summary>Draws a whole sprite into a screen rect, tinted.</summary>
        public static void DrawSprite(Rect r, Sprite s, Color c)
        {
            if (s == null) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, s.texture, ArtKit.Uv(s));
            GUI.color = old;
        }

        /// <summary>9-slice draw of a sprite using its import borders (pixels), with borders drawn at <paramref name="borderScale"/>.</summary>
        public static void NineSlice(Rect r, Sprite s, float borderScale, Color c)
        {
            if (s == null) return;
            Texture2D tex = s.texture;
            Rect tr = s.textureRect;
            Vector4 b = s.border; // x = left, y = bottom, z = right, w = top
            float tw = tex.width, th = tex.height;

            float[] sx = { r.x, r.x + b.x * borderScale, r.xMax - b.z * borderScale, r.xMax };
            float[] sy = { r.y, r.y + b.w * borderScale, r.yMax - b.y * borderScale, r.yMax }; // screen: top -> bottom
            float[] ux = { tr.x, tr.x + b.x, tr.xMax - b.z, tr.xMax };
            float[] uy = { tr.yMax, tr.yMax - b.w, tr.y + b.y, tr.y };                       // texture: top -> bottom

            Color old = GUI.color;
            GUI.color = c;
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    Rect dst = Rect.MinMaxRect(sx[col], sy[row], sx[col + 1], sy[row + 1]);
                    if (dst.width <= 0f || dst.height <= 0f) continue;
                    Rect uv = Rect.MinMaxRect(ux[col] / tw, uy[row + 1] / th, ux[col + 1] / tw, uy[row] / th);
                    GUI.DrawTextureWithTexCoords(dst, tex, uv);
                }
            }
            GUI.color = old;
        }
    }
}
