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
    }
}
