using UnityEngine;

// Team rooms: a name tag in the team's color above each granny in play,
// "YOU" above the local one. The tags are scene-level objects rather than
// children: the yellow granny is mirrored with a 180 degree turn.
internal sealed class TeamLabels
{
    internal static readonly Color Purple = new Color32(0xb1, 0xa9, 0xdb, 0xff);
    internal static readonly Color Yellow = new Color32(0xff, 0xeb, 0x12, 0xff);

    private readonly Grandmother[] players;
    private readonly SpriteRenderer[] bodies;
    private readonly TextMesh[] tags;
    private readonly SpriteRenderer[] plates;
    private int local = -1, bots;

    public TeamLabels(Grandmother[] players)
    {
        this.players = players;
        bodies = new SpriteRenderer[players.Length];
        tags = new TextMesh[players.Length];
        plates = new SpriteRenderer[players.Length];
        Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        for (int slot = 0; slot < players.Length; slot++)
        {
            bodies[slot] = players[slot].GetComponent<SpriteRenderer>();
            var tag = new GameObject("Team tag " + TeamRoster.Name(slot)).AddComponent<TextMesh>();
            tag.font = font;
            tag.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tag.GetComponent<MeshRenderer>().sortingOrder = 100;
            tag.fontSize = 48;
            tag.characterSize = 0.3f;
            tag.fontStyle = FontStyle.Bold;
            tag.anchor = TextAnchor.LowerCenter;
            tag.alignment = TextAlignment.Center;
            tag.color = TeamRoster.TeamOf(slot) == TeamRoster.Purple ? Purple : Yellow;
            tag.text = TeamRoster.Name(slot);
            tag.gameObject.SetActive(false);
            tags[slot] = tag;
        }
    }

    public void SetLocal(int seat)
    {
        local = seat;
        Rename();
    }

    public void SetBots(int mask)
    {
        if (mask == bots) return;
        bots = mask;
        Rename();
    }

    private void Rename()
    {
        for (int slot = 0; slot < tags.Length; slot++)
            tags[slot].text = slot == local ? "YOU" : (bots & (1 << slot)) != 0 ? "BOT" : TeamRoster.Name(slot);
    }

    // After the host's simulation or the guest's playback has moved everyone.
    public void Follow()
    {
        for (int slot = 0; slot < tags.Length; slot++)
        {
            bool on = players[slot].gameObject.activeInHierarchy;
            if (tags[slot].gameObject.activeSelf != on) tags[slot].gameObject.SetActive(on);
            if (!on) continue;
            if (players[slot].Powers != null)
            {
                if (plates[slot] == null)
                {
                    var plate = plates[slot] = new GameObject("Tag plate").AddComponent<SpriteRenderer>();
                    plate.transform.SetParent(tags[slot].transform, false);
                    plate.transform.localPosition = Vector3.up * 0.9f;
                    plate.sortingOrder = 99;
                    tags[slot].color = Color.black;
                }
                plates[slot].sprite = GrannyChaos.ArtKit.Get(slot == local ? "tag_me" : slot % 2 == 0 ? "tag_P" : "tag_Y");
                if (slot == local) tags[slot].text = "";
            }
            Bounds body = bodies[slot].bounds;
            float y = body.max.y + 0.2f;
            if (plates[slot] != null)
            {
                float center = players[slot].transform.position.y;
                y = center + (center > 20f ? -3.2f : 3.2f) - 0.9f;
            }
            tags[slot].transform.position = new Vector3(body.center.x, y, 0);
        }
    }
}
