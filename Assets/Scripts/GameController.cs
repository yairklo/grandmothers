using System;
using System.Collections;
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
    internal Grandmother[] Players => grandmothers;
    internal Car[] Cars => cars;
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

            cars[i] = temp.GetComponent<Car>();
            cars[i].SetDirection(carsDirections[i]);
            cars[i].SetDirection(carsDirections[i].Equals("up") ? Vector3.up : Vector3.down);
            cars[i].SetId(i);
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

    public float GetFieldLimit()
    {
        return fieldLimit;
    }

    public bool IsLongPress()
    {
        return longPress;
    }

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
            foreach (var granny in grandmothers)
                granny.StartGame(online != null && online.Hosting);

            StartCoroutine(FadeIn(imageStartGame));

            isGameRunning = false;
            isGameOver = false;
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) && !isGameRunning) 
        {
            Application.Quit();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #endif
        }
        
        
        if ((Input.anyKeyDown || advance) && !isGameRunning)
        {
            if (online == null) ChooseDesktopOpponent();
            StartCoroutine(FadeOut(imageStartGame));
            StartCoroutine(FadeInOut(crossTheRoad));
            foreach (var granny in grandmothers)
                granny.StartGame(online != null && online.Hosting);
            /*foreach (var car in cars)
            {
                car.gameObject.SetActive(true);
                car.StartGame();
            }*/

            isGameRunning = true;
        }

        if (grandmothers[0].WhoWon() == 1 && !isGameOver)
        {
            winningSound.Play();
            isGameOver = true;
            /*foreach (var car in cars)
                car.EndGame();*/
            winner = 1;
            StartCoroutine(FadeIn(imagePlayer1Won));
        }
        else if (grandmothers[1].WhoWon() == 2 && !isGameOver)
        {
            winningSound.Play();
            isGameOver = true;
            /*foreach (var car in cars)
                car.EndGame();*/
            winner = 2;
            StartCoroutine(FadeIn(imagePlayer2Won));
        }
    }

    // Editor and native builds have no HTML menu: on the title screen 1, 2 or 3
    // starts a round against an Easy, Medium or Hard bot as the yellow granny,
    // and any other key starts a 2-player round.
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