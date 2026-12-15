using UnityEngine;

// Use the same sprite assets as the host, with no guest movement, random
// respawns, collisions, projectile scripts, win detection or scoring.
internal sealed class GuestBoard
{
    private readonly GameController game;
    private readonly SpriteRenderer[] shots;
    private readonly SpriteRenderer[] trails;
    private readonly Grandmother[] players; // both scene grannies, or a team room's eight slots

    public GuestBoard(GameController game)
    {
        this.game = game;
        players = game.TeamSlots ?? game.Players;
        shots = new SpriteRenderer[WorldSnapshot.PoolSize * players.Length];
        trails = new SpriteRenderer[shots.Length];
        foreach (var granny in players)
        {
            granny.StopAllCoroutines();
            granny.enabled = false;
            granny.GetComponent<Rigidbody2D>().simulated = false;
        }
    }

    public void Render(WorldSnapshot a, WorldSnapshot b, float blend)
    {
        // The host's rules, known from the first snapshot and fixed for the room.
        game.SetRules(a.extended == null ? GameRules.Classic : GameRules.Extended, true);
        game.ShowScreens(a);
        for (int i = 0; i < players.Length; i++)
        {
            // Team slots appear and leave with the host's roster.
            bool on = (a.mask & (1 << i)) != 0;
            if (players[i].gameObject.activeSelf != on) players[i].gameObject.SetActive(on);
            if (on) players[i].Render(a.players[i], (b.mask & (1 << i)) != 0 ? b.players[i] : a.players[i], blend);
        }

        for (int i = 0; i < game.Cars.Length; i++)
            game.Cars[i].Replay(a.cars[i], b.cars[i], blend, a.extended != null && (a.extended.exploded & (1 << i)) != 0);
        if (a.extended != null) game.Director.Replay(a, b, blend);

        for (int i = 0; i < shots.Length; i++)
        {
            var shot = a.shots[i];
            if (!shot.active)
            {
                if (shots[i] != null) shots[i].enabled = false;
                if (trails[i] != null) trails[i].enabled = false;
                continue;
            }
            if (shots[i] == null)
            {
                // The host keeps the same prefab for a pool slot throughout a room.
                var source = Grandmother.BombTypes[shot.sprite].GetComponent<SpriteRenderer>();
                shots[i] = new GameObject("Throw " + i).AddComponent<SpriteRenderer>();
                shots[i].sprite = source.sprite;
                // As on the host: an Extended round's throws fly above the night.
                shots[i].sortingOrder = a.extended != null && game.Director.Settings.dayNightEnabled
                    ? BombManager.NightSortingOrder : source.sortingOrder;
            }
            var next = b.shots[i];
            float t = next.active ? blend : 0;
            var pos = shot.position.Towards(next.position, t);
            float angle = Mathf.LerpAngle(shot.angle, next.angle, t);
            Vector3 previous = shots[i].transform.position;
            bool wasVisible = shots[i].enabled;
            shots[i].enabled = true;
            shots[i].transform.SetPositionAndRotation(new Vector3(pos.x, pos.y, 0), Quaternion.Euler(0, 0, angle));
            if (a.extended != null)
            {
                Vector3 delta = next.active ? new Vector3(next.position.x - shot.position.x, next.position.y - shot.position.y, 0)
                    : wasVisible ? shots[i].transform.position - previous : Vector3.zero;
                if (delta.sqrMagnitude > 0.0001f) BombManager.Trail(ref trails[i], shots[i].transform, delta);
            }
        }
    }
}
