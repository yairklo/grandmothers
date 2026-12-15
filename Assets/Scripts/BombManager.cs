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