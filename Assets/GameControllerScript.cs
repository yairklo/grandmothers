using UnityEngine;

public class GameControllerScript : MonoBehaviour
{
    private const int Lanes = 6;
    private readonly Car[] cars = new Car[Lanes * 2];
    private GameMenu menu;
    private Grandmother first, second;
    private PeerRoom room;
    private bool local;
    private float elapsed;
    private bool runInBackground;
    private Camera boardCamera;

    private bool Playing => local || (room != null && room.Ready);

    private void Start()
    {
        menu = new GameMenu();
        runInBackground = Application.runInBackground;
        boardCamera = Camera.main;
        // The scene's object names are reversed. Serialized IDs determine controls.
        foreach (var granny in GetComponentsInChildren<Grandmother>())
        {
            if (granny.Id == 1) first = granny;
            if (granny.Id == 2) second = granny;
        }

        var prefab = Resources.Load<GameObject>("Car").GetComponent<Car>();
        for (int i = 0; i < cars.Length; i++)
        {
            int lane = i % Lanes;
            float z = lane * 1.25f * (lane % 2 == 0 ? 1 : -1);
            cars[i] = Instantiate(prefab, transform);
            cars[i].SetLane(new Vector3(i < Lanes ? 5f : 8f, 0, z));
        }
    }

    private void Update()
    {
        // The scaled plane puts the starting positions at world Z = +/-9.
        boardCamera.orthographicSize = Mathf.Max(5.5f, 10f / boardCamera.aspect);
        if (Input.GetKeyDown(KeyCode.Escape) && (room != null || local))
        {
            Leave();
            return;
        }

        if (room != null)
        {
            room.Poll();
            if (room.Error != null)
            {
                Leave(room.Error);
                return;
            }
        }
        if (!Playing) return;

        if (local || room.IsHost)
        {
            elapsed += Time.deltaTime;
            first.Advance(first.ReadInput(), Time.deltaTime);
            second.Advance(local ? second.ReadInput() : room.GuestStep, Time.deltaTime);
            room?.Publish(elapsed, first.transform.position, second.transform.position);
        }
        else
        {
            room.SendInput(second.ReadInput());
            var frame = room.Sample(Time.deltaTime);
            elapsed = frame.elapsed;
            first.transform.position = frame.first;
            second.transform.position = frame.second;
        }

        foreach (var car in cars) car.ShowAt(elapsed);
    }

    private void OnGUI()
    {
        if (boardCamera == null) return;
        var action = menu.Draw(room, local, boardCamera, first, second);
        switch (action)
        {
            case GameMenu.Action.Local:
                local = true;
                break;
            case GameMenu.Action.Create:
            case GameMenu.Action.Join:
                Application.runInBackground = true;
                room = new PeerRoom(action == GameMenu.Action.Create ? "" : menu.Code);
                break;
            case GameMenu.Action.Leave:
                Leave();
                break;
        }
    }

    private void Leave(string message = "")
    {
        room?.Close();
        room = null;
        local = false;
        Application.runInBackground = runInBackground;
        elapsed = 0;
        first.ResetPosition();
        second.ResetPosition();
        foreach (var car in cars) car.ShowAt(0);
        menu.Reset(message);
    }

    private void OnDestroy()
    {
        if (room == null) return;
        room.Close();
        Application.runInBackground = runInBackground;
    }
}
