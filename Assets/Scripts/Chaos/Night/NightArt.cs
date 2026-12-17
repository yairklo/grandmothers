using UnityEngine;

namespace GrannyChaos
{
    /// <summary>The night's own pixel art, drawn once into a small texture: street lamp (lit and off), moon, sun, soft halos.</summary>
    internal sealed class NightArt
    {
        private const int Size = 128;
        internal const int LampWidth = 13, LampHeight = 41; // art pixels, 0.1 units each
        internal const int MoonSize = 35, SunSize = 37;

        // Top left corner and size in the texture.
        internal static readonly RectInt White = new RectInt(1, 1, 2, 2), LampOn = new RectInt(8, 1, LampWidth, LampHeight),
            LampOff = new RectInt(24, 1, LampWidth, LampHeight), Moon = new RectInt(40, 1, MoonSize, MoonSize),
            Sun = new RectInt(80, 1, SunSize, SunSize), Halo = new RectInt(1, 48, 27, 27), SmallHalo = new RectInt(32, 48, 13, 13);

        private static readonly string[] Lamp =
        {
            "......K......", ".....KMK.....", "...KKMMMKK...", "..KMMMMMMMK..", ".KMMMMMMMMMK.", ".KKKKKKKKKKK.",
            "..KOYYYYYOK..", "..KYYWWWYYK..", "..KYWWWWWYK..", "..KYWWWWWYK..", "..KYYWWWYYK..", "..KOYYYYYOK..", "..KKKKKKKKK..",
            "....KMMMK....", ".....KMK....." // then the pole, 22 times the last row, and the foot
        };
        private static readonly string[] Foot = { "....KMMMK....", "....KMMMK....", "...KMMMMMK...", "...KKKKKKK..." };

        internal readonly Texture2D Texture;
        private readonly Color32[] pixels = new Color32[Size * Size];

        internal NightArt()
        {
            Fill(new RectInt(0, 0, 4, 4), new Color32(255, 255, 255, 255));
            DrawLamp(LampOn, new Color32(241, 175, 80, 255), new Color32(255, 214, 120, 255), new Color32(255, 246, 214, 255));
            DrawLamp(LampOff, new Color32(120, 150, 170, 255), new Color32(150, 180, 200, 255), new Color32(181, 222, 255, 255));
            DrawDisc(Moon, new Color32(226, 236, 255, 255), new Color32(170, 194, 240, 255), true);
            DrawDisc(Sun, new Color32(255, 224, 120, 255), new Color32(255, 178, 92, 255), false);
            DrawHalo(Halo);
            DrawHalo(SmallHalo);
            Texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Night art", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            Texture.SetPixels32(pixels);
            Texture.Apply(false, true);
        }

        /// <summary>Texture coordinates of part of a cell: left, bottom, right, top.</summary>
        internal static Vector4 Uv(RectInt cell, int firstRow, int rows)
        {
            float top = Size - (cell.y + firstRow);
            return new Vector4(cell.x, top - rows, cell.x + cell.width, top) / Size;
        }

        internal static Vector4 Uv(RectInt cell) { return Uv(cell, 0, cell.height); }

        private void Set(int x, int y, Color32 c) { pixels[(Size - 1 - y) * Size + x] = c; }

        private void Fill(RectInt r, Color32 c)
        {
            for (int y = 0; y < r.height; y++)
                for (int x = 0; x < r.width; x++) Set(r.x + x, r.y + y, c);
        }

        private void DrawLamp(RectInt cell, Color32 edge, Color32 glass, Color32 flame)
        {
            for (int y = 0; y < LampHeight; y++)
            {
                string row = y < Lamp.Length ? Lamp[y] : y < LampHeight - Foot.Length ? Lamp[Lamp.Length - 1] : Foot[y - LampHeight + Foot.Length];
                for (int x = 0; x < LampWidth; x++)
                    switch (row[x])
                    {
                        case 'K': Set(cell.x + x, cell.y + y, new Color32(20, 20, 28, 255)); break;
                        case 'M': Set(cell.x + x, cell.y + y, new Color32(78, 79, 100, 255)); break;
                        case 'O': Set(cell.x + x, cell.y + y, edge); break;
                        case 'Y': Set(cell.x + x, cell.y + y, glass); break;
                        case 'W': Set(cell.x + x, cell.y + y, flame); break;
                    }
            }
        }

        private void DrawDisc(RectInt cell, Color32 light, Color32 shade, bool craters)
        {
            int n = cell.width / 2;
            for (int j = 0; j < cell.height; j++)
                for (int i = 0; i < cell.width; i++)
                {
                    float x = (i - n) / (float)n, y = (j - n) / (float)n;
                    float edge = (n + 0.2f) / n;
                    if (x * x + y * y > edge * edge) continue;
                    bool dark = Outside(x, y, -0.34f, -0.28f, 1.02f) ||
                        craters && (!Outside(x, y, -0.35f, -0.1f, 0.22f) || !Outside(x, y, 0.2f, 0.42f, 0.18f) || !Outside(x, y, 0.25f, -0.4f, 0.13f));
                    Set(cell.x + i, cell.y + j, dark ? shade : light);
                }
        }

        private static bool Outside(float x, float y, float cx, float cy, float r)
        {
            return (x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r;
        }

        // Five steps with a checkerboard between them, like the light map.
        private void DrawHalo(RectInt cell)
        {
            int n = cell.width / 2;
            for (int j = 0; j < cell.height; j++)
                for (int i = 0; i < cell.width; i++)
                {
                    float x = (i - n) / (n + 0.5f), y = (j - n) / (n + 0.5f);
                    float v = Mathf.Max(0f, 1f - x * x - y * y);
                    float dither = j % 2 == 0 ? (i % 2 == 0 ? 0.2f : 0.7f) : (i % 2 == 0 ? 0.95f : 0.45f);
                    float a = Mathf.Min(1f, Mathf.Floor(v * v * 5f + dither) / 5f);
                    Set(cell.x + i, cell.y + j, new Color(1f, 1f, 1f, a));
                }
        }
    }
}
