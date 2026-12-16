using System.Collections.Generic;
using UnityEngine;

// What a granny wears: sprites drawn over her body, made by Docs~/characters/art.py. Every overlay is cut so that
// it fits the body sprite when both renderers share position, rotation, scale and flipX.
// Missing art is logged once and never breaks the game: she then looks like the original granny.
internal static class CharacterArt
{
    private const string Atlas = "Art/Characters/Overlays";

    private static Dictionary<string, Sprite> sprites; // "Zelda grandma purple idle01 HD", "Zelda purple_throw_0", "Zelda sign"
    private static readonly Dictionary<Sprite, Sprite>[] overlays = new Dictionary<Sprite, Sprite>[CharacterPower.Count];
    private static readonly Sprite[] signs = new Sprite[CharacterPower.Count];
    private static readonly bool[] signLoaded = new bool[CharacterPower.Count];
    private static bool warned;

    // The add-on for the sprite her body shows right now. Null for Shoshana and for a sprite that has none.
    internal static Sprite Overlay(GrannyCharacter who, Sprite body)
    {
        int i = (int)who;
        if (who == GrannyCharacter.Shoshana || i >= overlays.Length || body == null) return null;
        Dictionary<Sprite, Sprite> known = overlays[i] ?? (overlays[i] = new Dictionary<Sprite, Sprite>());
        if (!known.TryGetValue(body, out Sprite overlay))
            known[body] = overlay = Load(who + " " + body.name); // sprite names allocate, so only the first time
        return overlay;
    }

    // The small sign next to her while her power is ready. Null for characters without one.
    internal static Sprite Sign(GrannyCharacter who)
    {
        if (who != GrannyCharacter.Zelda && who != GrannyCharacter.Pnina && who != GrannyCharacter.Mazal) return null;
        int i = (int)who;
        if (!signLoaded[i])
        {
            signLoaded[i] = true;
            signs[i] = Load(who + " sign");
        }
        return signs[i];
    }

    private static Sprite Load(string name)
    {
        if (sprites == null)
        {
            sprites = new Dictionary<string, Sprite>();
            foreach (Sprite part in Resources.LoadAll<Sprite>(Atlas)) sprites[part.name] = part;
        }
        if (sprites.TryGetValue(name, out Sprite found)) return found;
        if (!warned) Debug.LogWarning("[CharacterArt] No sprite '" + name + "' in Resources/" + Atlas + ".");
        warned = true;
        return null;
    }
}
