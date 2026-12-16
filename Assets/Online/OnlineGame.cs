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
    [DllImport("__Internal")] private static extern void Granny_Team(string info);
    [DllImport("__Internal")] private static extern int Granny_Character(int seat);
    [DllImport("__Internal")] private static extern void Granny_Characters(string list);
    [DllImport("__Internal")] private static extern void Granny_BotMenu();
    [DllImport("__Internal")] private static extern string Granny_BotAction();
#else
    private static string Granny_Action() => null;
    private static int Granny_Pad(int player) => 0;
    private static void Granny_Screen(string mode, string text) { }
    private static void Granny_Team(string info) { }
    private static int Granny_Character(int seat) => 0;
    private static void Granny_Characters(string list) { }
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
    private GameRules rules; // of the room this player hosts; a guest learns them from the snapshots
    private BotLevel? bot;
    private int human; // vs Bot: the player's side, 0 purple or 1 yellow. The bot drives the other one
    private string waitingCode;
    private int purpleWins, yellowWins;

    // Team rooms (see TeamRoster). The host owns the roster; everyone knows
    // the mode, their own slot and, from the snapshots, the occupied slots.
    private TeamRoster roster;
    private TeamPick? teams;
    private int seat = TeamRoster.Free;
    private int teamMask;
    private string roomCode, teamInfo;
    private TeamLabels labels;

    // Who plays whom. This device decides for local, bot and hosted games. A
    // guest asks the host and sees the answer in the snapshots.
    private readonly GrannyCharacter[] cast = new GrannyCharacter[TeamRoster.Slots];
    private readonly int[] settled = new int[TeamRoster.Slots]; // team rooms: 1 + the player each slot's character is for
    private GrannyCharacter botCharacter;
    private bool betweenRounds;
    private int wishSent = -1;
    private string castShown;

    internal bool Simulate { get; private set; }
    internal bool Advance { get; private set; }
    internal bool Hosting => room != null && room.IsHost;
    internal bool TeamHost => roster != null;
    internal bool IsMine(Grandmother player) => !local && started &&
        (teams.HasValue ? game.LocalTeammate == player : game.Players[bot.HasValue || Hosting ? 0 : 1] == player);
    internal int Seat => seat; // team rooms: this screen's slot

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
        if (Hosting) game.SetRules(rules);
        if (local)
        {
            game.Players[0].Controls = KeyboardAndPad(1);
            game.Players[1].Controls = KeyboardAndPad(2);
        }
        else if (bot.HasValue)
        {
            game.Players[human].Controls = KeyboardAndPad(human + 1);
            game.Players[1 - human].Controls = new BotGrannyInput(game.Players[1 - human], game, bot.Value);
        }
        else if (roster != null)
        {
            ApplyRoster();
        }
        else if (room.IsHost)
        {
            game.Players[0].Controls = KeyboardAndPad(1);
            game.Players[1].Controls = new RemoteGrannyInput(room.Guest);
        }
        else
        {
            guest = new GuestBoard(game);
            guestInput = teams.HasValue ? SeatInput(seat) : KeyboardAndPad(2);
        }
    }

    // A team player uses their side's keys and touch pad: purple WASD + G, yellow arrows + L.
    private static IGrannyInput SeatInput(int slot) =>
        slot == TeamRoster.Free ? null : KeyboardAndPad(TeamRoster.TeamOf(slot));

    private void EnableTeams(TeamPick mode)
    {
        teams = mode;
        game.EnableTeams();
        labels = new TeamLabels(game.TeamSlots);
        labels.SetLocal(seat);
    }

    private void SetSeat(int slot)
    {
        if (seat == slot) return;
        seat = slot;
        displayed = null; // show this side's touch pad
        labels?.SetLocal(slot);
        if (guest != null) guestInput = SeatInput(slot);
    }

    // Host: seat newcomers, free the slots of those who left and take side
    // picks: anyone in the lobby, or a newcomer who has no side yet.
    private void UpdateRoster(string action)
    {
        bool changed = false;
        foreach (int id in room.Joined)
        {
            roster.Join(id);
            room.SendTo(id, TeamRoster.SeatMessage(roster.Mode, roster.SlotOf(id)));
            changed = true;
        }
        foreach (int id in room.Left) changed |= roster.Leave(id) != TeamRoster.Free;
        foreach (int id in room.Members)
        {
            if (!TryPick(id, room.InputOf(id).Pick)) continue;
            room.SendTo(id, TeamRoster.SeatMessage(roster.Mode, roster.SlotOf(id)));
            changed = true;
        }
        if (action != null && action.StartsWith("pick:") && action.Length == 6)
            changed |= TryPick(TeamRoster.Host, action[5] - '0');
        if (changed) ApplyRoster();
    }

    private bool TryPick(int member, int team) =>
        team != 0 && roster.Mode == TeamPick.Choose &&
        (game.Phase == MatchPhase.Title || roster.SlotOf(member) == TeamRoster.Free) &&
        roster.Pick(member, team) != TeamRoster.Free;

    private void ApplyRoster()
    {
        for (int slot = 0; slot < TeamRoster.Slots; slot++)
        {
            int owner = roster.OwnerOf(slot);
            if (owner == TeamRoster.Free)
            {
                game.Despawn(slot);
                continue;
            }
            game.Spawn(slot);
            game.TeamSlots[slot].Controls = owner == TeamRoster.Host
                ? KeyboardAndPad(TeamRoster.TeamOf(slot)) : new RemoteGrannyInput(room.InputOf(owner));
        }
        SetSeat(roster.SlotOf(TeamRoster.Host));
    }

    // On the title screen everyone can change. During a round only a team
    // player who just joined gets hers.
    private void UpdateCast()
    {
        bool title = game.Phase == MatchPhase.Title;
        if (title && !betweenRounds) botCharacter = (GrannyCharacter)Random.Range(0, CharacterPower.Count);
        betweenRounds = title;
        if (roster == null)
        {
            if (!title) return;
            if (bot.HasValue)
            {
                Cast(human, CharacterByte.Valid(Granny_Character(0)));
                Cast(1 - human, botCharacter);
                return;
            }
            Cast(0, CharacterByte.Valid(Granny_Character(0)));
            Cast(1, CharacterByte.Valid(local ? Granny_Character(1) : room.Guest.Character));
            return;
        }
        int mask = roster.Mask;
        for (int slot = 0; slot < TeamRoster.Slots; slot++)
        {
            int owner = roster.OwnerOf(slot);
            if (owner == TeamRoster.Free)
            {
                settled[slot] = 0;
                continue;
            }
            if (!title && settled[slot] == owner + 1) continue;
            int wish = owner == TeamRoster.Host ? Granny_Character(0) : room.InputOf(owner)?.Character ?? -1;
            if (wish >= 0) settled[slot] = owner + 1;
            Cast(slot, CharacterPicks.Resolve(slot, CharacterByte.Valid(wish), cast, mask, true));
        }
    }

    private void Cast(int slot, GrannyCharacter who)
    {
        cast[slot] = who;
        game.Everyone[slot].SetCharacter(who);
    }

    // For the page's picker: the character of every slot, -1 for an empty one.
    private void ShowCast()
    {
        int mask = teams.HasValue ? teamMask : 3;
        var list = new System.Text.StringBuilder();
        for (int slot = 0; slot < TeamRoster.Slots; slot++)
        {
            if (slot > 0) list.Append(',');
            list.Append((mask & (1 << slot)) == 0 ? -1 : (int)game.Everyone[slot].Character);
        }
        string now = list.ToString();
        if (now != castShown) Granny_Characters(castShown = now);
    }

    private static string RulesName(GameRules rules) => rules == GameRules.Extended ? "extended" : "classic";

    // The lobby, HUD and end screen in room.js, as JSON.
    private string TeamInfo(MatchPhase phase)
    {
        var picks = new System.Text.StringBuilder();
        for (int team = TeamRoster.Purple; team <= TeamRoster.Yellow; team++)
        {
            if (teams != TeamPick.Choose || (phase != MatchPhase.Title && seat != TeamRoster.Free) ||
                !TeamRoster.CanPick(teamMask, seat, team)) continue;
            if (picks.Length > 0) picks.Append(',');
            picks.Append(team);
        }
        bool ready = TeamRoster.Count(teamMask, TeamRoster.Purple) > 0 && TeamRoster.Count(teamMask, TeamRoster.Yellow) > 0;
        int winner = phase == MatchPhase.PurpleWon ? 1 : phase == MatchPhase.YellowWon ? 2 : 0;
        return "{\"mode\":\"" + (teams == TeamPick.Choose ? "choose" : "random") + "\",\"rules\":\"" +
               RulesName(game.Rules) + "\",\"code\":\"" + roomCode +
               "\",\"you\":" + seat + ",\"mask\":" + teamMask + ",\"picks\":[" + picks + "],\"host\":" +
               (TeamHost ? "true" : "false") + ",\"ready\":" + (ready ? "true" : "false") +
               ",\"winner\":" + winner + "}";
    }

    private void UpdateSimulationControls(string action)
    {
        Simulate = true;
        if (roster != null)
        {
            // Only the team host starts and continues rounds, once both sides have players.
            if (game.Phase == MatchPhase.Title) Advance = action == "start" && roster.CanStart;
            else if (game.Phase != MatchPhase.Play) Advance = action == "restart";
            return;
        }
        if (game.Phase == MatchPhase.Title)
            Advance = action == "start" || room?.StartRequested == true;
        else if (game.Phase != MatchPhase.Play)
            Advance = action == "restart" || room?.RestartRequested == true;
    }

    private void Update()
    {
        Advance = false;
        string action = Granny_Action();
        if ((local || bot.HasValue) && action == "leave")
        {
            Leave("");
            return;
        }
        if (local || bot.HasValue)
        {
            UpdateCast();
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
            GameRules botRules = RulesCommand.Take(ref botAction);
            GameRules asked = RulesCommand.Take(ref action);
            bool yellow = botAction != null && botAction.EndsWith(":2"); // "bot:easy" plays purple, "bot:easy:2" yellow
            if (yellow) botAction = botAction.Substring(0, botAction.Length - 2);
            if (action == null && botAction != null && botAction.StartsWith("bot:") &&
                BotSettings.TryParse(botAction.Substring(4), out BotLevel level))
            {
                bot = level;
                human = yellow ? 1 : 0;
                game.SetRules(botRules);
                Begin();
                return; // don't use the menu click as "any key"
            }
            if (action == "local")
            {
                local = true;
                game.SetRules(asked);
                Begin();
                return; // don't use the menu click as "any key"
            }
            bool team = action == "team:random" || action == "team:choose";
            if (action == "create" || team || (action != null && action.StartsWith("join:")))
            {
                Application.runInBackground = true;
                waitingCode = null;
                rules = asked;
                Granny_Screen("waiting", "");
                roomCode = action.StartsWith("join:") ? action.Substring(5) : "";
                if (team)
                {
                    var mode = action == "team:choose" ? TeamPick.Choose : TeamPick.Random;
                    roster = new TeamRoster(mode, n => Random.Range(0, n));
                    seat = roster.SlotOf(TeamRoster.Host);
                    EnableTeams(mode);
                }
                room = new PeerRoom(roomCode, team ? TeamRoster.Slots - 1 : 1);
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
                Granny_Screen("waiting", waitingCode == null ? "" : waitingCode + "," + RulesName(rules));
            }
            return;
        }

        if (!room.IsHost && room.Teams.HasValue)
        {
            if (!teams.HasValue) EnableTeams(room.Teams.Value);
            SetSeat(room.Seat);
        }
        if (!started) Begin();
        if (room.IsHost)
        {
            if (roster != null)
            {
                roomCode = room.Code;
                UpdateRoster(action);
                teamMask = roster.Mask;
            }
            UpdateCast();
            UpdateSimulationControls(action);
        }
        else
        {
            room.Sample(out var a, out var b, out float blend);
            guest.Render(a, b, blend);
            while (room.TakeEvent(out RoundEvent item)) game.Director.Play(item);
            purpleWins = a.purpleWins;
            yellowWins = a.yellowWins;
            teamMask = a.mask;

            string request = null;
            GrannyButtons keys = GrannyButtons.None;
            if (teams.HasValue)
            {
                // The host starts team rounds. Guests only move and pick sides.
                if (a.phase == MatchPhase.Play && guestInput != null) keys = guestInput.Poll();
                if (action == "pick:1" || action == "pick:2") request = "Pick" + action[5];
            }
            else if (a.phase == MatchPhase.Play) keys = guestInput.Poll();
            else if (a.phase == MatchPhase.Title)
            {
                if ((game.Rules == GameRules.Extended ? Input.GetKeyDown(KeyCode.Space) : Input.anyKeyDown) || action == "start") request = "Start";
            }
            else if (Input.GetKeyDown(KeyCode.Space) || action == "restart") request = "Restart";
            int wish = Granny_Character(0);
            if (request == null && keys == GrannyButtons.None && wish != wishSent)
                request = "Char" + (int)CharacterByte.Valid(wishSent = wish);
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
            int won = phase == MatchPhase.PurpleWon ? 1 : phase == MatchPhase.YellowWon ? 2 : 0;
            string extra = game.Rules == GameRules.Extended
                ? ",extended," + won + "," + (bot.HasValue ? "bot" : teams.HasValue ? "team" : "duel")
                : "";
            if (local) Granny_Screen("local", view + extra);
            // vs Bot reuses the online views: the player's own pad only, Leave, and the score.
            // A team player's pad is their side's; "0" shows none until they pick one.
            else Granny_Screen(view, (teams.HasValue ? seat == TeamRoster.Free ? "0" : TeamRoster.TeamOf(seat).ToString() :
                bot.HasValue ? (human + 1).ToString() : room.IsHost ? "1" : "2") + "," + purpleWins + "," + yellowWins +
                (extra.Length != 0 ? extra : room == null ? "" : "," + RulesName(game.Rules)));
            teamInfo = null;
        }
        if (teams.HasValue)
        {
            labels.Follow();
            string info = TeamInfo(phase);
            if (info != teamInfo) Granny_Team(teamInfo = info);
        }
        ShowCast();
        if (Hosting) room.Publish(game, purpleWins, yellowWins);
    }

    private void Leave(string message)
    {
        room?.Close();
        room = null;
        Application.runInBackground = background;
        Simulate = false;
        if (!started && !teams.HasValue) { ShowMenu(message); return; }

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
