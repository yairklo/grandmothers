using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.SceneManagement;

// Poll before the simulation, publish in LateUpdate after moves and collisions.
// The Editor and native players never add this component.
[DefaultExecutionOrder(-100)]
public sealed class OnlineGame : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern string Granny_Action();
    [DllImport("__Internal")] private static extern int Granny_Pad();
    [DllImport("__Internal")] private static extern void Granny_Screen(string mode, string text);
#else
    private static string Granny_Action() => null;
    private static int Granny_Pad() => 0;
    private static void Granny_Screen(string mode, string text) { }
#endif

    private static string notice = "";
    private GameController game;
    private PeerRoom room;
    private GuestBoard guest;
    private IGrannyInput guestInput;
    private MatchPhase? displayed;
    private bool local, started, background;
    private string waitingCode;
    private int purpleWins, yellowWins;

    internal bool Simulate { get; private set; }
    internal bool Advance { get; private set; }
    internal bool Hosting => room != null && room.IsHost;

    internal void Init(GameController controller)
    {
        game = controller;
        background = Application.runInBackground;
        ShowMenu(notice);
        notice = "";
    }

    private static void ShowMenu(string message)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = false; // the room field is a native HTML input
#endif
        Granny_Screen("menu", message);
    }

    private static GrannyButtons ReadPad() => (GrannyButtons)Granny_Pad();

    private void Begin()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = true;
#endif
        started = true;
        if (local)
        {
            game.Players[0].Controls = new KeyboardGrannyInput(1);
            game.Players[1].Controls = new KeyboardGrannyInput(2);
            Granny_Screen("local", "");
        }
        else if (room.IsHost)
        {
            game.Players[0].Controls = new KeyboardGrannyInput(1, ReadPad);
            game.Players[1].Controls = new RemoteGrannyInput(room);
        }
        else
        {
            guest = new GuestBoard(game);
            guestInput = new KeyboardGrannyInput(2, ReadPad);
        }
    }

    private void Update()
    {
        Advance = false;
        if (local)
        {
            Simulate = true;
            return;
        }

        string action = Granny_Action();
        if (action == "leave" || (room != null && Input.GetKeyDown(KeyCode.Escape)))
        {
            Leave("");
            return;
        }

        if (room == null)
        {
            if (action == "local")
            {
                local = true;
                Begin();
                return; // don't use the menu click as "any key"
            }
            if (action == "create" || (action != null && action.StartsWith("join:")))
            {
                Application.runInBackground = true;
                waitingCode = null;
                Granny_Screen("waiting", "");
                room = new PeerRoom(action == "create" ? "" : action.Substring(5));
            }
            return;
        }

        room.Poll();
        if (room.Error != null)
        {
            Leave(room.Error);
            return;
        }
        if (!room.Ready)
        {
            if (waitingCode != room.Code)
            {
                waitingCode = room.Code;
                Granny_Screen("waiting", waitingCode ?? "");
            }
            return;
        }

        if (!started) Begin();
        if (room.IsHost)
        {
            Simulate = true;
            Advance = game.Phase == MatchPhase.Title ? action == "start" || room.StartRequested :
                game.Phase != MatchPhase.Play && (action == "restart" || room.RestartRequested);
        }
        else
        {
            room.Sample(out var a, out var b, out float blend);
            guest.Render(a, b, blend);
            purpleWins = a.purpleWins;
            yellowWins = a.yellowWins;

            string request = null;
            GrannyButtons keys = GrannyButtons.None;
            if (a.phase == MatchPhase.Play) keys = guestInput.Poll();
            else if (a.phase == MatchPhase.Title)
            {
                if (Input.anyKeyDown || action == "start") request = "Start";
            }
            else if (Input.GetKeyDown(KeyCode.Space) || action == "restart") request = "Restart";
            room.SendInput(keys, request);
        }
    }

    private void LateUpdate()
    {
        if (!started || room == null) return;
        MatchPhase phase = game.Phase;
        if (displayed != phase)
        {
            displayed = phase;
            if (room.IsHost)
            {
                if (phase == MatchPhase.PurpleWon) purpleWins++;
                if (phase == MatchPhase.YellowWon) yellowWins++;
            }
            string view = phase == MatchPhase.Title ? "title" : phase == MatchPhase.Play ? "play" : "win";
            Granny_Screen(view, (room.IsHost ? "1" : "2") + "," + purpleWins + "," + yellowWins);
        }
        if (room.IsHost) room.Publish(game, purpleWins, yellowWins);
    }

    private void Leave(string message)
    {
        room?.Close();
        room = null;
        Application.runInBackground = background;
        Simulate = false;
        if (!started) { ShowMenu(message); return; }

        // Restore every original component, pool and coroutine on both sides.
        notice = message;
        SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    private void OnDestroy()
    {
        room?.Close();
        Application.runInBackground = background;
    }
}
