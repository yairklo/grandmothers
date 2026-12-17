using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// What the night adds to the board: street lamps that rise at dusk, the sun and the moon in the river with their
    /// glitter, lamp light in the water, and a few moths and fireflies. Two meshes: one on the ground, one above the bushes.
    /// Everything follows from the shared clock, so all players see the same water.
    /// </summary>
    internal sealed class NightProps
    {
        internal static readonly Vector2[] Lamps =
        {
            new Vector2(-29.9f, 14.2f), new Vector2(-29.9f, -1.2f), new Vector2(-29.9f, -18.6f),
            new Vector2(29.9f, 19f), new Vector2(29.9f, -6.2f), new Vector2(29.9f, -21f),
            new Vector2(-6.5f, 3.4f), new Vector2(5.6f, 3.4f), new Vector2(-6.5f, -15.5f), new Vector2(5.6f, 17.5f)
        };
        private const int FirstRiverLamp = 6;
        internal const float RiverX = -0.7f;
        private const float Pixel = 0.1f, Cell = 0.2f, BridgeBottom = -5.2f, BridgeTop = 2.7f, Flame = 2.95f;
        private const int GlitterCount = 126;
        private const float GlitterReach = 9f;
        private static readonly int[] DashCells = { 1, 2, 3, 3, 2, 3, 2, 2, 1, 2, 1 };
        private static readonly Color MoonGlint = new Color32(206, 224, 255, 255), LampWater = new Color32(255, 190, 96, 255),
            HaloColor = new Color32(255, 190, 96, 255), Moth = new Color32(255, 244, 214, 255),
            Firefly = new Color32(222, 255, 140, 255), FireflyGlow = new Color32(150, 220, 70, 255);

        private struct Glint { public float y, phase, size, x; }

        private readonly Glint[] glitter = new Glint[GlitterCount];
        private readonly NightArt art = new NightArt();
        private readonly NightQuads floor = new NightQuads("Night props"), air = new NightQuads("Night insects");
        private readonly Material floorMaterial, airMaterial;
        private readonly GameObject airObject;

        internal NightProps(Shader shader, Transform parent)
        {
            var random = new System.Random(3);
            for (int i = 0; i < glitter.Length; i++)
            {
                glitter[i].y = ((float)random.NextDouble() * 2f - 1f) * GlitterReach;
                glitter[i].phase = (float)random.NextDouble() * 6.28f;
                glitter[i].size = (float)random.NextDouble();
                glitter[i].x = (float)random.NextDouble() * 2f - 1f;
            }
            floorMaterial = new Material(shader) { mainTexture = art.Texture, renderQueue = 3020, hideFlags = HideFlags.DontSave };
            airMaterial = new Material(shader) { mainTexture = art.Texture, hideFlags = HideFlags.DontSave };
            NightScreen("Night props", parent, floor.Mesh, floorMaterial, 1);
            airObject = NightScreen("Night insects", parent, air.Mesh, airMaterial, 5);
        }

        internal static GameObject NightScreen(string name, Transform parent, Mesh mesh, Material material, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <param name="time">Seconds on the shared clock, or 0 when the player asked for less motion.</param>
        internal void Draw(GameController game, NightLook look, List<SpriteRenderer> bushes, float time, bool insects)
        {
            floor.Clear();
            Reflection(NightArt.Moon, look[NightLook.MoonY], look[NightLook.Moon], MoonGlint, time, 0);
            Reflection(NightArt.Sun, look[NightLook.SunY], look[NightLook.Sun], look.Rgb(NightLook.Glint), time, 31);
            float night = look[NightLook.Night];
            if (night > 0f) LampsInWater(night, time);
            StreetLamps(game, look[NightLook.LampsUp], night);
            floor.Upload();

            insects &= night > 0.05f;
            if (airObject.activeSelf != insects) airObject.SetActive(insects);
            if (!insects) return;
            air.Clear();
            Insects(bushes, night, time);
            air.Upload();
        }

        private static float Snap(float v, float step) { return Mathf.Round(v / step) * step; }

        private static bool UnderBridge(float y) { return y > BridgeBottom && y < BridgeTop; }

        private static void Put(NightQuads to, RectInt cell, float x, float y, float width, float height, Color c, float alpha, float adds)
        {
            c.a = alpha;
            to.Add(x - width * 0.5f, y - height * 0.5f, x + width * 0.5f, y + height * 0.5f, NightArt.Uv(cell), adds, c);
        }

        // The disc row by row: the water sways it at the rim and closes over it there. Then a broken path of glitter.
        private void Reflection(RectInt disc, float y, float k, Color glint, float time, int skip)
        {
            if (k <= 0.01f) return;
            float half = disc.height * 0.5f;
            float top = Snap(y, Pixel) + half * Pixel;
            int beat = (int)(time * 2f) % 4;
            for (int row = 0; row < disc.height; row++)
            {
                float rowY = top - (row + 0.5f) * Pixel;
                if (UnderBridge(rowY)) continue;
                float edge = Mathf.Abs(half - row) / half;
                if (edge > 0.72f && row % 4 == beat) continue;
                float sway = Snap((0.03f + 0.22f * edge * edge) * Mathf.Sin(rowY * 2.6f + time * 2.3f), Pixel);
                float x = RiverX + sway, w = disc.width * Pixel * 0.5f;
                floor.Add(x - w, rowY - Pixel * 0.5f, x + w, rowY + Pixel * 0.5f, NightArt.Uv(disc, row, 1), 0f, new Vector4(1f, 1f, 1f, k));
            }
            for (int i = 0; i < glitter.Length; i++)
            {
                Glint g = glitter[(i + skip) % glitter.Length];
                if (Mathf.Abs(g.y) < 2.1f || Mathf.Sin(time * 2.1f + g.phase) < 0.1f) continue;
                float glintY = Snap(y + g.y, Cell);
                if (UnderBridge(glintY)) continue;
                float near = 1f - Mathf.Abs(g.y) / GlitterReach;
                int cells = 1 + (int)(g.size * 3f * (0.4f + near));
                Put(floor, NightArt.White, Snap(RiverX + g.x * (0.5f + 1.2f * near), Cell), glintY, cells * Cell, Pixel, glint, k * (0.35f + 0.55f * near), 0f);
            }
        }

        private void LampsInWater(float night, float time)
        {
            for (int i = FirstRiverLamp; i < Lamps.Length; i++)
            {
                float side = Lamps[i].x < RiverX ? -1f : 1f;
                for (int j = 0; j < DashCells.Length; j++)
                {
                    float y = Snap(Lamps[i].y - 0.6f - j * 0.4f, Cell);
                    if (UnderBridge(y) || Mathf.Sin(time * 3f + j * 2.4f + i) < -0.45f) continue;
                    float x = Snap(RiverX + side * (2.6f - 0.25f * Mathf.Sin(j * 1.9f + time * 1.6f)), Cell);
                    Put(floor, NightArt.White, x, y, DashCells[j] * Cell, Pixel, LampWater, night * 0.8f * (1f - j / 12f), 0f);
                }
            }
        }

        // They grow out of the grass one after another. A post thins out when a granny stands at it.
        private void StreetLamps(GameController game, float up, float night)
        {
            if (up <= 0f) return;
            RectInt cell = night > 0.25f ? NightArt.LampOn : NightArt.LampOff;
            for (int i = 0; i < Lamps.Length; i++)
            {
                float rise = Mathf.Clamp01(up * 1.6f - i * 7 % 10 * 0.06f);
                int rows = Mathf.RoundToInt(NightArt.LampHeight * rise);
                if (rows == 0) continue;
                Vector2 p = Lamps[i];
                float near = 1f;
                foreach (Grandmother g in game.Everyone)
                    if (g != null && game.InPlay(g))
                        near = Mathf.Min(near, Mathf.InverseLerp(1f, 4f, Vector2.Distance(g.transform.position, p + Vector2.up * 2f)));
                float w = NightArt.LampWidth * Pixel * 0.5f, h = rows * Pixel;
                floor.Add(p.x - w, p.y, p.x + w, p.y + h, NightArt.Uv(cell, 0, rows), 0f, new Vector4(1f, 1f, 1f, 0.35f + 0.65f * near));
                Put(floor, NightArt.Halo, p.x, p.y + h - NightArt.LampHeight * Pixel + Flame, 27f * Cell, 27f * Cell, HaloColor, 0.35f * night * rise, 1f);
            }
        }

        private void Insects(List<SpriteRenderer> bushes, float night, float time)
        {
            for (int i = 0; i < Lamps.Length; i++)
                for (int m = 0; m < 2; m++)
                {
                    float a = time * (2.2f + m) + i * 2f + m * 3f;
                    Put(air, NightArt.White, Snap(Lamps[i].x + Mathf.Cos(a) * 1.3f, Cell), Snap(Lamps[i].y + 3.35f + Mathf.Sin(a * 1.7f) * 0.8f, Cell), Cell, Cell, Moth, night, 0f);
                }
            for (int i = 0; i < bushes.Count; i++)
            {
                if (bushes[i] == null) continue;
                float phase = glitter[i].phase;
                float k = Mathf.Clamp01(Mathf.Sin(time * 1.3f + phase) * 1.6f) * night;
                if (k <= 0f) continue;
                Vector3 p = bushes[i].transform.position;
                float x = Snap(p.x + 2.6f * Mathf.Sin(time * 0.5f + phase) + glitter[i].x, Cell), y = Snap(p.y + 2f * Mathf.Sin(time * 0.37f + phase * 2f), Cell);
                Put(air, NightArt.SmallHalo, x, y, 13f * Cell, 13f * Cell, FireflyGlow, 0.5f * k, 1f);
                Put(air, NightArt.White, x, y, Cell, Cell, Firefly, k, 0f);
            }
        }

        internal void Destroy()
        {
            Object.Destroy(floorMaterial);
            Object.Destroy(airMaterial);
            Object.Destroy(floor.Mesh);
            Object.Destroy(air.Mesh);
            Object.Destroy(art.Texture);
        }
    }
}
