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

    // Hooks for the optional pickups
    private bool hasPresetDirection;   // set by Grandmother.Fire (needed for spread throws, see Start)
    private bool carBuster;            // "Car Buster" power: this throw blows up cars it touches
    private const float CarHitRadius = 1.3f;
    private static readonly Collider2D[] HitBuffer = new Collider2D[16];

    // Start is called before the first frame update
    void Start()
    {
        t = GetComponent<Transform>();
        Transform parent = t.parent;
        parentGrandma = parent.GetComponent<Grandmother>();
        if (!hasPresetDirection)
        {
            direction = parentGrandma.GetPointerPosition() - parent.position;
            direction = direction.normalized;
        }
        t.SetParent(parentGrandma.GetBombParent().transform);
        // With day/night on, thrown items are drawn above the night overlay so they stay visible after dark.
        if (GrannyChaos.ChaosDirector.CurrentSettings.dayNightEnabled)
        {
            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = 8;
        }
    }

    // Update is called once per frame
    void Update()
    {
        t.position += direction * (Speed * Time.deltaTime);
        t.Rotate(Vector3.forward, 0.8f);
        if (carBuster) BustCars();
    }

    // Car Buster: blow up any car overlapping this throw. The throw keeps flying (it can chain through traffic).
    private void BustCars()
    {
        int n = Physics2D.OverlapCircleNonAlloc(t.position, CarHitRadius, HitBuffer);
        for (int i = 0; i < n; i++)
        {
            Car car = HitBuffer[i].GetComponent<Car>();
            if (car != null && car.IsAlive) car.Explode(shooterId);
        }
    }

    public void SetCarBuster(bool value)
    {
        carBuster = value;
    }

    public void SetDirection(Vector3 other)
    {
        direction = other;
        hasPresetDirection = true;
    }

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