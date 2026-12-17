using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>Lights for devices without the night shaders: faint sprites on the road, under every car. NightScene tints the rest.</summary>
    internal sealed class NightFallback
    {
        private static readonly Color Warm = new Color32(255, 178, 104, 255), Beam = new Color32(255, 212, 116, 255);
        private readonly Transform root;
        private readonly Sprite pool, cone;
        private readonly List<SpriteRenderer> beams = new List<SpriteRenderer>(), pools = new List<SpriteRenderer>();

        internal NightFallback(Transform parent)
        {
            root = parent;
            pool = ProcArt.SoftCircle();
            cone = ProcArt.Cone();
            foreach (Vector2 lamp in NightProps.Lamps)
            {
                SpriteRenderer sr = Make("Lamp light", pool);
                sr.transform.position = new Vector3(lamp.x, lamp.y, -1f);
                sr.transform.localScale = new Vector3(10f, 14f, 1f);
                pools.Add(sr);
            }
        }

        private SpriteRenderer Make(string name, Sprite sprite)
        {
            SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.sprite = sprite;
            sr.sortingOrder = 1;
            return sr;
        }

        internal void Draw(GameController game, NightScene scene, float k)
        {
            foreach (SpriteRenderer sr in pools) sr.color = new Color(Warm.r, Warm.g, Warm.b, 0.3f * k);
            for (int i = 0; i < game.Traffic.Count; i++)
            {
                if (i == beams.Count) beams.Add(Make("Headlights", cone));
                SpriteRenderer sr = beams[i];
                Car car = game.Traffic[i];
                sr.enabled = scene.OnRoad(car);
                if (!sr.enabled) continue;
                Vector3 p = car.transform.position;
                bool up = car.Direction.y > 0f;
                sr.transform.SetPositionAndRotation(new Vector3(p.x - 0.46f, p.y + (up ? 4f : -4f), -1f), Quaternion.Euler(0f, 0f, up ? 0f : 180f));
                sr.transform.localScale = new Vector3(4.5f, 6.7f, 1f);
                sr.color = new Color(Beam.r, Beam.g, Beam.b, 0.25f * k);
            }
            for (int i = game.Traffic.Count; i < beams.Count; i++) beams[i].enabled = false;
        }
    }
}
