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

    private const int MaxCars = 10;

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

    // ---- Chaos hooks -------------------------------------------------------------------------------
    public static GameController Instance { get; private set; }

    /// <summary>True once Start() has built the cars and found the grannies.</summary>
    public bool IsReady { get; private set; }
    public bool IsGameRunning => isGameRunning;
    public bool IsGameOver => isGameOver;
    public Grandmother[] Grandmothers => grandmothers;
    public int LaneCount => MaxCars;

    /// <summary>
    /// Set by TouchControls when the screen is tapped: starts a match on the title screen (like any key) and returns to
    /// the title from the win screen (like Space). Consumed on the next Update.
    /// </summary>
    public static bool TouchTapPending;

    /// <summary>Raised when a match begins (any key on the title screen).</summary>
    public static event Action MatchStarted;
    /// <summary>Raised when a granny crosses (winner id 1 or 2) or the players bail out to the title (0).</summary>
    public static event Action<int> MatchEnded;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>World X of a traffic lane (0..9).</summary>
    public float LaneX(int lane)
    {
        return carsPos[Mathf.Clamp(lane, 0, MaxCars - 1)];
    }

    public bool LaneGoesUp(int lane)
    {
        return carsDirections[Mathf.Clamp(lane, 0, MaxCars - 1)].Equals("up");
    }

    /// <summary>Adds one more car to a lane (used by the escalating-traffic ramp). Returns the new, inactive car.</summary>
    public Car SpawnExtraCar(int lane)
    {
        Car car = SpawnCar(lane, Random.Range(0f, 14f));
        car.WrapStagger = 10f;
        return car;
    }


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
            cars[i] = SpawnCar(i, 0f);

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
        IsReady = true;
    }

    // Builds one car for a lane. Lane entry is the field edge the lane's cars drive in from.
    private Car SpawnCar(int i, float extraDistance)
    {
        var curPos = carsDirections[i].Equals("up")
            ? new Vector2(carsPos[i], -fieldLimit - extraDistance)
            : new Vector2(carsPos[i], fieldLimit + extraDistance);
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
        bool tap = TouchTapPending;
        TouchTapPending = false;

        if (((Input.GetKey(KeyCode.Space) || tap) && isGameOver) || 
            (Input.GetKey(KeyCode.Escape) && isGameRunning))
        {
            
            StartCoroutine(FadeOut(crossTheRoad));
            StartCoroutine(FadeOut(imagePlayer1Won));
            StartCoroutine(FadeOut(imagePlayer2Won));

            /*foreach (var car in cars)
                car.EndGame();*/
            foreach (var granny in grandmothers)
                granny.StartGame();

            StartCoroutine(FadeIn(imageStartGame));

            bool wasRunning = isGameRunning;
            isGameRunning = false;
            isGameOver = false;
            if (wasRunning && MatchEnded != null) MatchEnded(0);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) && !isGameRunning) 
        {
            Application.Quit();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #endif
        }
        
        
        if ((Input.anyKeyDown || tap) && !isGameRunning)
        {
            StartCoroutine(FadeOut(imageStartGame));
            StartCoroutine(FadeInOut(crossTheRoad));
            foreach (var granny in grandmothers)
                granny.StartGame();
            /*foreach (var car in cars)
            {
                car.gameObject.SetActive(true);
                car.StartGame();
            }*/

            isGameRunning = true;
            if (MatchStarted != null) MatchStarted();
        }

        if (grandmothers[0].WhoWon() == 1 && !isGameOver)
        {
            winningSound.Play();
            isGameOver = true;
            if (MatchEnded != null) MatchEnded(1);
            /*foreach (var car in cars)
                car.EndGame();*/
            StartCoroutine(FadeIn(imagePlayer1Won));
        }
        else if (grandmothers[1].WhoWon() == 2 && !isGameOver)
        {
            winningSound.Play();
            isGameOver = true;
            if (MatchEnded != null) MatchEnded(2);
            /*foreach (var car in cars)
                car.EndGame();*/
            StartCoroutine(FadeIn(imagePlayer2Won));
        }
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