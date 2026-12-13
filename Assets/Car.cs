using UnityEngine;

public class Car : MonoBehaviour
{
    private const float Border = -5f;
    private Vector3 spawn;

    public void SetLane(Vector3 position)
    {
        spawn = position;
        ShowAt(0f);
    }

    // All cars move left at one unit per second. Sampling the host clock
    // also handles a wrap between snapshots without lerping across the road.
    public void ShowAt(float elapsed)
    {
        transform.position = spawn + Vector3.left * Mathf.Repeat(elapsed, spawn.x - Border);
    }
}
