using UnityEngine;

public class Grandmother : MonoBehaviour
{
    [SerializeField] private int id;
    [SerializeField] private float movementTime = 0.25f;
    [SerializeField] private float movementDistance = 0.08f;

    public int Id => id;
    public enum Step { None, Up, Down, Left, Right }

    private Vector3 spawn;
    private Vector3 destination;
    private Step queued;

    private void Awake()
    {
        spawn = transform.position;
        ResetPosition();
    }

    public void ResetPosition()
    {
        transform.position = destination = spawn;
        queued = Step.None;
    }

    public Step ReadInput()
    {
        bool wasd = id == 1;
        if (Input.GetKeyDown(wasd ? KeyCode.W : KeyCode.UpArrow)) return Step.Up;
        if (Input.GetKeyDown(wasd ? KeyCode.S : KeyCode.DownArrow)) return Step.Down;
        if (Input.GetKeyDown(wasd ? KeyCode.A : KeyCode.LeftArrow)) return Step.Left;
        if (Input.GetKeyDown(wasd ? KeyCode.D : KeyCode.RightArrow)) return Step.Right;
        return Step.None;
    }

    // Only local play and the host advance movement. Buffer one tap during
    // a step so rapid input cannot increase a player's speed.
    public void Advance(Step input, float deltaTime)
    {
        if (input != Step.None) queued = input;
        if (transform.position == destination)
        {
            switch (queued)
            {
                case Step.Up: destination += Vector3.right * movementDistance; break;
                case Step.Down: destination += Vector3.left * movementDistance; break;
                case Step.Left: destination += Vector3.forward * movementDistance; break;
                case Step.Right: destination += Vector3.back * movementDistance; break;
            }
            queued = Step.None;
        }

        float speed = movementDistance / Mathf.Max(movementTime, 0.01f);
        transform.position = Vector3.MoveTowards(transform.position, destination, speed * deltaTime);
    }
}
