using System;
using System.Collections;
using System.Collections.Generic;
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

    // ------------------------------------------------------------------------------------------------
    // Hooks for the traffic build-up and pickups (all default to the original behaviour)
    // ------------------------------------------------------------------------------------------------

    /// <summary>Every car that is currently active in the scene (original ten + any extra traffic).</summary>
    public static readonly List<Car> All = new List<Car>();

    /// <summary>Raised when a car is blown up: (car, id of the granny who threw it, 0 = unknown).</summary>
    public static event Action<Car, int> Exploded;

    /// <summary>Multiplies every car's speed (traffic build-up). 1 = original game.</summary>
    public static float GlobalSpeedMultiplier = 1f;

    /// <summary>Seconds before an exploded car drives in again.</summary>
    public static float RespawnDelay = 2.5f;

    /// <summary>Extra random distance a car waits beyond the field edge before re-entering (0 = original).</summary>
    public float WrapStagger;

    private Transform t;
    private int id;
    private bool isStartGame;

    private Vector3 direction;
    private Vector3 startPosition;
    private float fieldLimit;
    private SpriteRenderer spriteRenderer;
    private Collider2D bodyCollider;

    private const float FollowDistance = 12f; // car sprites are 9 units long
    private const int OriginalCarCount = 10;  // one per lane
    private float currentSpeed;

    private bool alive = true;
    private bool started;

    public bool IsAlive => alive;
    public int Lane => id;
    public Vector3 Direction => direction;
    public SpriteRenderer Renderer => spriteRenderer;

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
        if (!alive) Revive();
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    // Start is called before the first frame update
    void Start()
    {
        started = true;
        isStartGame = true;
        t = GetComponent<Transform>();
        spriteRenderer = t.GetComponent<SpriteRenderer>();
        bodyCollider = GetComponent<Collider2D>();
        if (controlPosition)
            t.position = new Vector3(x, y, 0);
        if (!withoutCars)
            speed = !controlSpeed ? Random.Range(7, 15) : speed;

        startPosition = t.position;
        fieldLimit = t.parent.GetComponentInParent<GameController>().GetFieldLimit();
    }

    // Update is called once per frame
    void Update()
    {
        if (isStartGame)
        {
            isStartGame = false;
            speed = !controlSpeed ? id is 0 or 9 ? Random.Range(7, 12) : Random.Range(12, 18) : speed;
        }

        if (!alive) return;

        currentSpeed = FollowSpeed(speed);
        t.position += direction * (currentSpeed * GlobalSpeedMultiplier * Time.deltaTime);

        // Wrap when a car has left the field in its direction of travel (same test as the original).
        bool leaving = (direction.y > 0f && t.position.y > fieldLimit) || (direction.y < 0f && t.position.y < -fieldLimit);
        if (leaving)
        {
            t.position = EntryPosition(WrapStagger > 0f ? Random.value * WrapStagger : 0f);
            speed = !controlSpeed ? id is 0 or 9 ? Random.Range(7, 12) : Random.Range(12, 18) : speed;
            spriteRenderer.sprite = GameController.CarsTypes[Random.Range(0, GameController.NumCarsTypes)];
        }
    }

    // Car-following for lanes that hold more than one car (only once the traffic build-up has added extra cars;
    // with the original ten cars - one per lane - this returns the car's own speed unchanged). A car never
    // drives through the car ahead of it in its lane: it matches that car's speed, and drops back if too close.
    private float FollowSpeed(float own)
    {
        if (All.Count <= OriginalCarCount) return own;
        Vector3 pos = t.position;
        float result = own;
        for (int i = 0; i < All.Count; i++)
        {
            Car other = All[i];
            if (other == this || other.id != id || !other.alive || !other.started) continue;
            float gap = Vector3.Dot(other.t.position - pos, direction); // > 0: the other car is ahead
            if (gap <= 0f || gap > FollowDistance) continue;
            float lead = other.currentSpeed > 0f ? other.currentSpeed : other.speed;
            float cap = gap < FollowDistance * 0.7f ? lead * 0.8f : lead;
            if (cap < result) result = cap;
        }
        return result;
    }

    // World position where this car enters the field, given its current direction.
    private Vector3 EntryPosition(float extraDistance)
    {
        float entryY = direction.y > 0f ? -fieldLimit - extraDistance : fieldLimit + extraDistance;
        return new Vector3(startPosition.x, entryY, startPosition.z);
    }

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

    public int GetId()
    {
        return id;
    }

    // ------------------------------------------------------------------------------------------------
    // Chaos API
    // ------------------------------------------------------------------------------------------------

    /// <summary>Put the car back at its lane entry, optionally waiting <paramref name="extraDistance"/> beyond the edge.</summary>
    public void ResetToEntry(float extraDistance)
    {
        float limit = started ? fieldLimit : GameController.Instance.GetFieldLimit();
        float entryY = direction.y > 0f ? -limit - extraDistance : limit + extraDistance;
        Transform tr = transform;
        tr.position = new Vector3(tr.position.x, entryY, tr.position.z);
    }

    /// <summary>Blow the car up. It drives in again after <see cref="RespawnDelay"/> seconds.</summary>
    public void Explode(int byGranny)
    {
        if (!alive || !started) return;
        alive = false;
        spriteRenderer.enabled = false;
        if (bodyCollider != null) bodyCollider.enabled = false;
        if (Exploded != null) Exploded(this, byGranny);
        StartCoroutine(RespawnAfterDelay());
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(RespawnDelay);
        Revive();
    }

    private void Revive()
    {
        alive = true;
        if (started)
        {
            t.position = EntryPosition(Random.value * 6f);
            spriteRenderer.sprite = GameController.CarsTypes[Random.Range(0, GameController.NumCarsTypes)];
        }
        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (bodyCollider != null) bodyCollider.enabled = true;
    }

    /// <summary>Back to the original-game state (called when a match ends).</summary>
    public void ChaosReset()
    {
        if (!alive) Revive();
    }
}
