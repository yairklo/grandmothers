using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>Quads collected every frame into one mesh. Lists and index buffer are reused, so nothing is allocated once warm.</summary>
    internal sealed class NightQuads
    {
        internal readonly Mesh Mesh;
        private readonly List<Vector3> corners = new List<Vector3>();
        private readonly List<Vector4> first = new List<Vector4>(), second = new List<Vector4>();
        private readonly List<int> triangles = new List<int>();

        internal NightQuads(string name)
        {
            Mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            Mesh.MarkDynamic();
        }

        internal void Clear()
        {
            corners.Clear();
            first.Clear();
            second.Clear();
        }

        /// <summary>A quad from (x0, y0) to (x1, y1). uv is left, bottom, right, top.</summary>
        internal void Add(float x0, float y0, float x1, float y1, Vector4 uv, float kind, Vector4 tint)
        {
            Corner(x0, y0, uv.x, uv.y, kind, tint);
            Corner(x0, y1, uv.x, uv.w, kind, tint);
            Corner(x1, y1, uv.z, uv.w, kind, tint);
            Corner(x1, y0, uv.z, uv.y, kind, tint);
        }

        internal void Corner(float x, float y, float u, float v, float kind, Vector4 tint)
        {
            corners.Add(new Vector3(x, y, 0f));
            first.Add(new Vector4(u, v, kind, 0f));
            second.Add(tint);
        }

        internal void Upload()
        {
            int quads = corners.Count / 4;
            for (int q = triangles.Count / 6; q < quads; q++)
            {
                int c = q * 4;
                triangles.Add(c); triangles.Add(c + 1); triangles.Add(c + 2);
                triangles.Add(c); triangles.Add(c + 2); triangles.Add(c + 3);
            }
            Mesh.Clear(true);
            Mesh.SetVertices(corners);
            Mesh.SetUVs(0, first);
            Mesh.SetUVs(1, second);
            Mesh.SetTriangles(triangles, 0, quads * 6, 0, false);
            Mesh.bounds = new Bounds(Vector3.zero, new Vector3(400f, 400f, 10f)); // always in view
        }
    }

    /// <summary>
    /// The light map: 480 x 270 texels over the board, filled with shadow and light shapes every frame.
    /// The ground and the actors read it in their shaders (Resources/Night).
    /// </summary>
    internal sealed class NightCanvas
    {
        private const int Width = 480, Height = 270;
        private const float Edge = 0.5f; // room for the soft edge of a shadow
        private static readonly int LightId = Shader.PropertyToID("_NightLight");

        private readonly Material material;
        private readonly RenderTexture map;
        private readonly NightQuads shadows = new NightQuads("Night shadows"), lights = new NightQuads("Night lights");

        internal NightCanvas(Shader shader)
        {
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            map = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Night light", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, useMipMap = false,
                antiAliasing = 1, hideFlags = HideFlags.DontSave
            };
        }

        /// <summary>False when the device cannot make the texture.</summary>
        internal bool Ready { get { return map.IsCreated() || map.Create(); } }

        internal void Begin()
        {
            shadows.Clear();
            lights.Clear();
        }

        internal void Glow(float x, float y, float rx, float ry, Color c, float k)
        {
            if (k <= 0.002f) return;
            lights.Add(x - rx, y - ry, x + rx, y + ry, new Vector4(-1f, -1f, 1f, 1f), 0f, new Vector4(c.r * k, c.g * k, c.b * k, 0f));
        }

        /// <summary>Both headlights of a car whose bumper is at (x, y), driving up (1) or down (-1).</summary>
        internal void Headlights(float x, float y, float way, Color c, float k)
        {
            if (k <= 0.002f) return;
            const float half = 3.4f, length = 12f;
            var tint = new Vector4(c.r * k, c.g * k, c.b * k, k / 1.05f);
            if (way > 0f) lights.Add(x - half, y, x + half, y + length, new Vector4(-half, 0f, half, 1f), 1f, tint);
            else lights.Add(x - half, y - length, x + half, y, new Vector4(-half, 1f, half, 0f), 1f, tint);
        }

        internal void River(float x, Color c)
        {
            if (c.maxColorComponent <= 0.002f) return;
            lights.Add(x - 4.4f, -27f, x + 4.4f, 27f, new Vector4(-4.4f, 0f, 4.4f, 1f), 2f, c);
        }

        internal void ShadowBox(float x, float y, float halfWidth, float halfHeight, float k)
        {
            if (k <= 0.002f) return;
            float w = halfWidth + Edge, h = halfHeight + Edge;
            shadows.Add(x - w, y - h, x + w, y + h, new Vector4(-w, -h, w, h), 0f, new Vector4(0f, halfWidth, halfHeight, k));
        }

        /// <summary>The shadow of something round and long, from (x, y) over <paramref name="reach"/>.</summary>
        internal void Shadow(float x, float y, Vector2 reach, float radius, float k)
        {
            if (k <= 0.002f) return;
            float length = Mathf.Max(0.01f, reach.magnitude), r = radius + Edge;
            Vector2 along = reach / length, across = new Vector2(-along.y, along.x) * r;
            Vector2 a = new Vector2(x, y) - along * r, b = new Vector2(x, y) + along * (length + r);
            var tint = new Vector4(length, radius, 0f, k);
            shadows.Corner(a.x - across.x, a.y - across.y, -r, -r, 0f, tint);
            shadows.Corner(a.x + across.x, a.y + across.y, -r, r, 0f, tint);
            shadows.Corner(b.x + across.x, b.y + across.y, length + r, r, 0f, tint);
            shadows.Corner(b.x - across.x, b.y - across.y, length + r, -r, 0f, tint);
        }

        internal void Draw()
        {
            shadows.Upload();
            lights.Upload();
            RenderTexture before = RenderTexture.active;
            Graphics.SetRenderTarget(map);
            GL.Clear(false, true, new Color(0f, 0f, 0f, 1f));
            if (material.SetPass(0)) Graphics.DrawMeshNow(shadows.Mesh, Matrix4x4.identity);
            if (material.SetPass(1)) Graphics.DrawMeshNow(lights.Mesh, Matrix4x4.identity);
            Graphics.SetRenderTarget(before);
            Shader.SetGlobalTexture(LightId, map);
        }

        internal void Release()
        {
            if (map.IsCreated()) map.Release();
        }

        internal void Destroy()
        {
            Release();
            Object.Destroy(map);
            Object.Destroy(material);
            Object.Destroy(shadows.Mesh);
            Object.Destroy(lights.Mesh);
        }
    }
}
