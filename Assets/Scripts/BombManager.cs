using System;
using System.Collections;
using UnityEngine;

public class BombManager : MonoBehaviour
{
    private int shooterId;
    private Transform t;
    private Vector3 direction;
    private const float Speed = 20;
    private Grandmother parentGrandma;
    private int id;

    // Set by GrannyPowers for each throw of an Extended round, never in Classic.
    private bool keepDirection, bustsCars;
    internal const int NightSortingOrder = 8; // above the night overlay
    private int? dayOrder;
    private const float BustRadius = 1.3f;
    private static readonly Collider2D[] Touched = new Collider2D[16];

    private SpriteRenderer streak;

    internal static void Trail(ref SpriteRenderer trail, Transform shot, Vector3 velocity)
    {
        if (trail == null)
        {
            trail = new GameObject("Throw streak").AddComponent<SpriteRenderer>();
            trail.transform.SetParent(shot, false);
            trail.sortingOrder = NightSortingOrder - 1;
        }
        trail.enabled = true;
        GrannyChaos.DayNightCycle.Throws.Add(shot.position); // it lights the road a little at night
        trail.sprite = GrannyChaos.ArtKit.Frame("trail", GrannyChaos.JuiceLayer.Reduced ? 0 : (int)(Time.time * 12) % 4);
        if (velocity.sqrMagnitude < 0.0001f) return;
        trail.transform.SetPositionAndRotation(shot.position - velocity.normalized * 1.7f,
            Quaternion.Euler(0, 0, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg));
    }

    // Start is called before the first frame update
    void Start()
    {
        t = GetComponent<Transform>();
        Transform parent = t.parent;
        parentGrandma = parent.GetComponent<Grandmother>();
        if (!keepDirection)
        {
            direction = parentGrandma.GetPointerPosition() - parent.position;
            direction = direction.normalized;
        }
        t.SetParent(parentGrandma.GetBombParent().transform);
    }

    // Update is called once per frame
    void Update()
    {
        t.position += direction * (Speed * Time.deltaTime);
        t.Rotate(Vector3.forward, 0.8f);
        if (keepDirection) Trail(ref streak, t, direction);
        if (bustsCars) BustCars();
    }

    // The throw flies on, so it can blow up several cars.
    private void BustCars()
    {
        if (parentGrandma.Powers == null) return;
        int count = Physics2D.OverlapCircleNonAlloc(t.position, BustRadius, Touched);
        for (int i = 0; i < count; i++)
        {
            Car car = Touched[i].GetComponent<Car>();
            if (car != null) parentGrandma.Powers.BlowUp(car);
        }
    }

    // keepsDirection: fly the way Fire set it, where the first throw of a pool
    // slot otherwise aims again in Start (a fan of throws needs its own angles).
    internal void SetExtras(bool keepsDirection, bool busts, bool visibleAtNight)
    {
        keepDirection = keepsDirection;
        bustsCars = busts;
        SpriteRenderer body = GetComponent<SpriteRenderer>();
        if (dayOrder == null) dayOrder = body.sortingOrder;
        body.sortingOrder = visibleAtNight ? NightSortingOrder : dayOrder.Value;
    }

    public void SetDirection(Vector3 other)
    {
        direction = other;
    }

    public Vector3 Velocity => direction * Speed;

    public int GetId()
    {
        return id;
    }

    public void SetId(int other)
    {
        id = other;
    }

    public int GetShooterId()
    {
        return shooterId;
    }

    public void SetShooterId(int other)
    {
        shooterId = other;
    }

    internal Grandmother Shooter => parentGrandma;

    internal void SetShooter(Grandmother owner)
    {
        parentGrandma = owner;
        if (owner != null) shooterId = owner.Id;
    }

    private void OnTriggerExit2D(Collider2D col)
    {
        if (col.gameObject.name.Equals("Grass"))
        {
            parentGrandma.AddToCurBombs(-1);
            t.gameObject.SetActive(false);
        }
        if ((shooterId == 1 && col.gameObject.name.Equals("RightGrandma")) ||
            (shooterId == 2 && col.gameObject.name.Equals("LeftGrandma")))
        {
            parentGrandma.AddToCurBombs(-1);
            t.gameObject.SetActive(false);
        }
    }
}