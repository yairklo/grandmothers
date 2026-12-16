using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    internal static class NightLookColors
    {
        internal static Color Rgb(this NightLook look, int index)
        {
            return new Color(look[index], look[index + 1], look[index + 2], 1f);
        }
    }

    /// <summary>
    /// The renderers the night touches. Remembers their material, sorting order and colour, and gives everything back.
    /// With the night shaders the actors get a lit material. Without them, sprite colours carry the light (the fallback).
    /// </summary>
    internal sealed class NightScene
    {
        private enum Kind { CarUp, CarDown, Granny, Bush, Flag, Rail, Count }

        private struct Original
        {
            public Material material;
            public int order;
            public Color color;
        }

        private static readonly int MixId = Shader.PropertyToID("_Mix"), MulId = Shader.PropertyToID("_Mul"), OwnId = Shader.PropertyToID("_Own");

        private readonly Dictionary<SpriteRenderer, Original> touched = new Dictionary<SpriteRenderer, Original>();
        private readonly Dictionary<Car, SpriteRenderer> carBodies = new Dictionary<Car, SpriteRenderer>();
        private readonly Dictionary<Transform, SpriteRenderer> pointers = new Dictionary<Transform, SpriteRenderer>();
        private readonly List<SpriteRenderer> ground = new List<SpriteRenderer>(), rails = new List<SpriteRenderer>();
        private readonly Material[] materials; // null in the fallback

        internal readonly List<SpriteRenderer> Bushes = new List<SpriteRenderer>(), Flags = new List<SpriteRenderer>();

        internal NightScene(Transform board, Shader actor)
        {
            foreach (SpriteRenderer sr in board.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.sprite == null) continue;
                string art = sr.sprite.name;
                if (art.Contains("flag HD")) Flags.Add(sr);
                else if (art.StartsWith("bush")) Bushes.Add(sr);
                else if (art.StartsWith("bridge rail")) rails.Add(sr);
                else if (sr.sortingOrder <= 1) ground.Add(sr);
            }
            if (actor == null) return;

            materials = new Material[(int)Kind.Count];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = new Material(actor) { name = "Night " + (Kind)i, hideFlags = HideFlags.DontSave };
            // Ground share, light share, car, which way the texture's top points. Queues order actors within one sorting order.
            Setup(Kind.CarUp, new Vector4(0f, 0.6f, 1f, -1f), 2998);
            Setup(Kind.CarDown, new Vector4(0f, 0.6f, 1f, 1f), 2998);
            Setup(Kind.Granny, Vector4.zero, 3001);
            Setup(Kind.Bush, new Vector4(0.78f, 0.9f, 0f, 0f), 2996);
            Setup(Kind.Flag, Vector4.zero, 2994);
            Setup(Kind.Rail, new Vector4(0.5f, 1f, 0f, 0f), 2998);
        }

        private void Setup(Kind kind, Vector4 mix, int queue)
        {
            Material m = materials[(int)kind];
            m.SetVector(MixId, mix);
            m.renderQueue = queue;
        }

        internal SpriteRenderer Body(Car car)
        {
            SpriteRenderer sr;
            if (!carBodies.TryGetValue(car, out sr)) carBodies[car] = sr = car.GetComponent<SpriteRenderer>();
            return sr;
        }

        /// <summary>A car that is on the road and can be seen.</summary>
        internal bool OnRoad(Car car)
        {
            if (car == null || !car.isActiveAndEnabled || car.IsExploded) return false;
            SpriteRenderer body = Body(car);
            return body != null && body.enabled;
        }

        internal void Apply(GameController game, NightLook look)
        {
            float night = look[NightLook.Night];
            if (materials != null)
            {
                materials[(int)Kind.Bush].SetVector(MulId, new Vector4(look[NightLook.Bush], look[NightLook.Bush + 1], look[NightLook.Bush + 2], 0f));
                materials[(int)Kind.Flag].SetVector(MulId, new Vector4(1f, 1f, 1f, 0.35f * night));
                materials[(int)Kind.Granny].SetVector(OwnId, new Vector4(0.98f, 0.95f, 1f, 0.8f * night));
            }
            else foreach (SpriteRenderer sr in ground) Light(sr, Kind.Bush, look, 1f);

            foreach (SpriteRenderer sr in Bushes) Light(sr, Kind.Bush, look, 0.78f);
            foreach (SpriteRenderer sr in rails) Light(sr, Kind.Rail, look, 0.5f);
            foreach (SpriteRenderer sr in Flags)
            {
                Light(sr, Kind.Flag, look, 0f);
                Order(sr, 2); // above the darkened ground
            }
            foreach (Car car in game.Traffic)
                if (car != null) Light(Body(car), car.Direction.y > 0f ? Kind.CarUp : Kind.CarDown, look, 0f);
            foreach (Grandmother granny in game.Everyone)
            {
                if (granny == null || !game.InPlay(granny)) continue;
                Light(granny.Body, Kind.Granny, look, 0f);
                if (granny.Pointer != null) Order(Pointer(granny.Pointer), 9); // aiming stays above traffic at night
            }
        }

        private SpriteRenderer Pointer(Transform pointer)
        {
            SpriteRenderer sr;
            if (!pointers.TryGetValue(pointer, out sr)) pointers[pointer] = sr = pointer.GetComponent<SpriteRenderer>();
            return sr;
        }

        private void Light(SpriteRenderer sr, Kind kind, NightLook look, float groundShare)
        {
            if (sr == null) return;
            Original was = Remember(sr);
            if (materials != null)
            {
                Material lit = materials[(int)kind];
                if (sr.sharedMaterial != lit) sr.sharedMaterial = lit;
                return;
            }
            float side = Mathf.Clamp01((sr.transform.position.x + 48f) / 96f);
            Color c = Color.Lerp(look.Rgb(NightLook.ActorW), look.Rgb(NightLook.ActorE), side);
            c = Color.Lerp(c, Color.Lerp(look.Rgb(NightLook.GroundW), look.Rgb(NightLook.GroundE), side), groundShare);
            if (kind == Kind.Granny) c = Color.Lerp(c, Color.white, 0.8f * look[NightLook.Night]);
            sr.color = new Color(was.color.r * Mathf.Min(1f, c.r), was.color.g * Mathf.Min(1f, c.g), was.color.b * Mathf.Min(1f, c.b), sr.color.a);
        }

        private void Order(SpriteRenderer sr, int order)
        {
            if (sr == null) return;
            Remember(sr);
            if (sr.sortingOrder != order) sr.sortingOrder = order;
        }

        private Original Remember(SpriteRenderer sr)
        {
            Original was;
            if (!touched.TryGetValue(sr, out was))
                touched[sr] = was = new Original { material = sr.sharedMaterial, order = sr.sortingOrder, color = sr.color };
            return was;
        }

        internal void Restore()
        {
            if (touched.Count == 0) return;
            foreach (KeyValuePair<SpriteRenderer, Original> pair in touched)
            {
                SpriteRenderer sr = pair.Key;
                if (sr == null) continue;
                sr.sharedMaterial = pair.Value.material;
                sr.sortingOrder = pair.Value.order;
                if (materials == null) sr.color = new Color(pair.Value.color.r, pair.Value.color.g, pair.Value.color.b, sr.color.a);
            }
            touched.Clear();
        }

        internal void Destroy()
        {
            Restore();
            if (materials != null) foreach (Material m in materials) Object.Destroy(m);
        }
    }
}
