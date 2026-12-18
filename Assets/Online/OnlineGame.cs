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
    [DllImport("__Internal")] private static extern string Granny_Name(int seat);
    [DllImport("__Internal")] private static extern void Granny_Names(string json);
    [DllImport("__Internal")] private static extern void Granny_Stats(string json);
    [DllImport("__Internal")] private static extern void Granny_BotMenu();
    [DllImport("__Internal")] private static extern string Granny_BotAction();
#else
    private static string Granny_Action() => null;
    private static int Granny_Pad(int player) => 0;
    private static void Granny_Screen(string mode, string text) { }
    private static void Granny_Team(string info) { }
    private static int Granny_Character(int seat) => 0;
    private static void Granny_Characters(string list) { }
    private static string Granny_Name(int seat) => null;
    private static void Granny_Names(string json) { }
    private static void Granny_Stats(string json) { }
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

    // Bots fill the host's empty team places. Alone with them there is no room at all.
    private bool solo;
    private BotLevel teamLevel = BotLevel.Medium;
    private readonly BotGrannyInput[] teamBots = new BotGrannyInput[TeamRoster.Slots];
    private readonly int[] botWish = { -1, -1, -1, -1, -1, -1, -1, -1 }; // the host's choice, -1 for a random granny
    private readonly int[] botRolled = new int[TeamRoster.Slots];

    // Who plays whom. This device decides for local, bot and hosted games. A
    // guest asks the host and sees the answer in the snapshots.
    private readonly GrannyCharacter[] cast = new GrannyCharacter[TeamRoster.Slots];
    private readonly int[] settled = new int[TeamRoster.Slots]; // team rooms: 1 + the player each slot's character is for
    private GrannyCharacter botCharacter;
    private bool betweenRounds;
    private int wishSent = -1;
    private string castShown;

    // Player names (up to 8 slots) and end-of-round stats sync.
    private readonly string[] playerNames = new string[TeamRoster.Slots];
    private string nameSent, namesWireSent, namesJsonSent;
    private int guestNamesVersion = -1, guestStatsVersion = -1;

    internal bool Simulate { get; private set; }
    internal bool Advance { get; private set; }
    internal bool Hosting => room != null && room.IsHost;
    internal bool TeamHost => roster != null;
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
        if (labels == null) labels = new TeamLabels(game.Everyone);
        labels.SetLocal(LocalSeat());
    }

    private int LocalSeat() =>
        local ? -1 : teams.HasValue ? seat : bot.HasValue ? human : room != null ? (room.IsHost ? 0 : 1) : -1;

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
        if (room != null)
        {
            foreach (int id in room.Joined)
            {
                roster.Join(id);
                room.SendTo(id, TeamRoster.SeatMessage(roster.Mode, roster.SlotOf(id)));
                if (namesWireSent != null) room.SendTo(id, namesWireSent);
                if ((game.Phase == MatchPhase.PurpleWon || game.Phase == MatchPhase.YellowWon) && game.LastRoundStats != null)
                    room.SendTo(id, game.LastRoundStats.Encode());
                changed = true;
            }
            foreach (int id in room.Left) changed |= roster.Leave(id) != TeamRoster.Free;
            foreach (int id in room.Members)
            {
                if (!TryPick(id, room.InputOf(id).Pick)) continue;
                room.SendTo(id, TeamRoster.SeatMessage(roster.Mode, roster.SlotOf(id)));
                changed = true;
            }
        }
        if (action != null && action.StartsWith("pick:") && action.Length == 6)
            changed |= TryPick(TeamRoster.Host, action[5] - '0');
        else if (action != null && game.Phase == MatchPhase.Title) changed |= BotCommand(action);
        if (changed) ApplyRoster();
    }

    // The lobby's bot buttons, see room.js: "bot+:2" adds one to yellow, "bot-:5" removes slot 5,
    // "bot=:5:3" makes slot 5 play granny 3 (-1 random), and "bots:" takes fill, clear or a level.
    private bool BotCommand(string action)
    {
        if (action.StartsWith("bots:"))
        {
            string what = action.Substring(5);
            if (what == "fill") roster.FillWithBots();
            else if (what == "clear") roster.RemoveBots();
            else if (BotSettings.TryParse(what, out BotLevel level)) teamLevel = level;
            else return false;
            return true;
        }
        if (action.Length < 6 || !action.StartsWith("bot")) return false;
        int number = action[5] - '0';
        if (action.StartsWith("bot+:")) return roster.AddBot(number);
        if (action.StartsWith("bot-:")) return roster.RemoveBot(number);
        if (action.StartsWith("bot=:") && action.Length > 7 && number >= 0 && number < TeamRoster.Slots &&
            int.TryParse(action.Substring(7), out int who)) botWish[number] = who < CharacterPower.Count ? who : -1;
        return false;
    }

    private bool TryPick(int member, int team) =>
        team != 0 && roster.Mode == TeamPick.Choose &&
        (game.Phase == MatchPhase.Title || roster.SlotOf(member) == TeamRoster.Free) &&
        roster.Pick(member, team) != TeamRoster.Free;

    private void ApplyRoster()
    {
        // One against one is the bot of the duel. With more grannies about, bots throw less (BotSettings.InTeam).
        int playing = 0;
        for (int slot = 0; slot < TeamRoster.Slots; slot++) if (roster.OwnerOf(slot) != TeamRoster.Free) playing++;
        bool crowd = playing > 2;
        for (int slot = 0; slot < TeamRoster.Slots; slot++)
        {
            int owner = roster.OwnerOf(slot);
            if (owner == TeamRoster.Free)
            {
                game.Despawn(slot);
                continue;
            }
            game.Spawn(slot);
            Grandmother granny = game.TeamSlots[slot];
            if (owner != TeamRoster.Bot) teamBots[slot] = null;
            else if (teamBots[slot] == null || teamBots[slot].Level != teamLevel || teamBots[slot].Crowd != crowd)
                teamBots[slot] = new BotGrannyInput(granny, game, teamLevel, other => other.Id != granny.Id, crowd);
            granny.Controls = owner == TeamRoster.Bot ? teamBots[slot]
                : owner == TeamRoster.Host ? KeyboardAndPad(TeamRoster.TeamOf(slot))
                : (IGrannyInput)new RemoteGrannyInput(room.InputOf(owner));
        }
        SetSeat(roster.SlotOf(TeamRoster.Host));
    }

    // On the title screen everyone can change. During a round only a team
    // player who just joined gets hers.
    private void UpdateCast()
    {
        bool title = game.Phase == MatchPhase.Title;
        if (title && !betweenRounds)
        {
            botCharacter = (GrannyCharacter)Random.Range(0, CharacterPower.Count);
            for (int slot = 0; slot < TeamRoster.Slots; slot++) botRolled[slot] = Random.Range(0, CharacterPower.Count);
        }
        betweenRounds = title;
        if (roster == null)
        {
            if (!title) return;
            if (bot.HasValue)
            {
                Cast(human, CharacterByte.Valid(Granny_Character(0)));
                int wanted = Granny_Character(1); // -1: a random granny every round
                Cast(1 - human, wanted < 0 ? botCharacter : CharacterByte.Valid(wanted));
                return;
            }
            Cast(0, CharacterByte.Valid(Granny_Character(0)));
            Cast(1, CharacterByte.Valid(local ? Granny_Character(1) : room.Guest.Character));
            return;
        }
        // People choose first. Bots take what is left.
        int mask = roster.Mask, people = mask & ~roster.Bots;
        for (int i = 0; i < TeamRoster.Slots * 2; i++)
        {
            int slot = i % TeamRoster.Slots, owner = roster.OwnerOf(slot);
            bool isBot = owner == TeamRoster.Bot;
            if (owner == TeamRoster.Free) settled[slot] = 0;
            if (owner == TeamRoster.Free || isBot != i >= TeamRoster.Slots) continue;
            if (!title && settled[slot] == owner + 1) continue;
            int wish = isBot ? botWish[slot] < 0 ? botRolled[slot] : botWish[slot]
                : owner == TeamRoster.Host ? Granny_Character(0) : room.InputOf(owner)?.Character ?? -1;
            if (wish >= 0) settled[slot] = owner + 1;
            Cast(slot, CharacterPicks.Resolve(slot, CharacterByte.Valid(wish), cast, isBot || !title ? mask : people, true));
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

    // Host / local / bot / solo: resolve every active slot's name and broadcast to guests only on change.
    private void UpdateNames()
    {
        for (int slot = 0; slot < playerNames.Length; slot++) playerNames[slot] = "";
        if (local)
        {
            playerNames[0] = PlayerNames.Sanitize(Granny_Name(0), "Player 1");
            playerNames[1] = PlayerNames.Sanitize(Granny_Name(1), "Player 2");
        }
        else if (bot.HasValue)
        {
            playerNames[human] = PlayerNames.Sanitize(Granny_Name(0), "You");
            playerNames[1 - human] = PlayerNames.BotName(game.Players[1 - human].Character);
        }
        else if (roster != null)
        {
            for (int slot = 0; slot < TeamRoster.Slots; slot++)
            {
                int owner = roster.OwnerOf(slot);
                if (owner == TeamRoster.Free) continue;
                playerNames[slot] = owner == TeamRoster.Bot
                    ? PlayerNames.BotName(game.TeamSlots[slot].Character)
                    : owner == TeamRoster.Host
                        ? PlayerNames.Sanitize(Granny_Name(0), TeamRoster.Name(slot))
                        : PlayerNames.Sanitize(room?.InputOf(owner)?.Name, TeamRoster.Name(slot));
            }
        }
        else if (room != null && room.IsHost)
        {
            playerNames[0] = PlayerNames.Sanitize(Granny_Name(0), "Player 1");
            playerNames[1] = PlayerNames.Sanitize(room.Guest.Name, "Player 2");
        }

        if (Hosting)
        {
            string wire = PlayerNames.Encode(playerNames);
            if (wire != namesWireSent) room.Broadcast(namesWireSent = wire);
        }
    }

    private void ShowNames()
    {
        string json = PlayerNames.ToJsonArray(playerNames);
        if (json != namesJsonSent) Granny_Names(namesJsonSent = json);
    }

    // Slots played by bots: known to the host, and to guests from the snapshots.
    private int BotMask()
    {
        int mask = 0;
        for (int slot = 0; slot < TeamRoster.Slots; slot++)
            if ((teamMask & (1 << slot)) != 0 && game.TeamSlots[slot].PlayedByBot) mask |= 1 << slot;
        return mask;
    }

    private static string RulesName(GameRules rules) => rules == GameRules.Extended ? "extended" : "classic";

    // The lobby, HUD and end screen in room.js, as JSON.
    private string TeamInfo(MatchPhase phase, int bots)
    {
        var picks = new System.Text.StringBuilder();
        for (int team = TeamRoster.Purple; team <= TeamRoster.Yellow; team++)
        {
            if (teams != TeamPick.Choose || (phase != MatchPhase.Title && seat != TeamRoster.Free) ||
                !TeamRoster.CanPick(teamMask, seat, team, bots)) continue;
            if (picks.Length > 0) picks.Append(',');
            picks.Append(team);
        }
        bool ready = TeamRoster.Count(teamMask, TeamRoster.Purple) > 0 && TeamRoster.Count(teamMask, TeamRoster.Yellow) > 0;
        int winner = phase == MatchPhase.PurpleWon ? 1 : phase == MatchPhase.YellowWon ? 2 : 0;
        return "{\"mode\":\"" + (teams == TeamPick.Choose ? "choose" : "random") + "\",\"rules\":\"" +
               RulesName(game.Rules) + "\",\"code\":\"" + roomCode +
               "\",\"you\":" + seat + ",\"mask\":" + teamMask + ",\"picks\":[" + picks + "],\"host\":" +
               (TeamHost ? "true" : "false") + ",\"ready\":" + (ready ? "true" : "false") +
               ",\"winner\":" + winner + ",\"bots\":" + bots + ",\"level\":\"" +
               (TeamHost ? teamLevel.ToString().ToLowerInvariant() : "") + "\",\"solo\":" + (solo ? "true" : "false") +
               ",\"names\":" + PlayerNames.ToJsonArray(playerNames) + "}";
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
        if ((local || bot.HasValue || solo) && action == "leave")
        {
            Leave("");
            return;
        }
        if (local || bot.HasValue || solo)
        {
            if (solo)
            {
                UpdateRoster(action);
                teamMask = roster.Mask;
            }
            UpdateCast();
            UpdateNames();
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
            bool team = action != null && action.StartsWith("team:");
            if (team)
            {
                // "team:random", "team:choose" or "team:solo", and the level for bots: "team:solo:hard"
                string[] parts = action.Split(':');
                if (parts.Length > 2 && BotSettings.TryParse(parts[2], out BotLevel chosen)) teamLevel = chosen;
                action = "team:" + parts[1];
                if (action == "team:solo")
                {
                    solo = true;
                    roomCode = "";
                    roster = new TeamRoster(TeamPick.Choose, n => Random.Range(0, n));
                    roster.FillWithBots();
                    teamMask = roster.Mask;
                    seat = roster.SlotOf(TeamRoster.Host);
                    game.SetRules(asked);
                    EnableTeams(TeamPick.Choose);
                    Begin();
                    return; // don't use the menu click as "any key"
                }
            }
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
            UpdateNames();
            UpdateSimulationControls(action);
        }
        else
        {
            if (room.NamesVersion != guestNamesVersion)
            {
                guestNamesVersion = room.NamesVersion;
                for (int i = 0; i < playerNames.Length; i++) playerNames[i] = room.Names[i];
                if ((game.Phase == MatchPhase.PurpleWon || game.Phase == MatchPhase.YellowWon) && room.LatestStats != null)
                    Granny_Stats(room.LatestStats.ToJson(playerNames, LocalSeat()));
            }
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
            string myName = PlayerNames.Sanitize(Granny_Name(0));
            if (request == null && keys == GrannyButtons.None && wish != wishSent)
                request = "Char" + (int)CharacterByte.Valid(wishSent = wish);
            else if (request == null && keys == GrannyButtons.None && myName.Length > 0 && myName != nameSent)
                request = PlayerNames.RequestPrefix + (nameSent = myName);
            room.SendInput(keys, request);
        }
    }

    private void LateUpdate()
    {
        if (!started || (!local && !bot.HasValue && !solo && room == null)) return;
        MatchPhase phase = game.Phase;
        if (displayed != phase)
        {
            displayed = phase;
            if (Hosting || bot.HasValue || solo)
            {
                if (phase == MatchPhase.PurpleWon) purpleWins++;
                if (phase == MatchPhase.YellowWon) yellowWins++;
            }
            string view = phase == MatchPhase.Title ? "title" : phase == MatchPhase.Play ? "play" : "win";
            int won = phase == MatchPhase.PurpleWon ? 1 : phase == MatchPhase.YellowWon ? 2 : 0;
            // Classic also needs the winning side in the local browser, only on the result screen.
            string extra = game.Rules == GameRules.Extended || won != 0
                ? "," + RulesName(game.Rules) + "," + won + "," + (bot.HasValue ? "bot" : teams.HasValue ? "team" : "duel")
                : "";
            if (local) Granny_Screen("local", view + extra);
            // vs Bot reuses the online views: the player's own pad only, Leave, and the score.
            // A team player's pad is their side's; "0" shows none until they pick one.
            else Granny_Screen(view, (teams.HasValue ? seat == TeamRoster.Free ? "0" : TeamRoster.TeamOf(seat).ToString() :
                bot.HasValue ? (human + 1).ToString() : room.IsHost ? "1" : "2") + "," + purpleWins + "," + yellowWins +
                (extra.Length != 0 ? extra : room == null && !solo ? "" : "," + RulesName(game.Rules)));
            teamInfo = null;
            if ((phase == MatchPhase.PurpleWon || phase == MatchPhase.YellowWon) &&
                (local || bot.HasValue || solo || Hosting) && game.LastRoundStats != null)
            {
                if (Hosting) room.Broadcast(game.LastRoundStats.Encode());
                Granny_Stats(game.LastRoundStats.ToJson(playerNames, LocalSeat()));
            }
        }
        if (room != null && !room.IsHost && room.StatsVersion != guestStatsVersion && room.LatestStats != null)
        {
            guestStatsVersion = room.StatsVersion;
            Granny_Stats(room.LatestStats.ToJson(playerNames, LocalSeat()));
        }
        int bots = teams.HasValue ? BotMask() : bot.HasValue ? 1 << (1 - human) : 0;
        if (labels != null)
        {
            labels.SetLocal(LocalSeat());
            labels.SetBots(bots);
            labels.SetNames(playerNames);
            labels.Follow(phase == MatchPhase.Play);
        }
        if (teams.HasValue)
        {
            string info = TeamInfo(phase, bots);
            if (info != teamInfo) Granny_Team(teamInfo = info);
        }
        ShowCast();
        ShowNames();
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
