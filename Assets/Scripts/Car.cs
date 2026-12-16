using System.Collections;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

public class Car : MonoBehaviour
{
    [SerializeField] private bool controlSpeed;
    [SerializeField] private int speed;
    [SerializeField] private bool controlPosition;
    [SerializeField] private float x;
    [SerializeField] private float y;
    [SerializeField] private string upOrDown;
    [SerializeField] private bool withoutCars;
   
    private Transform t;
    private int id;
    private bool isStartGame;
    
    private Vector3 direction;
    private Vector3 startPosition;
    private float fieldLimit;
    private SpriteRenderer spriteRenderer;

    // Extended rules (ChaosDirector). In a Classic round nothing sets these, and
    // each car drives at its own speed and starts over from its lane's edge.
    private GameController game;
    private float currentSpeed; // its own speed, or less behind a slower car
    private bool exploded;
    private float driveInAfter;
    internal float WrapStagger { get; set; } // extra cars: random extra distance before they come back

    // Start is called before the first frame update
    void Start()
    {
        isStartGame = true;
        t = GetComponent<Transform>();
        spriteRenderer = t.GetComponent<SpriteRenderer>();
        if (controlPosition)
            t.position = new Vector3(x, y, 0);
        if (!withoutCars)
            speed = !controlSpeed ? Random.Range(7, 15) : speed;

        startPosition = t.position;
        game = t.parent.GetComponentInParent<GameController>();
        fieldLimit = game.GetFieldLimit();
        if (WrapStagger > 0) startPosition = EntryPosition(0); // an extra car is placed further out
    }

    // Update is called once per frame
    void Update()
    {
        if (replayed) return;
        if (isStartGame)
        {
            isStartGame = false;
            speed = !controlSpeed ? id is 0 or 9 ? Random.Range(7, 12) : Random.Range(12, 18) : speed;
        }
        if (exploded)
        {
            driveInAfter -= Time.deltaTime;
            if (driveInAfter <= 0) Restore();
            return;
        }
        currentSpeed = FollowSpeed(speed);
        t.position += direction * (currentSpeed * game.CarSpeedFactor * Time.deltaTime);
        // Only past the edge it drives towards: it may come in from beyond the other one.
        if (direction.y > 0 ? t.position.y > fieldLimit : t.position.y < -fieldLimit)
        {
            t.position = WrapStagger > 0 ? EntryPosition(Random.value * WrapStagger) : startPosition;
            speed = !controlSpeed ? id is 0 or 9 ? Random.Range(7, 12) : Random.Range(12, 18) : speed;
            spriteRenderer.sprite = GameController.CarsTypes[Random.Range(0, GameController.NumCarsTypes)];
            currentSpeed = FollowSpeed(speed);
        }
    }

    // Never drive through a car ahead in the same lane. The original ten have a lane each.
    private float FollowSpeed(float own)
    {
        var traffic = game.Traffic;
        if (traffic.Count <= WorldSnapshot.Lanes) return own;
        float result = own;
        foreach (Car other in traffic)
        {
            if (other == this || other.id != id || other.exploded || other.t == null || !other.isActiveAndEnabled) continue;
            float gap = Vector3.Dot(other.t.position - t.position, direction);
            result = Mathf.Min(result, GrannyChaos.ChaosMath.FollowSpeed(own, gap, other.RoadSpeed));
        }
        return result;
    }

    private float RoadSpeed => currentSpeed > 0 ? currentSpeed : speed;

    private Vector3 EntryPosition(float beyondEdge) =>
        new Vector3(startPosition.x, direction.y > 0 ? -fieldLimit - beyondEdge : fieldLimit + beyondEdge, startPosition.z);

    public void EndGame()
    {
        t.position = startPosition;
        gameObject.SetActive(false);
    }

    public void StartGame()
    {
        t.position = startPosition;
    }

    public void SetDirection(string other)
    {
        upOrDown = other;
    }
    
    public void SetDirection(Vector3 direct)
    {
        direction = direct;
    }
    
    public void SetId(int newId)
    {
        id = newId;
    }

    // World-space velocity and respawn point, read by BotGrannyInput. FreeSpeed
    // is how fast it goes when no car ahead holds it up.
    public Vector3 Velocity => direction * (RoadSpeed * SpeedFactor);
    public Vector3 StartPosition => startPosition;
    internal float FreeSpeed => speed * SpeedFactor;
    private float SpeedFactor => game == null ? 1 : game.CarSpeedFactor;

    // ---- Extended rules ---------------------------------------------------

    internal bool IsExploded => exploded;
    internal Vector3 Direction => direction;

    // Wait this far beyond the edge it comes in from. Also before its Start.
    internal void PlaceBeyondEdge(float distance, float limit)
    {
        Vector3 position = transform.position;
        position.y = direction.y > 0 ? -limit - distance : limit + distance;
        transform.position = position;
    }

    // Off the road, unseen and harmless, until it drives in again after `seconds`.
    internal bool Explode(float seconds)
    {
        if (exploded || t == null) return false;
        driveInAfter = seconds;
        SetExploded(true);
        return true;
    }

    internal void Restore()
    {
        if (!exploded) return;
        t.position = EntryPosition(Random.value * 6);
        spriteRenderer.sprite = GameController.CarsTypes[Random.Range(0, GameController.NumCarsTypes)];
        SetExploded(false);
    }

    private void SetExploded(bool value)
    {
        exploded = value;
        spriteRenderer.enabled = !value;
        GetComponent<Collider2D>().enabled = !value;
    }

    // ---- Online -----------------------------------------------------------

    internal WorldSnapshot.Entity Capture()
    {
        Vector3 position = transform.position;
        return new WorldSnapshot.Entity {
            position = new WorldSnapshot.Point(position.x, position.y),
            sprite = System.Array.IndexOf(GameController.CarsTypes, GetComponent<SpriteRenderer>().sprite)
        };
    }

    // A guest's car goes where the host's snapshots say and never drives or collides.
    // It stays enabled, because the night lights look for cars that are.
    private bool replayed;

    internal void Replay(WorldSnapshot.Entity a, WorldSnapshot.Entity b, float blend, bool isExploded)
    {
        if (!replayed)
        {
            replayed = true;
            if (t == null) t = transform; // an extra car's Start comes later
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            GetComponent<Rigidbody2D>().simulated = false;
        }
        var position = a.position.Towards(b.position, blend);
        t.position = new Vector3(position.x, position.y, 0);
        spriteRenderer.sprite = GameController.CarsTypes[a.sprite];
        if (exploded != isExploded) SetExploded(isExploded);
    }

    public int GetId()
    {
        return id;
    }

    
}