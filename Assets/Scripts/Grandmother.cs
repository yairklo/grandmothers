using System;
using System.Collections;
using GrannyChaos;
using UnityEngine;
using Random = UnityEngine.Random;
using RandomS = System.Random;


internal interface IGrannyInput
{
    GrannyButtons Poll();
}

internal sealed class KeyboardGrannyInput : IGrannyInput
{
    private readonly bool first;
    private readonly Func<GrannyButtons> pad;
    private readonly StepGate gate = new StepGate();

    public KeyboardGrannyInput(int id, Func<GrannyButtons> pad = null)
    {
        first = id == 1;
        this.pad = pad;
    }

    public GrannyButtons Poll()
    {
        GrannyButtons keys = pad == null ? GrannyButtons.None : pad();
        if (Input.GetKeyDown(first ? KeyCode.W : KeyCode.UpArrow)) keys |= GrannyButtons.Up;
        if (Input.GetKeyDown(first ? KeyCode.S : KeyCode.DownArrow)) keys |= GrannyButtons.Down;
        if (Input.GetKeyDown(first ? KeyCode.D : KeyCode.RightArrow)) keys |= GrannyButtons.Right;
        if (Input.GetKeyDown(first ? KeyCode.A : KeyCode.LeftArrow)) keys |= GrannyButtons.Left;
        if (Input.GetKeyDown(first ? KeyCode.G : KeyCode.L)) keys |= GrannyButtons.Fire;
        return gate.Pass(keys, Time.unscaledTime);
    }
}

public class Grandmother : MonoBehaviour
{
    [SerializeField] private int id;
    [SerializeField] private float movementTime;
    [SerializeField] private float movementDistance;
    [SerializeField] private float fireCollDownTime = 0.8f;
    [SerializeField] private float loadingBombsPercentage;
    [SerializeField] private GameObject bombParent;
    [SerializeField] private AudioSource throwSound;
    [SerializeField] private AudioSource dizzySound;
    [SerializeField] private AudioSource hitByCarSound;
    [SerializeField] private AudioSource confusedSound;

    [SerializeField] private AudioSource hitByBombSound;

    // Types of the bombs
    private const int NumBombsEffects = 1;
    private const int GoBackToStart = 0; // Works Good
    private const int FreezeInPlace = 1; // Works Good
    private const int CrazyPointer = 2; // Works Good
    private const int CrazyDirections = 3; // Works Good

    private Vector3 moveDirection;
    private Transform t;
    private int curBombs;
    private const float RecoveryTime = 2;
    internal const float HeldSeconds = 3.75f; // at the start of a round

    private BombManager[] bombs;
    private const int MaxBombs = WorldSnapshot.PoolSize;
    private readonly int[] bombSprites = new int[MaxBombs];
    private bool bombHit;
    internal IGrannyInput Controls { get; set; }
    internal static GameObject[] BombTypes => _bombsTypes;
    private Vector3 startPosition;
    private float fireCoolDown = 0.8f;
    private const float FireCoolDownMax = 0.8f;

    private const float RightIslandX = 29.8f, LeftIslandX = -29.9f; //  MiddleIslandX = -1.8f
    private const float MiddleIslandLeftX = -6, MiddleIslandRightX = 5;

    private bool isBeaten;
    private Transform pointer;
    private const float PointerSpeed = 150, PointerSpeedLoseControl = 500;
    private bool isTurnRight;
    private SpriteRenderer spriteRenderer;

    private bool freezeOrNot;
    private Action[] randomDirections;
    private bool isUnderControl = true;
    private const float LoseControlTime = 5;
    private bool won;
    private int winner;
    
    private bool pointerIsUnderControl = true;
    private const float PointerLoseControlTime = 5;
    
    private static GameObject[] _bombsTypes;
    private static bool _hasLoaded;
    private const string BombsFolder = "Bombs";

    public Animator animator;
    private bool isLongPress;
    private GameController controller;

    static void LoadSprites()
    {
        _bombsTypes = Resources.LoadAll<GameObject>(BombsFolder);
        _hasLoaded = true;
    }

    // Start is called before the first frame update
    void Start()
    {
        // The WebGL lobby assigns the two sources when a mode is chosen.
        if (!PeerRoom.Supported) Controls = new KeyboardGrannyInput(id);
        won = false;
        winner = 0;
        if (!_hasLoaded)
            LoadSprites();
        
        randomDirections = new Action[] { MoveUp, MoveRight, MoveDown, MoveLeft };
        freezeOrNot = false;

        // Taking Components from this GameObject
        t = GetComponent<Transform>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        // The Grandma is looking right or left (in the beginning)
        isTurnRight = id == 1;

        // Initializing the Pointer of the shooting direction
        pointer = t.GetChild(0);
        InitPointerPosition();

        moveDirection = Vector3.zero;
        startPosition = t.position;
        isBeaten = false;
        controller = t.parent.parent.GetComponentInParent<GameController>();
        isLongPress = controller.IsLongPress();

        // Initializing the Bombs for each Grandma
        curBombs = 0;
        loadingBombsPercentage = (FireCoolDownMax - fireCoolDown) / FireCoolDownMax;
        bombs = new BombManager[MaxBombs]; // Jewelry, shoe, teeth, medicine, phone, radio, todo etc
        for (int i = 0; i < MaxBombs; i++)
        {
            bombSprites[i] = Random.Range(0, _bombsTypes.Length);
            GameObject bombToLoad = _bombsTypes[bombSprites[i]];
            GameObject temp = Instantiate(bombToLoad, pointer.position, Quaternion.identity, t);
            if (temp == null)
            {
                throw new NullReferenceException("Bomb Prefab Not Found!");
            }


            bombs[i] = temp.GetComponent<BombManager>();
            bombs[i].SetId(Random.Range(0, NumBombsEffects));
            
            // Sets each bomb's shooter, blue grandma ot red one
            bombs[i].SetShooter(this);
        }
        StartCoroutine(Move());
    }

    void Update()
    {
        if (Controls == null) return;
        GrannyButtons keys = Controls.Poll();
        if (powers != null)
        {
            keys = powers.Filter(keys);
            if (powers.IsFrozen) moveDirection = Vector3.zero;
        }
        if (!isBeaten)
        {
            SetMoveDirection(keys);
            PointerMove();
        }
        fireCoolDown -= Time.deltaTime;
        fireCoolDown = fireCoolDown < 0 ? 0 : fireCoolDown;
        float temp = (FireCoolDownMax - fireCoolDown) / FireCoolDownMax;
        loadingBombsPercentage = isBeaten ? 0 : temp >= 1 ? 1 : temp;

        if ((keys & GrannyButtons.Fire) != 0 && curBombs < MaxBombs && loadingBombsPercentage >= 1.0f)
            Fire();
        
    }


    private void MoveUp()
    {
        moveDirection = Vector3.up;
    }

    private void MoveDown()
    {
        moveDirection = Vector3.down;
    }

    private void MoveRight()
    {
        moveDirection = Vector3.right;
        if (!isTurnRight)
        {
            //t.Rotate(Vector3.up, 180);
            //PointerTurn();
            spriteRenderer.flipX = !spriteRenderer.flipX;
            isTurnRight = true;
        }
    }

    private void MoveLeft()
    {
        moveDirection = Vector3.left;
        if (isTurnRight)
        {
            //t.Rotate(Vector3.up, 180);
            //PointerTurn();
            spriteRenderer.flipX = !spriteRenderer.flipX;
            isTurnRight = false;
        }
    }


    private void InitPointerPosition()
    {
        pointer.RotateAround(t.position, Vector3.forward, Random.value * 360);
    }

    private void PointerLoseControl()
    {
        pointerIsUnderControl = false;
        StartCoroutine(PointerRecontrol());
    }

    private IEnumerator PointerRecontrol()
    {
        yield return new WaitForSeconds(PointerLoseControlTime);
        pointerIsUnderControl = true;
    }

    private void PointerMove()
    {
        float factor = powers == null ? 1 : powers.PointerSpeedFactor;
        if (pointerIsUnderControl)
            pointer.RotateAround(t.position, Vector3.forward, PointerSpeed * factor * Time.deltaTime);
        else
            pointer.RotateAround(t.position, Vector3.forward, PointerSpeedLoseControl * factor * Time.deltaTime);
    }
    

    public Vector3 GetPointerPosition()
    {
        return pointer.position;
    }

    private IEnumerator DelayForShootingAnimator(int i)
    {
        animator.SetBool("isShooting", true);
        //print("Before Shooting: " + animator.GetBool("isShooting"));
        bombs[i].gameObject.SetActive(true);

        yield return new WaitForSeconds(0.5f);
        
        animator.SetBool("isShooting", false);
        //print("After Shooting: " + animator.GetBool("isShooting"));
    }
    
    private void Fire()
    {
        throwSound.Play();
        if (powers != null)
        {
            FirePowered();
            return;
        }
        int i = Random.Range(0, MaxBombs);
        while (bombs[i].gameObject.activeInHierarchy)
            i = Random.Range(0, MaxBombs);

        bombs[i].transform.position = GetPointerPosition();
        bombs[i].SetDirection((GetPointerPosition() - t.position).normalized);
        StartCoroutine(DelayForShootingAnimator(i));
        curBombs++;
        fireCoolDown = fireCollDownTime;
        // throwSound.Stop();
    }

    // Extended rules: one throw, or a fan of them with the shotgun power.
    private void FirePowered()
    {
        Vector3 aim = (GetPointerPosition() - t.position).normalized;
        int wanted = powers.ThrowCount, fired = 0;
        for (int start = Random.Range(0, MaxBombs), n = 0; n < MaxBombs && fired < wanted; n++)
        {
            int i = (start + n) % MaxBombs;
            if (bombs[i].gameObject.activeInHierarchy) continue;
            bombs[i].transform.position = GetPointerPosition();
            bombs[i].SetDirection(Quaternion.AngleAxis(powers.ThrowAngle(fired, wanted), Vector3.forward) * aim);
            bombs[i].SetExtras(true, powers.CarBusterActive, powers.ThrowsAboveNight);
            StartCoroutine(DelayForShootingAnimator(i));
            curBombs++;
            fired++;
        }
        fireCoolDown = fireCollDownTime * powers.Character.CooldownFactor;
        powers.OnFired(fired);
    }

    public GameObject GetBombParent()
    {
        return bombParent;
    }
    

    private void ReturnLastIsland(int carId)
    {
        Vector3 position = t.position;
        switch (id)
        {
            case 2:
                t.position = carId switch
                {
                    < 1 => new Vector3(LeftIslandX, position.y, position.z),
                    < 5 => new Vector3(MiddleIslandLeftX, position.y, position.z),
                    < 9 => new Vector3(RightIslandX, position.y, position.z),
                    _ => startPosition
                };
                if (isTurnRight)
                {
                    //t.Rotate(Vector3.up, 180);
                    //PointerTurn();
                    spriteRenderer.flipX = !spriteRenderer.flipX;
                    isTurnRight = false;
                }

                break;
            case 1:
                t.position = carId switch
                {
                    > 8 => new Vector3(RightIslandX, position.y, position.z),
                    > 4 => new Vector3(MiddleIslandRightX, position.y, position.z),
                    > 0 => new Vector3(LeftIslandX, position.y, position.z),
                    _ => startPosition
                };

                if (!isTurnRight)
                {
                    //t.Rotate(Vector3.up, 180);
                    //PointerTurn();
                    spriteRenderer.flipX = !spriteRenderer.flipX;
                    isTurnRight = true;
                }

                break;
        }
    }

    public void AddToCurBombs(int other)
    {
        curBombs += other;
    }

    private void SetMoveDirection(GrannyButtons keys)
    {
        if ((keys & GrannyButtons.Up) != 0) MoveUp();
        if ((keys & GrannyButtons.Down) != 0) MoveDown();
        if ((keys & GrannyButtons.Right) != 0) MoveRight();
        if ((keys & GrannyButtons.Left) != 0) MoveLeft();
    }

    private IEnumerator Move()
    {
        yield return new WaitForSeconds(movementTime);
        t.position += moveDirection * StepDistance;
        if (powers != null && moveDirection != Vector3.zero) powers.Hopped();
        // Debug.Log("move");
        moveDirection = Vector3.zero;
        StartCoroutine(Move());
    }

    private IEnumerator FreezeMovement()
    {
        freezeOrNot = true;
        StartCoroutine(FadeInOut());
        yield return new WaitForSeconds(4);
        RecoverFading();
        freezeOrNot = false;
    }

    private void HitByBomb(int bombId, Grandmother shooter = null)
    {
        if (powers != null && powers.TryAbsorbBombHit()) return; // shield
        switch (bombId)
        {
            /*case FreezeInPlace:
                dizzySound.Play();
                // animator.SetBool("Freeze", true);
                StartCoroutine(FreezeMovement());
                // animator.SetBool("Freeze", false);
                // dizzySound.Stop();
                break;
            case CrazyPointer:
                // animator.SetBool("FastArrow", true);
                PointerLoseControl();
                animator.SetBool("FastArrow", false);
                break;*/
            case GoBackToStart:
                //dizzySound.Play();
                bombHit = true;
                controller?.RecordThrowKnockback(shooter, this);
                if (powers != null) powers.Character.Knocked();
                hitByBombSound.Play();
                //animator.SetBool("Dead", true);
                t.position = startPosition;
                switch (id)
                {
                    case 1 when !isTurnRight:
                        //t.Rotate(Vector3.up, 180);
                        //PointerTurn();
                        spriteRenderer.flipX = !spriteRenderer.flipX;
                        isTurnRight = true;
                        break;
                    case 2 when isTurnRight:
                        //t.Rotate(Vector3.up, 180);
                        //PointerTurn();
                        spriteRenderer.flipX = !spriteRenderer.flipX;
                        isTurnRight = false;
                        break;
                }
                
                InitPointerPosition();
                pointer.gameObject.SetActive(false);
                isBeaten = true;
                moveDirection = Vector3.zero;
                StartCoroutine(Recovery());
                //animator.SetBool("Dead", false);
                
                // animator.SetBool("LastIsland", true);
                // GoBack();
                // StartCoroutine(Recovery());
                // animator.SetBool("LastIsland", false);
                break;
            /*case CrazyDirections:
                confusedSound.Play();
                // animator.SetBool("Confused", true);
                LoseControl();
                animator.SetBool("Confused", false);
                break;*/
        }
    }

    private void RecoverFading()
    {
        Color c = spriteRenderer.color;
        spriteRenderer.color = new Color(c.r, c.g, c.b, 1);
    }

    private IEnumerator Recovery()
    {
        float time = powers == null ? RecoveryTime : RecoveryTime * powers.Character.RecoveryFactor;
        StartCoroutine(FadeInOut(time));
        yield return new WaitForSeconds(time);
        isBeaten = false;
        pointer.gameObject.SetActive(true);
        InitPointerPosition();
        RecoverFading();
    }

    private IEnumerator FadeInOut(float time = RecoveryTime)
    {
        Color c = spriteRenderer.color;
        for (int n = 0; n <= time * 2; n++)
        {
            for (float i = 0.25f; i >= 0; i -= Time.deltaTime)
            {
                spriteRenderer.color = new Color(c.r, c.g, c.b, i * 4);
                yield return null;
            }

            for (float i = 0; i <= 0.25f; i += Time.deltaTime)
            {
                spriteRenderer.color = new Color(c.r, c.g, c.b, i * 4);
                yield return null;
            }
        }
        // Extended: on slow frames the last step stops short and would leave her see-through, or gone, in the dark.
        if (powers != null && !isBeaten) RecoverFading();
    }
    
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.collider.name.StartsWith("Car"))
        {
            if (powers != null && powers.TryAbsorbCarHit(collision.collider)) return; // shield
            bombHit = false;
            controller?.RecordCarHit(this);
            if (powers != null) powers.Character.Knocked();
            hitByCarSound.Play();
            // return to last island
            ReturnLastIsland(collision.gameObject.GetComponent<Car>().GetId());
            //GoBack();
            pointer.gameObject.SetActive(false);
            isBeaten = true;
            moveDirection = Vector3.zero;
            StartCoroutine(Recovery());
        }
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        BombManager curBomb = col.gameObject.GetComponent<BombManager>();
        if (col.gameObject.CompareTag("Bomb") && curBomb.GetShooterId() != id)
            HitByBomb(curBomb.GetId(), curBomb.Shooter);

        string objectName = col.gameObject.name;
        if (!won && objectName.EndsWith("flag HD"))
        {
            if (objectName.StartsWith("purple") && id == 1)
            {
                won = true;
                winner = id;
            }else if (objectName.StartsWith("yellow") && id == 2)
            {
                won = true;
                winner = id;
            }
        }
    }

    public void StartGame(bool onlineRound = false)
    {
        t.position = startPosition;
        StartCoroutine(Stay());
        ResetRound(onlineRound);
    }

    private void ResetRound(bool onlineRound)
    {
        if (powers != null) powers.ClearAll();
        if (isTurnRight && id == 2 || !isTurnRight && id == 1)
        {
            //t.Rotate(Vector3.up, 180);
            //PointerTurn();
            spriteRenderer.flipX = !spriteRenderer.flipX;
            isTurnRight = !isTurnRight;
        }
        for (int i = 0; i < MaxBombs; i++)
        {
            bombs[i].gameObject.SetActive(false);
        }
        // In-flight throws disabled by an online rematch (or an Extended one) won't exit the field.
        if (onlineRound) curBombs = 0;
        fireCoolDown = 0.8f;
        isBeaten = false;
        isUnderControl = true;
        pointerIsUnderControl = true;
        won = false;
        winner = 0;
        freezeOrNot = false;
    }

    private IEnumerator Stay()
    {
        heldUntil = Time.time + 3.85f; // a little past the loop, which counts frame times
        for (float i = HeldSeconds; i >= 0; i -= Time.deltaTime)
        {
            t.position = startPosition;
            moveDirection = Vector3.zero;
            fireCoolDown = fireCollDownTime;
            yield return null;
        }
    }
    
    internal void Capture(WorldSnapshot frame, int player)
    {
        Vector3 aim = pointer.localPosition;
        frame.players[player] = new WorldSnapshot.Player {
            position = new WorldSnapshot.Point(t.position.x, t.position.y),
            aim = new WorldSnapshot.Point(aim.x, aim.y), angle = pointer.localEulerAngles.z,
            opacity = spriteRenderer.color.a, flipped = spriteRenderer.flipX,
            shooting = animator.GetBool("isShooting"), pointerVisible = pointer.gameObject.activeSelf,
            recovering = isBeaten, bombHit = bombHit,
            character = CharacterByte.Pack(Character, ShowsPowerSign, PlayedByBot)
        };
        for (int i = 0; i < MaxBombs; i++)
        {
            if (!bombs[i].gameObject.activeInHierarchy) continue;
            Transform shot = bombs[i].transform;
            frame.shots[player * MaxBombs + i] = new WorldSnapshot.Entity {
                active = true, sprite = bombSprites[i], angle = shot.eulerAngles.z,
                position = new WorldSnapshot.Point(shot.position.x, shot.position.y)
            };
        }
    }

    // Team rooms: Start has run, so the granny can move, throw and be captured.
    internal bool Ready => t != null;

    // Team rooms: put a granny into play, at once and also mid-round. Her
    // first spawn runs Start, later ones replace the coroutines that stopped
    // with her GameObject.
    internal void Respawn()
    {
        gameObject.SetActive(true);
        if (!Ready) return;
        StopAllCoroutines();
        t.position = startPosition;
        ResetRound(true);
        moveDirection = Vector3.zero;
        pointer.gameObject.SetActive(true);
        RecoverFading();
        animator.SetBool("isShooting", false);
        StartCoroutine(Move());
    }

    internal void Despawn()
    {
        if (Ready)
        {
            foreach (var bomb in bombs) bomb.gameObject.SetActive(false);
            curBombs = 0;
        }
        gameObject.SetActive(false);
    }

    internal void Render(WorldSnapshot.Player a, WorldSnapshot.Player b, float blend)
    {
        if (t == null)
        {
            // A guest's team copies never run Start: bind what playback needs.
            t = transform;
            spriteRenderer = GetComponent<SpriteRenderer>();
            pointer = t.GetChild(0);
        }
        SetCharacter(CharacterByte.Who(a.character));
        signFromHost = CharacterByte.Ready(a.character);
        botFromHost = CharacterByte.Bot(a.character);
        var pos = a.position.Towards(b.position, blend);
        t.position = new Vector3(pos.x, pos.y, t.position.z);
        var aim = a.aim.Towards(b.aim, blend);
        pointer.localPosition = new Vector3(aim.x, aim.y, 0);
        pointer.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(a.angle, b.angle, blend));
        pointer.gameObject.SetActive(a.pointerVisible);
        spriteRenderer.flipX = a.flipped;
        Color color = spriteRenderer.color;
        color.a = Mathf.Lerp(a.opacity, b.opacity, blend);
        spriteRenderer.color = color;
        if (a.shooting && !animator.GetBool("isShooting")) throwSound.Play();
        animator.SetBool("isShooting", a.shooting);
        if (a.recovering && !isBeaten) (a.bombHit ? hitByBombSound : hitByCarSound).Play();
        isBeaten = a.recovering;
    }

    // Read-only view for input sources such as BotGrannyInput. They still act
    // only through the buttons they return from Poll.
    internal int Id => id;
    internal bool IsRecovering => isBeaten;
    internal bool IsHeld => Time.time < heldUntil; // pinned to the start as a round begins
    private float heldUntil;
    internal Vector3 StartPosition => startPosition;
    internal float StepDistance => powers == null ? movementDistance : movementDistance * powers.HopMultiplier;
    // The same without a one-off long hop, for planning the hops after the next one.
    internal float SteadyStepDistance => powers == null ? movementDistance : movementDistance * powers.PickupHop;
    internal float StepTime => movementTime;
    internal bool CanFire => !isBeaten && bombs != null && curBombs < MaxBombs && loadingBombsPercentage >= 1.0f;
    internal int ShotCapacity => bombs == null ? 0 : bombs.Length;

    internal Vector3 AimDirection
    {
        get
        {
            if (pointer == null) return id == 2 ? Vector3.left : Vector3.right;
            Vector3 aim = pointer.position - transform.position;
            return aim.sqrMagnitude > 0 ? aim.normalized : Vector3.right;
        }
    }

    internal bool TryGetShot(int index, out Vector3 position, out Vector3 velocity)
    {
        BombManager shot = bombs != null && index >= 0 && index < bombs.Length ? bombs[index] : null;
        if (shot == null || !shot.gameObject.activeInHierarchy)
        {
            position = velocity = Vector3.zero;
            return false;
        }
        position = shot.transform.position;
        velocity = shot.Velocity;
        return true;
    }

    // ---- Character -----------------------------------------------------------
    // In Classic only a look. Its power is part of GrannyPowers.
    internal GrannyCharacter Character { get; private set; }
    private bool signFromHost, botFromHost; // online guests: as the host sent them
    internal bool PlayedByBot => Controls is BotGrannyInput || botFromHost;
    internal bool ShowsPowerSign => !isBeaten && (powers == null ? signFromHost : powers.SignReady || signFromHost);

    internal void SetCharacter(GrannyCharacter who)
    {
        if (who == Character) return;
        Character = who;
        if (powers != null) powers.Character.Reset(who);
        if (GetComponent<CharacterLook>() == null) gameObject.AddComponent<CharacterLook>();
    }

    // ---- Extended rules -----------------------------------------------------
    // Null in Classic, where none of the checks above does anything.
    private GrannyPowers powers;
    internal GrannyPowers Powers => powers;
    internal SpriteRenderer Body => spriteRenderer;
    internal Transform Pointer => pointer;

    internal void EnablePowers(ChaosDirector director)
    {
        powers = GetComponent<GrannyPowers>(); // a team copy may bring one along, not set up yet
        if (powers == null) powers = gameObject.AddComponent<GrannyPowers>();
        powers.Init(this, director);
    }

    internal void DisablePowers()
    {
        if (powers == null) return;
        powers.ClearAll();
        Destroy(powers);
        powers = null;
        foreach (var bomb in bombs) bomb.SetExtras(false, false, false);
    }

    internal void PlayFrozen() => dizzySound.Play();
    internal void PlayConfused() => confusedSound.Play();

    // return the id winner, 0 if game not over yet
    public int WhoWon()
    {
        return winner;
    }
    
}