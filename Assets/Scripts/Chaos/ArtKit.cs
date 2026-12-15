using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// Loads the restyled pixel-art pack from Assets/Resources/Art/Restyle/ (PPU 20, Point filter, sliced in the .meta
    /// files). Every getter returns null when a sprite is missing, and callers then fall back to <see cref="ProcArt"/>,
    /// so a missing or renamed file never breaks the game. Missing names are logged once.
    /// </summary>
    public static class ArtKit
    {
        public const string Folder = "Art/Restyle/";

        // Sprite names (slice names inside the sheets, or the file name for single sprites).
        public const string PickupBase = "pickup_base";
        public const string SparkleBig = "sparkle_big";
        public const string SparkleSmall = "sparkle_small";
        public const string PanelPurple = "hud_panel_purple";
        public const string PanelYellow = "hud_panel_yellow";
        public const string TimerBar = "hud_timer_bar";
        public const string FxHeadlight = "fx_headlight";
        public const string FxLantern = "fx_lantern";
        public const string FxTaillight = "fx_taillight";
        public const string FxShield = "fx_shield_bubble";
        public const string FxExplosion = "fx_explosion";
        public const string FxShockwave = "fx_shockwave";
        public const string FxIce = "fx_ice";
        public const string FxSparkleBurst = "fx_sparkle_burst";

        private static readonly string[] Files =
        {
            "pickups_sheet", "pickup_base", "pickup_sparkle", "hud_sheet", "banner_strip", "effects_sheet"
        };

        // How much of each sprite's cell is actually drawn (measured from the PNGs), so sizes can be given in world
        // units of visible art rather than of the transparent cell.
        private static readonly Dictionary<string, float> ContentFraction = new Dictionary<string, float>
        {
            { FxHeadlight, 94f / 128f },  // measured along the beam (apex to wide end)
            { FxLantern, 104f / 128f },
            { FxTaillight, 52f / 128f },
            { FxShield, 108f / 128f },
            { FxExplosion, 100f / 128f },
            { FxShockwave, 108f / 128f },
            { FxIce, 88f / 128f },
            { FxSparkleBurst, 80f / 128f },
            { PickupBase, 48f / 64f },
            { SparkleBig, 44f / 64f },
            { SparkleSmall, 24f / 64f }
        };

        /// <summary>Distance (world units at scale 1) from the centre of fx_headlight's cell down to the beam's apex.</summary>
        public const float HeadlightApexOffset = 47f / 20f;

        private static Dictionary<string, Sprite> sprites;
        private static readonly HashSet<string> warned = new HashSet<string>();

        private static readonly Dictionary<string, Sprite[]> animations = new Dictionary<string, Sprite[]>();

        internal static Sprite Frame(string clip, int frame)
        {
            if (!animations.TryGetValue(clip, out Sprite[] sequence))
            {
                sequence = new Sprite[clip.EndsWith("_throw") ? 6 : 4];
                for (int i = 0; i < sequence.Length; i++) sequence[i] = Get(clip + "_" + i);
                animations.Add(clip, sequence);
            }
            return sequence[Mathf.Clamp(frame, 0, sequence.Length - 1)];
        }

        private static void Ensure()
        {
            if (sprites != null) return;
            sprites = new Dictionary<string, Sprite>();
            foreach (string sheet in new[] { "Cues", "Controls", "Pitch" })
                foreach (Sprite part in Resources.LoadAll<Sprite>("Art/Crossing/" + sheet))
                    sprites[part.name] = part;
            for (int f = 0; f < Files.Length; f++)
            {
                Sprite[] all = Resources.LoadAll<Sprite>(Folder + Files[f]);
                if (all == null) continue;
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null) sprites[all[i].name] = all[i];
            }
        }

        /// <summary>The sprite called <paramref name="name"/>, or null (logged once) if the art pack does not have it.</summary>
        public static Sprite Get(string name)
        {
            Ensure();
            Sprite s;
            if (sprites.TryGetValue(name, out s) && s != null) return s;
            if (warned.Add(name)) Debug.LogWarning("[ArtKit] Sprite '" + name + "' not found in Resources/" + Folder + " - using the procedural fallback.");
            return null;
        }

        /// <summary>The power's badge icon from pickups_sheet (pickup_CarBuster, pickup_Shield, ...), or null.</summary>
        public static Sprite PickupIcon(PowerKind kind)
        {
            return Get("pickup_" + kind);
        }

        /// <summary>Uniform scale that makes the visible part of <paramref name="s"/> span <paramref name="worldSize"/> units.</summary>
        public static float ScaleFor(Sprite s, float worldSize)
        {
            if (s == null) return 1f;
            float cell = s.rect.width / s.pixelsPerUnit;
            float frac;
            if (!ContentFraction.TryGetValue(s.name, out frac)) frac = 1f;
            float visible = cell * frac;
            return visible > 0.0001f ? worldSize / visible : 1f;
        }

        /// <summary>Texture coordinates (0..1, bottom-left origin) of a sprite inside its sheet, for IMGUI drawing.</summary>
        public static Rect Uv(Sprite s)
        {
            Rect r = s.textureRect;
            float w = s.texture.width, h = s.texture.height;
            return new Rect(r.x / w, r.y / h, r.width / w, r.height / h);
        }
    }
}
