using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Runtime-generated art so the feature pass needs no new binary assets: pixel icons for every power,
    /// soft light blobs, headlight cones, rings and plain squares. Everything is cached.
    /// </summary>
    public static class ProcArt
    {
        // 11x11 pixel icons. '.' empty, '#' main colour, 'o' light highlight, 'x' dark accent.
        private static readonly Dictionary<PowerKind, string[]> Bitmaps = new Dictionary<PowerKind, string[]>
        {
            { PowerKind.CarBuster, new[] {
                ".....#.....",
                ".#...#...#.",
                "..#..#..#..",
                "...#.o.#...",
                "....ooo....",
                "#####ooo###",
                "....ooo....",
                "...#.o.#...",
                "..#..#..#..",
                ".#...#...#.",
                ".....#....." } },
            { PowerKind.Shield, new[] {
                "..#######..",
                ".#o#####x#.",
                ".#o#####x#.",
                ".#o#####x#.",
                ".#o#####x#.",
                ".#o#####x#.",
                "..#o###x#..",
                "..#o###x#..",
                "...##x##...",
                "....###....",
                ".....#....." } },
            { PowerKind.SpreadShot, new[] {
                "...........",
                "o....o....o",
                ".#...#...#.",
                "..#..#..#..",
                "...#.#.#...",
                "....###....",
                ".....#.....",
                ".....#.....",
                "....xxx....",
                "....xxx....",
                "..........." } },
            { PowerKind.SpeedBoost, new[] {
                "......###..",
                ".....###...",
                "....###....",
                "...#####...",
                "....ooo#...",
                "...ooo#....",
                "..ooo#.....",
                "..oo#......",
                ".oo#.......",
                ".o#........",
                "..........." } },
            { PowerKind.Magnet, new[] {
                "oo#.....#oo",
                "oo#.....#oo",
                "oo#.....#oo",
                "###.....###",
                "###.....###",
                ".##.....##.",
                ".###...###.",
                "..#######..",
                "...#####...",
                "...........",
                "..........." } },
            { PowerKind.SlowMo, new[] {
                "...#####...",
                "..#ooooo#..",
                ".#oooxooo#.",
                "#ooooxoooo#",
                "#ooooxoooo#",
                "#ooooxxxoo#",
                "#ooooooooo#",
                ".#ooooooo#.",
                "..#ooooo#..",
                "...#####...",
                "..........." } },
            { PowerKind.FreezeCurse, new[] {
                ".....#.....",
                "..#..#..#..",
                "...#.#.#...",
                "....###....",
                "#####o#####",
                "....###....",
                "...#.#.#...",
                "..#..#..#..",
                ".....#.....",
                "...........",
                "..........." } },
            { PowerKind.WildArrowCurse, new[] {
                "...#####...",
                "..##...##..",
                ".##.....##.",
                ".#.......#.",
                ".#.......#.",
                ".##.....###",
                "..##.....##",
                "...#####.#.",
                "..........#",
                "...........",
                "..........." } },
            { PowerKind.ReverseCurse, new[] {
                "...........",
                "...#.......",
                "..##.......",
                ".#########.",
                "..##.......",
                "...#.......",
                ".......#...",
                "......##...",
                ".#########.",
                "......##...",
                ".......#..." } }
        };

        public static Color PowerColor(PowerKind k)
        {
            switch (k)
            {
                case PowerKind.CarBuster: return new Color(1f, 0.5f, 0.08f);
                case PowerKind.Shield: return new Color(0.25f, 0.62f, 1f);
                case PowerKind.SpreadShot: return new Color(0.3f, 0.85f, 0.3f);
                case PowerKind.SpeedBoost: return new Color(1f, 0.85f, 0.1f);
                case PowerKind.Magnet: return new Color(0.9f, 0.2f, 0.25f);
                case PowerKind.SlowMo: return new Color(0.2f, 0.82f, 0.8f);
                case PowerKind.FreezeCurse: return new Color(0.55f, 0.85f, 1f);
                case PowerKind.WildArrowCurse: return new Color(0.95f, 0.3f, 0.85f);
                case PowerKind.ReverseCurse: return new Color(0.65f, 0.4f, 1f);
                default: return Color.white;
            }
        }

        private static readonly Dictionary<PowerKind, Texture2D> iconTex = new Dictionary<PowerKind, Texture2D>();
        private static readonly Dictionary<PowerKind, Sprite> iconSprites = new Dictionary<PowerKind, Sprite>();
        private static readonly Dictionary<string, Sprite> misc = new Dictionary<string, Sprite>();

        /// <summary>Icon texture (for IMGUI). 13x13 with a dark outline.</summary>
        public static Texture2D IconTexture(PowerKind kind)
        {
            Texture2D tex;
            if (iconTex.TryGetValue(kind, out tex) && tex != null) return tex;
            string[] rows = Bitmaps[kind];
            int h = rows.Length, w = rows[0].Length;
            int W = w + 2, H = h + 2;
            Color[] px = new Color[W * H];
            Color main = PowerColor(kind);
            Color light = Color.Lerp(main, Color.white, 0.75f);
            Color dark = Color.Lerp(main, Color.black, 0.45f);
            Color outline = new Color(0.07f, 0.05f, 0.1f, 1f);
            bool[,] solid = new bool[W, H];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    char c = rows[y][x];
                    if (c == '.') continue;
                    Color col = c == 'o' ? light : (c == 'x' ? dark : main);
                    int px_x = x + 1, px_y = (h - 1 - y) + 1;
                    px[px_y * W + px_x] = col;
                    solid[px_x, px_y] = true;
                }
            }
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    if (solid[x, y]) continue;
                    bool near = false;
                    for (int dy = -1; dy <= 1 && !near; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < W && ny < H && solid[nx, ny]) { near = true; break; }
                        }
                    if (near) px[y * W + x] = outline;
                }
            }
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply(false, false);
            iconTex[kind] = tex;
            return tex;
        }

        /// <summary>Icon as a sprite that is <paramref name="worldSize"/> world units wide.</summary>
        public static Sprite Icon(PowerKind kind, float worldSize)
        {
            Sprite s;
            if (iconSprites.TryGetValue(kind, out s) && s != null) return s;
            Texture2D tex = IconTexture(kind);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width / worldSize);
            iconSprites[kind] = s;
            return s;
        }

        /// <summary>1x1 world unit white square (scale it).</summary>
        public static Sprite Square()
        {
            return Cached("square", () =>
            {
                Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                Color[] px = new Color[16];
                for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                t.SetPixels(px);
                t.Apply(false, false);
                return Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            });
        }

        /// <summary>1 world unit wide soft radial blob (alpha falls off smoothly). Great for glows and smoke.</summary>
        public static Sprite SoftCircle()
        {
            return Cached("soft", () => Radial(64, 0f));
        }

        /// <summary>1 world unit wide hard-edged disc.</summary>
        public static Sprite Disc()
        {
            return Cached("disc", () => Radial(64, 0.92f));
        }

        /// <summary>1 world unit wide ring (for shockwaves and bubbles).</summary>
        public static Sprite Ring()
        {
            return Cached("ring", () =>
            {
                int n = 96;
                Texture2D t = NewTex(n, n);
                Color[] px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = 1f - Mathf.Abs(d - 0.88f) / 0.1f;
                        a = Mathf.Clamp01(a);
                        // faint fill so bubbles read as bubbles
                        if (d < 0.88f) a = Mathf.Max(a, 0.12f * (d / 0.88f));
                        if (d > 1f) a = 0f;
                        px[y * n + x] = new Color(1f, 1f, 1f, a);
                    }
                t.SetPixels(px);
                t.Apply(false, false);
                return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            });
        }

        /// <summary>Headlight cone: 1 unit wide, 1 unit long, apex at the bottom centre, pointing +Y.</summary>
        public static Sprite Cone()
        {
            return Cached("cone", () =>
            {
                int w = 64, h = 96;
                Texture2D t = NewTex(w, h);
                Color[] px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h;                    // 0 at the lamp, 1 at the far end
                    float halfWidth = 0.12f + 0.38f * v;         // widens
                    float fall = Mathf.Pow(1f - v, 1.4f);        // fades out with distance
                    for (int x = 0; x < w; x++)
                    {
                        float u = ((x + 0.5f) / w - 0.5f);
                        float edge = 1f - Mathf.Abs(u) / halfWidth;
                        float a = Mathf.Clamp01(edge * 1.6f) * fall;
                        px[y * w + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                t.SetPixels(px);
                t.Apply(false, false);
                return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), w);
            });
        }

        private static Sprite Radial(int n, float hardEdge)
        {
            Texture2D t = NewTex(n, n);
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a;
                    if (hardEdge > 0f) a = d <= hardEdge ? 1f : Mathf.Clamp01(1f - (d - hardEdge) / (1f - hardEdge));
                    else a = Mathf.Clamp01(1f - d);
                    if (hardEdge <= 0f) a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px);
            t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static Texture2D NewTex(int w, int h)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        private static Sprite Cached(string key, System.Func<Sprite> make)
        {
            Sprite s;
            if (misc.TryGetValue(key, out s) && s != null) return s;
            s = make();
            misc[key] = s;
            return s;
        }
    }
}
