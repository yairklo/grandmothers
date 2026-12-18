using System;
using System.Collections;
using System.Collections.Generic;
using GrannyChaos;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public class GameController : MonoBehaviour
{
    [SerializeField] private AudioSource winningSound;
    [SerializeField] private GameObject carsParent;
    [SerializeField] private float fieldLimit = 30;
    [SerializeField] private bool controlCarsPositions;
    [SerializeField] private bool longPress;

    [SerializeField] private float[] carsPositions =
        { -36.8f, -25.5f, -20.4f, -15.2f, -10.1f, 10.1f, 15.2f, 20.3f, 25.6f, 37f };

    [SerializeField] private string[] carsDirections =
        { "up", "down", "down", "up", "up", "down", "down", "up", "up", "down" };

    private const int MaxCars = WorldSnapshot.Lanes;

    private readonly Car[] cars = new Car[MaxCars];
    private float[] carsPos = { -36.8f, -25.5f, -20.4f, -15.2f, -10.1f, 10.1f, 15.2f, 20.3f, 25.6f, 37f };

    public static Sprite[] CarsTypes;
    private static bool _hasLoaded;
    public static int NumCarsTypes;
    private const string CarsFolder = "Sprites/cars";

    private GameObject startGameCanvas;
    private GameObject player1WonCanvas;
    private GameObject player2WonCanvas;
    private Grandmother[] grandmothers;
    private Image imageStartGame;
    private Image imagePlayer1Won;
    private Image imagePlayer2Won;
    private Image crossTheRoad;

    private bool isGameRunning;
    private bool isGameOver;
    private OnlineGame online;
    private int winner;
    private float roundClock;
    internal MatchStatsTracker Stats { get; } = new MatchStatsTracker();
    internal MatchStatsSnapshot LastRoundStats { get; private set; }
    internal Grandmother[] Players => grandmothers;
    // Team rooms only: eight slots, even purple and odd yellow (see TeamRoster).
    internal Grandmother[] TeamSlots { get; private set; }
    // Every granny there is, up to eight. Use with InPlay.
    internal Grandmother[] Everyone => TeamSlots ?? grandmothers;
    private static readonly float[] TeamOffsets = { 0, 6, -6, 12 }; // teammates start on the same island
    internal Car[] Cars => cars; // one per lane, and all that online snapshots carry
    // Those ten first, then the extra cars of an Extended round (inactive until they join).
    internal List<Car> Traffic { get; } = new List<Car>(MaxCars);
    internal float CarSpeedFactor { get; private set; } = 1;
    internal GameRules Rules { get; private set; }
    private ChaosDirector director; // only while Rules is Extended
    internal ChaosDirector Director => director;
    // The granny this screen plays in a team room, or null.
    internal Grandmother LocalTeammate => TeamSlots == null || online.Seat == TeamRoster.Free ? null : TeamSlots[online.Seat];
    // How fast the world runs during a Slow-Mo pickup, 1 otherwise.
    internal float WorldSpeed => director == null ? 1 : director.SlowFactor;
    internal bool ShowRulesHint => online == null && !isGameRunning; // no HTML menu: X switches the rules
    internal MatchPhase Phase => !isGameRunning ? MatchPhase.Title : !isGameOver ? MatchPhase.Play :
        winner == 1 ? MatchPhase.PurpleWon : MatchPhase.YellowWon;


    static void LoadCarsSprites()
    {
        CarsTypes = Resources.LoadAll<Sprite>(CarsFolder);
        NumCarsTypes = CarsTypes.Length;
        _hasLoaded = true;
    }

    // Start is called before the first frame update
    void Start()
    {
        isGameOver = false;
        isGameRunning = false;
        if (!_hasLoaded)
            LoadCarsSprites();

        if (controlCarsPositions)
            carsPos = carsPositions;

        // todo - Ask designers if there is a need for this command call!!!
        // Screen.SetResolution(1920, 1080, true);

        for (int i = 0; i < MaxCars; i++)
        {
            cars[i] = SpawnCar(i);
            Traffic.Add(cars[i]);
        }

        startGameCanvas = transform.GetChild(0).gameObject;
        imageStartGame = startGameCanvas.GetComponent<Transform>().GetChild(0).GetComponent<Image>();
        crossTheRoad = startGameCanvas.GetComponent<Transform>().GetChild(1).GetComponent<Image>();
        crossTheRoad.gameObject.SetActive(false);

        player1WonCanvas = transform.GetChild(1).gameObject;
        imagePlayer1Won = player1WonCanvas.GetComponent<Transform>().GetChild(0).GetComponent<Image>();

        player2WonCanvas = transform.GetChild(2).gameObject;
        imagePlayer2Won = player2WonCanvas.GetComponent<Transform>().GetChild(0).GetComponent<Image>();

        GameObject players = transform.GetChild(4).gameObject;
        grandmothers = new[]
        {
            players.transform.GetChild(0).GetComponent<Grandmother>(),
            players.transform.GetChild(1).GetComponent<Grandmother>()
        };

        if (PeerRoom.Supported)
        {
            online = gameObject.AddComponent<OnlineGame>();
            online.Init(this);
        }
    }

    private Car SpawnCar(int i)
    {
        var curPos = carsDirections[i].Equals("up")
            ? new Vector2(carsPos[i], -fieldLimit)
            : new Vector2(carsPos[i], fieldLimit);
        Quaternion carDirection = carsDirections[i].Equals("up")
            ? Quaternion.AngleAxis(180, Vector3.right)
            : Quaternion.identity;

        GameObject temp =
            Instantiate(Resources.Load("Car"), curPos, carDirection, carsParent.transform) as GameObject;
        if (temp == null)
        {
            throw new NullReferenceException("Car Prefab Not Found!");
        }

        temp.GetComponent<SpriteRenderer>().sprite = CarsTypes[Random.Range(0, NumCarsTypes)];

        Car car = temp.GetComponent<Car>();
        car.SetDirection(carsDirections[i]);
        car.SetDirection(carsDirections[i].Equals("up") ? Vector3.up : Vector3.down);
        car.SetId(i);
        return car;
    }

    // ---- Rules --------------------------------------------------------------

    // Choose the rules on the title screen, before a round. Everything Extended
    // adds belongs to its director and this scene: leaving to the menu reloads
    // the scene, and switching back to Classic takes it all away again.
    // replay: an online guest, who only shows the host's round.
    internal void SetRules(GameRules rules, bool replay = false)
    {
        if (isGameRunning || rules == Rules) return;
        Rules = rules;
        // Both original sprites say YOU WIN. Keep their alpha in snapshots,
        // but let the Extended WebGL page show the viewer-specific result.
        if (online != null)
            imagePlayer1Won.enabled = imagePlayer2Won.enabled = rules != GameRules.Extended;
        if (director != null) director.Shutdown();
        director = rules == GameRules.Extended ? ChaosDirector.Create(this, replay) : null;
    }

    internal float LaneX(int lane) => carsPos[lane];

    // One more car for a lane, inactive. The director decides when it joins.
    internal Car SpawnExtraCar(int lane, float wrapStagger)
    {
        Car car = SpawnCar(lane);
        car.WrapStagger = wrapStagger;
        car.gameObject.SetActive(false);
        Traffic.Add(car);
        return car;
    }

    internal void SetTrafficSpeed(float factor) => CarSpeedFactor = factor;

    // Back to the original ten cars at their own speed.
    internal void RemoveExtraTraffic()
    {
        CarSpeedFactor = 1;
        for (int i = MaxCars; i < Traffic.Count; i++) Destroy(Traffic[i].gameObject);
        Traffic.RemoveRange(MaxCars, Traffic.Count - MaxCars);
        foreach (Car car in Traffic) car.Restore();
    }

    public float GetFieldLimit()
    {
        return fieldLimit;
    }

    public bool IsLongPress()
    {
        return longPress;
    }

    // An Extended round always starts with the full pool: a fan of throws uses it up fast.
    private bool ResetThrows => Rules == GameRules.Extended || (online != null && (online.Hosting || online.TeamHost));

    private void Update()
    {
        if (online != null && !online.Simulate) return;
        bool advance = online != null && online.Advance;
        if (((Input.GetKey(KeyCode.Space) || advance) && isGameOver) ||
            (Input.GetKey(KeyCode.Escape) && isGameRunning))
        {
            
            StartCoroutine(FadeOut(crossTheRoad));
            StartCoroutine(FadeOut(imagePlayer1Won));
            StartCoroutine(FadeOut(imagePlayer2Won));

            /*foreach (var car in cars)
                car.EndGame();*/
            foreach (var granny in Everyone)
                if (InPlay(granny)) granny.StartGame(ResetThrows);

            StartCoroutine(FadeIn(imageStartGame));

            isGameRunning = false;
            isGameOver = false;
            Stats.CancelRound();
            if (director != null) director.OnBackToTitle();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) && !isGameRunning) 
        {
            Application.Quit();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #endif
        }
        
        
        // Editor and native builds: X on the title screen switches between Classic and Extended.
        if (online == null && !isGameRunning && Input.GetKeyDown(KeyCode.X))
        {
            SetRules(Rules == GameRules.Classic ? GameRules.Extended : GameRules.Classic);
            Debug.Log("Rules: " + Rules);
            return; // not "any key"
        }

        // A team room's lobby starts only from the host's Start button.
        bool anyKey = (online != null && Rules == GameRules.Extended ? Input.GetKeyDown(KeyCode.Space) : Input.anyKeyDown) && (online == null || !online.TeamHost);
        if ((anyKey || advance) && !isGameRunning)
        {
            if (online == null) ChooseDesktopOpponent();
            StartCoroutine(FadeOut(imageStartGame));
            StartCoroutine(FadeInOut(crossTheRoad));
            foreach (var granny in Everyone)
                if (InPlay(granny)) granny.StartGame(ResetThrows);
            /*foreach (var car in cars)
            {
                car.gameObject.SetActive(true);
                car.StartGame();
            }*/

            isGameRunning = true;
            roundClock = -Grandmother.HeldSeconds;
            StartRoundStats();
            if (director != null) director.OnRoundStarted();
        }

        if (isGameRunning && !isGameOver)
            roundClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        // Any granny reaching her flag wins the round for her side (purple first).
        int won = 0;
        int winnerSlot = -1;
        Grandmother[] all = Everyone;
        for (int slot = 0; slot < all.Length; slot++)
        {
            if (won != 0 || !InPlay(all[slot])) continue;
            won = all[slot].WhoWon();
            if (won != 0) winnerSlot = slot;
        }
        if (won != 0 && !isGameOver)
        {
            winningSound.Play();
            isGameOver = true;
            /*foreach (var car in cars)
                car.EndGame();*/
            winner = won;
            FinishRoundStats(winnerSlot, won);
            if (director != null) director.OnRoundWon();
            StartCoroutine(FadeIn(won == 1 ? imagePlayer1Won : imagePlayer2Won));
        }
    }

    // Free-for-all always uses both scene grannies. In a team room a slot plays
    // once it is spawned and its Start has run.
    internal bool InPlay(Grandmother granny) =>
        TeamSlots == null || (granny.gameObject.activeInHierarchy && granny.Ready);

    // Copy each scene granny three times for her team, before any of them
    // plays. Copies keep the original's name: BombManager compares names.
    internal void EnableTeams()
    {
        if (TeamSlots != null) return;
        var slots = new Grandmother[TeamRoster.Slots];
        for (int slot = 0; slot < slots.Length; slot++)
        {
            Grandmother source = grandmothers[slot % 2];
            if (slot < 2)
            {
                slots[slot] = source;
                continue;
            }
            Transform original = source.transform;
            Vector3 position = original.position + Vector3.up * TeamOffsets[slot / 2];
            GameObject copy = Instantiate(source.gameObject, position, original.rotation, original.parent);
            copy.SetActive(false); // before Start: it runs when the slot is first spawned
            copy.name = source.name;
            foreach (var shot in copy.GetComponentsInChildren<BombManager>(true)) Destroy(shot.gameObject);
            slots[slot] = copy.GetComponent<Grandmother>();
        }
        TeamSlots = slots;
    }

    internal void Spawn(int slot)
    {
        Grandmother granny = TeamSlots[slot];
        if (granny.gameObject.activeSelf) return;
        granny.Respawn();
        if (isGameRunning && !isGameOver) Stats.MarkActive(slot, granny.Character);
        // Teammates walk through each other.
        foreach (var own in granny.GetComponents<Collider2D>())
            for (int mate = slot % 2; mate < TeamSlots.Length; mate += 2)
            {
                if (mate == slot || !TeamSlots[mate].gameObject.activeInHierarchy) continue;
                foreach (var other in TeamSlots[mate].GetComponents<Collider2D>())
                    Physics2D.IgnoreCollision(own, other);
            }
    }

    internal int SlotOf(Grandmother granny) => granny == null ? -1 : Array.IndexOf(Everyone, granny);

    private bool CountingStats => isGameRunning && !isGameOver && (online == null || online.Simulate);

    private void StartRoundStats()
    {
        Grandmother[] all = Everyone;
        int mask = 0;
        for (int slot = 0; slot < all.Length; slot++)
            if (InPlay(all[slot])) mask |= 1 << slot;
        Stats.StartRound(mask, Rules == GameRules.Extended, TeamSlots != null);
        for (int slot = 0; slot < all.Length; slot++)
            if ((mask & (1 << slot)) != 0) Stats.MarkActive(slot, all[slot].Character);
    }

    private void FinishRoundStats(int winnerSlot, int winnerTeam)
    {
        Grandmother[] all = Everyone;
        var chars = new GrannyCharacter[all.Length];
        for (int slot = 0; slot < all.Length; slot++)
            chars[slot] = all[slot].Character;
        LastRoundStats = Stats.FinishRound(winnerSlot, winnerTeam, Math.Max(0f, roundClock), chars);
    }

    internal void RecordThrowKnockback(Grandmother shooter, Grandmother victim)
    {
        if (!CountingStats) return;
        Stats.RecordThrowKnockback(SlotOf(shooter), SlotOf(victim));
    }

    internal void RecordCarHit(Grandmother victim)
    {
        if (!CountingStats) return;
        Stats.RecordCarHit(SlotOf(victim));
    }

    internal void RecordPickup(Grandmother collector)
    {
        if (!CountingStats) return;
        Stats.RecordPickup(SlotOf(collector));
    }

    internal void RecordCurseCast(Grandmother caster)
    {
        if (!CountingStats) return;
        Stats.RecordCurseCast(SlotOf(caster));
    }

    internal void Despawn(int slot)
    {
        if (TeamSlots[slot].gameObject.activeSelf) TeamSlots[slot].Despawn();
    }

    // Editor and native builds have no HTML menu: on the title screen 1, 2 or 3
    // starts a round against an Easy, Medium or Hard bot as the yellow granny,
    // and any other key starts a 2-player round. X switches the rules first, see Update.
    private void ChooseDesktopOpponent()
    {
        BotLevel? level = null;
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) level = BotLevel.Easy;
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) level = BotLevel.Medium;
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) level = BotLevel.Hard;
        grandmothers[1].Controls = level.HasValue
            ? new BotGrannyInput(grandmothers[1], this, level.Value)
            : (IGrannyInput)new KeyboardGrannyInput(2);
    }

    private static float Alpha(Image image) => image.gameObject.activeSelf ? image.color.a : -1f;

    internal void CaptureScreens(float[] screens)
    {
        screens[0] = Alpha(imageStartGame);
        screens[1] = Alpha(crossTheRoad);
        screens[2] = Alpha(imagePlayer1Won);
        screens[3] = Alpha(imagePlayer2Won);
    }

    private static void Show(Image image, float alpha)
    {
        if (image.gameObject.activeSelf != (alpha >= 0)) image.gameObject.SetActive(alpha >= 0);
        if (alpha < 0) return;
        Color c = image.color;
        c.a = alpha;
        image.color = c;
    }

    internal void ShowScreens(WorldSnapshot frame)
    {
        bool wasOver = isGameOver;
        isGameRunning = frame.phase != MatchPhase.Title;
        isGameOver = frame.phase == MatchPhase.PurpleWon || frame.phase == MatchPhase.YellowWon;
        winner = frame.phase == MatchPhase.PurpleWon ? 1 : 2;
        if (isGameOver && !wasOver) winningSound.Play();
        Show(imageStartGame, frame.screens[0]);
        Show(crossTheRoad, frame.screens[1]);
        Show(imagePlayer1Won, frame.screens[2]);
        Show(imagePlayer2Won, frame.screens[3]);
    }

    private IEnumerator DelayForWinningSound()
    {
        winningSound.Play();
        yield return new WaitForSeconds(5);
    }

    private IEnumerator FadeOut(Image image)
    {
        Color c = image.color;

        for (float i = 0.25f; i >= 0; i -= Time.deltaTime)
        {
            image.color = new Color(c.r, c.g, c.b, i * 4);
            yield return null;
        }

        image.gameObject.SetActive(false);
    }

    private IEnumerator FadeIn(Image image)
    {
        image.gameObject.SetActive(true);
        Color c = image.color;
        for (float i = 0; i <= 0.25f; i += Time.deltaTime)
        {
            image.color = new Color(c.r, c.g, c.b, i * 4);
            yield return null;
        }

        image.color = new Color(c.r, c.g, c.b, 1);
    }
    
    private IEnumerator FadeInOut(Image image)
    {
        yield return new WaitForSeconds(0.25f);

        image.gameObject.SetActive(true);
        Color c = image.color;
        for (float i = 0; i <= 0.25f; i += Time.deltaTime)
        {
            image.color = new Color(c.r, c.g, c.b, i * 4);
            yield return null;
        }

        yield return new WaitForSeconds(3);
        
        for (float i = 0.25f; i >= 0; i -= Time.deltaTime)
        {
            image.color = new Color(c.r, c.g, c.b, i * 4);
            yield return null;
        }

        image.gameObject.SetActive(false);
    }
    
}