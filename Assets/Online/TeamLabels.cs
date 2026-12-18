using UnityEngine;

// Name tag above each granny in play across all modes (Local 2P, vs Bot, Online 1v1, Teams).
// Tags are scene-level objects rather than children: the yellow granny is mirrored with a 180 degree turn.
// Compact backdrop plates keep names legible over road, grass and night without covering lanes badly,
// and LabelLayout keeps tags from overlapping each other or leaving the playfield.
internal sealed class TeamLabels
{
    internal static readonly Color Purple = new Color32(0xb1, 0xa9, 0xdb, 0xff);
    internal static readonly Color Yellow = new Color32(0xff, 0xeb, 0x12, 0xff);
    private static readonly Color Backdrop = new Color(0.08f, 0.06f, 0.14f, 0.78f);
    private static Sprite whitePixel;

    private readonly Grandmother[] players;
    private readonly SpriteRenderer[] bodies;
    private readonly TextMesh[] tags;
    private readonly MeshRenderer[] tagRenderers;
    private readonly SpriteRenderer[] plates;
    private readonly string[] customNames;
    private readonly LabelBox[] boxes;
    private int local = -1, bots;

    private static Sprite WhitePixel()
    {
        if (whitePixel != null) return whitePixel;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply(false, true);
        whitePixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return whitePixel;
    }

    public TeamLabels(Grandmother[] players)
    {
        this.players = players;
        bodies = new SpriteRenderer[players.Length];
        tags = new TextMesh[players.Length];
        tagRenderers = new MeshRenderer[players.Length];
        plates = new SpriteRenderer[players.Length];
        customNames = new string[players.Length];
        boxes = new LabelBox[players.Length];
        Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        Sprite pixel = WhitePixel();

        for (int slot = 0; slot < players.Length; slot++)
        {
            bodies[slot] = players[slot].GetComponent<SpriteRenderer>();
            var tag = new GameObject("Team tag " + TeamRoster.Name(slot)).AddComponent<TextMesh>();
            tag.font = font;
            var renderer = tag.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.sortingOrder = 100;
            tag.fontSize = 48;
            tag.characterSize = 0.2f;
            tag.fontStyle = FontStyle.Bold;
            tag.anchor = TextAnchor.MiddleCenter;
            tag.alignment = TextAlignment.Center;
            tag.color = TeamColor(slot);
            tag.text = TeamRoster.Name(slot);
            tag.gameObject.SetActive(false);

            var plate = new GameObject("Tag plate").AddComponent<SpriteRenderer>();
            plate.transform.SetParent(tag.transform, false);
            plate.sprite = pixel;
            plate.sortingOrder = 99;
            plate.color = Backdrop;

            tags[slot] = tag;
            tagRenderers[slot] = renderer;
            plates[slot] = plate;
        }
    }

    private static Color TeamColor(int slot) =>
        TeamRoster.TeamOf(slot) == TeamRoster.Purple ? Purple : Yellow;

    public void SetLocal(int seat)
    {
        if (local == seat) return;
        local = seat;
        Rename();
    }

    public void SetBots(int mask)
    {
        if (mask == bots) return;
        bots = mask;
        Rename();
    }

    public void SetNames(string[] names)
    {
        bool changed = false;
        for (int slot = 0; slot < customNames.Length; slot++)
        {
            string next = names != null && slot < names.Length ? PlayerNames.Sanitize(names[slot]) : "";
            if (customNames[slot] != next)
            {
                customNames[slot] = next;
                changed = true;
            }
        }
        if (changed) Rename();
    }

    private void Rename()
    {
        for (int slot = 0; slot < tags.Length; slot++)
        {
            string label = customNames[slot];
            if (string.IsNullOrEmpty(label))
                label = slot == local ? "YOU" : (bots & (1 << slot)) != 0 ? "BOT" : TeamRoster.Name(slot);
            tags[slot].text = label;
            // Slightly tighter character size for longer names so labels never cover lanes badly.
            tags[slot].characterSize = label.Length > 9 ? 0.175f : 0.2f;
            bool isLocal = slot == local;
            tags[slot].color = isLocal ? Color.black : TeamColor(slot);
            plates[slot].color = isLocal ? TeamColor(slot) : Backdrop;
        }
    }

    // After the host's simulation or the guest's playback has moved everyone.
    public void Follow(bool show = true)
    {
        for (int slot = 0; slot < tags.Length; slot++)
        {
            bool on = show && players[slot].gameObject.activeInHierarchy;
            if (tags[slot].gameObject.activeSelf != on) tags[slot].gameObject.SetActive(on);
            boxes[slot].active = on;
            if (!on) continue;

            Bounds body = bodies[slot].bounds;
            float center = players[slot].transform.position.y;
            bool below = center > 20f;
            float charSize = tags[slot].characterSize;
            float textWidth = Mathf.Max(1.8f, tags[slot].text.Length * charSize * 2.65f);
            float textHeight = charSize * 5.6f;

            // Measure actual mesh bounds if available (more accurate than character count).
            Bounds mesh = tagRenderers[slot].bounds;
            if (mesh.size.x > 0.2f && mesh.size.x < 20f)
                textWidth = mesh.size.x;

            float plateW = textWidth + 0.7f;
            float plateH = textHeight + 0.35f;
            plates[slot].transform.localScale = new Vector3(plateW, plateH, 1f);

            float y = below ? body.min.y - plateH * 0.5f - 0.3f : body.max.y + plateH * 0.5f + 0.35f;
            boxes[slot] = new LabelBox {
                active = true,
                x = body.center.x,
                y = y,
                width = plateW,
                height = plateH
            };
        }

        if (!show) return;
        LabelLayout.Resolve(boxes);
        for (int slot = 0; slot < tags.Length; slot++)
        {
            if (!boxes[slot].active) continue;
            tags[slot].transform.position = new Vector3(boxes[slot].x, boxes[slot].y, 0f);
        }
    }
}
