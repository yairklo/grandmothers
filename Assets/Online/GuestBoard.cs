using UnityEngine;

// Use the same sprite assets as the host, with no guest movement, random
// respawns, collisions, projectile scripts, win detection or scoring.
internal sealed class GuestBoard
{
    private readonly GameController game;
    private readonly SpriteRenderer[] cars = new SpriteRenderer[WorldSnapshot.Lanes];
    private readonly SpriteRenderer[] shots;
    private readonly Grandmother[] players; // both scene grannies, or a team room's eight slots

    public GuestBoard(GameController game)
    {
        this.game = game;
        players = game.TeamSlots ?? game.Players;
        shots = new SpriteRenderer[WorldSnapshot.PoolSize * players.Length];
        foreach (var granny in players)
        {
            granny.StopAllCoroutines();
            granny.enabled = false;
            granny.GetComponent<Rigidbody2D>().simulated = false;
        }
        for (int i = 0; i < cars.Length; i++)
        {
            Car car = game.Cars[i];
            car.enabled = false;
            car.GetComponent<Rigidbody2D>().simulated = false;
            cars[i] = car.GetComponent<SpriteRenderer>();
        }
    }

    public void Render(WorldSnapshot a, WorldSnapshot b, float blend)
    {
        game.ShowScreens(a);
        for (int i = 0; i < players.Length; i++)
        {
            // Team slots appear and leave with the host's roster.
            bool on = (a.mask & (1 << i)) != 0;
            if (players[i].gameObject.activeSelf != on) players[i].gameObject.SetActive(on);
            if (on) players[i].Render(a.players[i], (b.mask & (1 << i)) != 0 ? b.players[i] : a.players[i], blend);
        }

        for (int i = 0; i < cars.Length; i++)
        {
            var pos = a.cars[i].position.Towards(b.cars[i].position, blend);
            cars[i].transform.position = new Vector3(pos.x, pos.y, 0);
            cars[i].sprite = GameController.CarsTypes[a.cars[i].sprite];
        }

        for (int i = 0; i < shots.Length; i++)
        {
            var shot = a.shots[i];
            if (!shot.active)
            {
                if (shots[i] != null) shots[i].enabled = false;
                continue;
            }
            if (shots[i] == null)
            {
                // The host keeps the same prefab for a pool slot throughout a room.
                var source = Grandmother.BombTypes[shot.sprite].GetComponent<SpriteRenderer>();
                shots[i] = new GameObject("Throw " + i).AddComponent<SpriteRenderer>();
                shots[i].sprite = source.sprite;
                shots[i].sortingOrder = source.sortingOrder;
            }
            var next = b.shots[i];
            float t = next.active ? blend : 0;
            var pos = shot.position.Towards(next.position, t);
            float angle = Mathf.LerpAngle(shot.angle, next.angle, t);
            shots[i].enabled = true;
            shots[i].transform.SetPositionAndRotation(new Vector3(pos.x, pos.y, 0), Quaternion.Euler(0, 0, angle));
        }
    }
}
