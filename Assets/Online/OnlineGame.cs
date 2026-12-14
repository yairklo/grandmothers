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
    [DllImport("__Internal")] private static extern int Granny_Pad(int player);
    [DllImport("__Internal")] private static extern void Granny_Screen(string mode, string text);
    [DllImport("__Internal")] private static extern void Granny_BotMenu();
    [DllImport("__Internal")] private static extern string Granny_BotAction();
#else
    private static string Granny_Action() => null;
    private static int Granny_Pad(int player) => 0;
    private static void Granny_Screen(string mode, string text) { }
    private static void Granny_BotMenu() { }
    private static string Granny_BotAction() => null;
#endif

    private static string notice = "";
    private GameController game;
    private PeerRoom room;
    private GuestBoard guest;
    private IGrannyInput guestInput;
    private MatchPhase? displayed;
    private bool local, started, background;
    private BotLevel? bot; // vs Bot: the human is purple (P1), the bot drives yellow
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
        Granny_BotMenu();
    }

    private static IGrannyInput KeyboardAndPad(int player) =>
        new KeyboardGrannyInput(player, () => (GrannyButtons)Granny_Pad(player));

    private void Begin()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = true;
#endif
        started = true;
        if (local)
        {
            game.Players[0].Controls = KeyboardAndPad(1);
            game.Players[1].Controls = KeyboardAndPad(2);
        }
        else if (bot.HasValue)
        {
            game.Players[0].Controls = KeyboardAndPad(1);
            game.Players[1].Controls = new BotGrannyInput(game.Players[1], game, bot.Value);
        }
        else if (room.IsHost)
        {
            game.Players[0].Controls = KeyboardAndPad(1);
            game.Players[1].Controls = new RemoteGrannyInput(room);
        }
        else
        {
            guest = new GuestBoard(game);
            guestInput = KeyboardAndPad(2);
        }
    }

    private void UpdateSimulationControls(string action)
    {
        Simulate = true;
        if (game.Phase == MatchPhase.Title)
            Advance = action == "start" || room?.StartRequested == true;
        else if (game.Phase != MatchPhase.Play)
            Advance = action == "restart" || room?.RestartRequested == true;
    }

    private void Update()
    {
        Advance = false;
        string action = Granny_Action();
        if (bot.HasValue && action == "leave")
        {
            Leave("");
            return;
        }
        if (local || bot.HasValue)
        {
            UpdateSimulationControls(action);
            return;
        }

        if (action == "leave" || (room != null && Input.GetKeyDown(KeyCode.Escape)))
        {
            Leave("");
            return;
        }

        if (room == null)
        {
            string botAction = Granny_BotAction(); // the menu's vs Bot entry, see GrannyBot.jslib
            if (action == null && botAction != null && botAction.StartsWith("bot:") &&
                BotSettings.TryParse(botAction.Substring(4), out BotLevel level))
            {
                bot = level;
                Begin();
                return; // don't use the menu click as "any key"
            }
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
            UpdateSimulationControls(action);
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
        if (!started || (!local && !bot.HasValue && room == null)) return;
        MatchPhase phase = game.Phase;
        if (displayed != phase)
        {
            displayed = phase;
            if (Hosting || bot.HasValue)
            {
                if (phase == MatchPhase.PurpleWon) purpleWins++;
                if (phase == MatchPhase.YellowWon) yellowWins++;
            }
            string view = phase == MatchPhase.Title ? "title" : phase == MatchPhase.Play ? "play" : "win";
            if (local) Granny_Screen("local", view);
            // vs Bot reuses the online views: P1's pad only, Leave, and the score.
            else Granny_Screen(view, (bot.HasValue || room.IsHost ? "1" : "2") + "," + purpleWins + "," + yellowWins);
        }
        if (Hosting) room.Publish(game, purpleWins, yellowWins);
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
