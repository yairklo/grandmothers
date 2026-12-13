using System.Collections.Generic;
using GrannyChaos.InputCore;
using UnityEngine;

namespace GrannyChaos
{
    /// <summary>
    /// On-screen controls for two players sharing one phone in landscape: Player 1 (purple granny) uses the left half,
    /// Player 2 (yellow granny) the right half. Each half has a pixel-art D-pad and a throw button; a swipe that starts
    /// anywhere else on a half also hops in the swipe's direction. Fully multitouch, so both players can press at once.
    ///
    /// The buttons are VIRTUAL KEYS: a finger on the "up" button of the left half holds W, exactly as if W were held on
    /// the keyboard (right half: the arrow keys, throw = G / L). Every frame, before any game script runs, the held keys
    /// are handed to <see cref="GameKeys"/>, which the game's normal keyboard code reads (KeyboardGrannyInput,
    /// GameController). So touch and keyboard share one code path, with identical GetKeyDown/GetKey timing: a press is
    /// one key-down however long it is held, and a swipe is one quick key tap.
    ///
    /// Shown only on touch devices (mobile browsers, or as soon as any touch is seen) and only while a match is being
    /// played. A tap anywhere on the title screen holds Space (any key starts a match); on the win screen it holds
    /// Space after a short pause, so frantic button presses don't skip it (Space returns to the title).
    /// </summary>
    [DefaultExecutionOrder(-1000)] // virtual keys must be updated before Grandmother/GameController read them
    public class TouchControls : MonoBehaviour
    {
        /// <summary>True while the on-screen buttons are being drawn (other HUD moves out of their way).</summary>
        public static bool Visible { get; private set; }

        private enum Btn { Up, Down, Left, Right, Fire }

        private const int PadArt = 20, FireArt = 24;      // button sizes in art pixels
        private const float IdleAlpha = 0.5f, PressedAlpha = 0.85f;
        private const float WinScreenTapDelay = 1.2f;    // seconds before a tap can leave the win screen

        private static readonly Color PurpleTeam = new Color32(177, 169, 219, 255);
        private static readonly Color YellowTeam = new Color32(255, 235, 18, 255);

        private Texture2D padUp, padDown, padLeft, padRight, fireP1, fireP2;
        private bool touchSeen;
        private float gameOverSince = -1f;

        private readonly TouchKeyMapper mapper = new TouchKeyMapper();
        private readonly List<TouchSample> samples = new List<TouchSample>();
        private static readonly int[][] PlayerKeys = { Keys.ForPlayer(1), Keys.ForPlayer(2) }; // up, down, left, right, fire
        private bool playing, spaceAllowed;

        private void Awake()
        {
            Input.multiTouchEnabled = true;
            padUp = MakePad(0);
            padRight = MakePad(1);
            padDown = MakePad(2);
            padLeft = MakePad(3);
            fireP1 = MakeFire(PurpleTeam);
            fireP2 = MakeFire(YellowTeam);
        }

        private void OnDisable()
        {
            Visible = false;
        }

        // ------------------------------------------------------------------------------------------------
        // Input
        // ------------------------------------------------------------------------------------------------

        private void Update()
        {
            if (Input.touchCount > 0) touchSeen = true;
            GameController gc = GameController.Instance;
            bool ready = gc != null && gc.IsReady;
            playing = ready && gc.IsGameRunning && !gc.IsGameOver;
            Visible = (Application.isMobilePlatform || touchSeen) && playing;

            if (ready && gc.IsGameOver) { if (gameOverSince < 0f) gameOverSince = Time.unscaledTime; }
            else gameOverSince = -1f;
            // Title screen: a tap is "any key". Win screen: a tap is Space, once the win has been on screen a moment.
            spaceAllowed = ready && (!gc.IsGameRunning || (gc.IsGameOver && Time.unscaledTime - gameOverSince > WinScreenTapDelay));

            samples.Clear();
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                bool released = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                samples.Add(new TouchSample(t.fingerId, t.position.x, Screen.height - t.position.y, released)); // IMGUI y
            }
            // Always called (also with no touches) so held virtual keys are released and key-downs last one frame.
            mapper.Frame(samples, HitKey, SwipeToKey, Screen.height * 0.07f, GameKeys.Virtual);
            InputLog.FrameDone();
        }

        // Key under a screen point: the player's button while playing, Space on the title/win screen, else none.
        private int HitKey(float x, float y)
        {
            if (playing)
            {
                int player;
                Btn btn;
                return HitButton(new Vector2(x, y), out player, out btn) ? PlayerKeys[player][(int)btn] : -1;
            }
            return spaceAllowed ? Keys.Space : -1;
        }

        // A swipe on a player's half taps that player's direction key once.
        private int SwipeToKey(float sx, float sy, float dx, float dy)
        {
            if (!playing) return -1;
            int player = sx < Screen.width * 0.5f ? 0 : 1;
            Btn dir = Mathf.Abs(dx) > Mathf.Abs(dy) ? (dx > 0f ? Btn.Right : Btn.Left) : (dy > 0f ? Btn.Down : Btn.Up);
            return PlayerKeys[player][(int)dir];
        }

        // ------------------------------------------------------------------------------------------------
        // Layout (screen pixels, IMGUI coordinates). Player 0 = left half, player 1 = mirrored on the right half.
        // ------------------------------------------------------------------------------------------------

        private static int ArtScale()
        {
            // a D-pad button is ~16% of the screen height (about 1 cm on a phone), at a whole-number pixel scale
            return Mathf.Max(2, Mathf.RoundToInt(Screen.height * 0.16f / PadArt));
        }

        private static Rect ButtonRect(int player, Btn btn)
        {
            int u = ArtScale();
            float s = PadArt * u;
            float m = Screen.height * 0.05f;
            float cx = m + 1.5f * s, cy = Screen.height - m - 1.5f * s; // D-pad centre
            float x, y, size = s;
            switch (btn)
            {
                case Btn.Up: x = cx; y = cy - 1.05f * s; break;
                case Btn.Down: x = cx; y = cy + 1.05f * s; break;
                case Btn.Left: x = cx - 1.05f * s; y = cy; break;
                case Btn.Right: x = cx + 1.05f * s; y = cy; break;
                default: size = FireArt * u; x = cx + 2.9f * s; y = cy + 0.3f * s; break;
            }
            if (player == 1)
            {
                x = Screen.width - x;
                // mirror left/right so each D-pad still points the right way
                if (btn == Btn.Left) x = Screen.width - (cx + 1.05f * s);
                else if (btn == Btn.Right) x = Screen.width - (cx - 1.05f * s);
            }
            return new Rect(Mathf.Round(x - size * 0.5f), Mathf.Round(y - size * 0.5f), size, size);
        }

        private static bool HitButton(Vector2 p, out int player, out Btn btn)
        {
            float best = float.MaxValue;
            player = 0;
            btn = Btn.Up;
            bool hit = false;
            for (int pl = 0; pl < 2; pl++)
            {
                for (int b = 0; b < 5; b++)
                {
                    Rect r = ButtonRect(pl, (Btn)b);
                    float grow = r.width * 0.12f; // a little forgiveness around each button
                    Rect hitR = new Rect(r.x - grow, r.y - grow, r.width + grow * 2f, r.height + grow * 2f);
                    if (!hitR.Contains(p)) continue;
                    float dist = (r.center - p).sqrMagnitude;
                    if (dist < best)
                    {
                        best = dist;
                        player = pl;
                        btn = (Btn)b;
                        hit = true;
                    }
                }
            }
            return hit;
        }

        // ------------------------------------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------------------------------------

        private void OnGUI()
        {
            InputLog.DrawOverlay(); // only when the input log is enabled (editor, dev builds, ?inputlog)
            if (!Visible || Event.current.type != EventType.Repaint) return;
            int u = ArtScale();
            Color old = GUI.color;
            for (int pl = 0; pl < 2; pl++)
            {
                for (int b = 0; b < 5; b++)
                {
                    Btn btn = (Btn)b;
                    Rect r = ButtonRect(pl, btn);
                    bool pressed = GameKeys.GetKey((KeyCode)PlayerKeys[pl][b]); // held by a finger or the keyboard
                    if (pressed) r.y += u; // sinks one art pixel
                    GUI.color = new Color(1f, 1f, 1f, pressed ? PressedAlpha : IdleAlpha);
                    GUI.DrawTexture(r, TextureFor(pl, btn));
                }
            }
            GUI.color = old;
        }

        private Texture2D TextureFor(int player, Btn b)
        {
            switch (b)
            {
                case Btn.Up: return padUp;
                case Btn.Down: return padDown;
                case Btn.Left: return padLeft;
                case Btn.Right: return padRight;
                default: return player == 0 ? fireP1 : fireP2;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Pixel-art button textures (same look as the HUD panels: thick black outline, light fill, Point filter)
        // ------------------------------------------------------------------------------------------------

        private static readonly string[] ArrowUp =
        {
            "...##...",
            "..####..",
            ".######.",
            "########",
            "..####..",
            "..####..",
            "..####.."
        };

        private static readonly string[] Purse =
        {
            "..####..",
            ".#....#.",
            ".#....#.",
            "########",
            "###..###",
            "########",
            "########",
            ".######."
        };

        private static Texture2D NewTex(int n)
        {
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        // Rounded square key. rotation: 0 up, 1 right, 2 down, 3 left (quarter turns of the arrow, clockwise).
        private static Texture2D MakePad(int rotation)
        {
            int n = PadArt;
            Color32[] px = new Color32[n * n];
            Color32 clear = new Color32(0, 0, 0, 0), black = new Color32(0, 0, 0, 255);
            Color32 fill = new Color32(236, 236, 236, 255), shade = new Color32(176, 176, 186, 255), hi = new Color32(255, 255, 255, 255);
            for (int yTop = 0; yTop < n; yTop++)
            {
                for (int x = 0; x < n; x++)
                {
                    bool corner = (x < 2 || x >= n - 2) && (yTop < 2 || yTop >= n - 2) && !((x == 1 || x == n - 2) && (yTop == 1 || yTop == n - 2));
                    Color32 c;
                    if (corner) c = clear;
                    else if (x < 2 || x >= n - 2 || yTop < 2 || yTop >= n - 2) c = black;
                    else if (yTop >= n - 4) c = shade;           // bottom bevel
                    else if (yTop == 2 || x == 2) c = hi;        // top/left highlight
                    else c = fill;
                    px[(n - 1 - yTop) * n + x] = c;
                }
            }
            // arrow glyph in an 8x8 box (rotated in quarter turns), centred on the face above the bevel
            for (int gy = 0; gy < 7; gy++)
            {
                for (int gx = 0; gx < 8; gx++)
                {
                    if (ArrowUp[gy][gx] != '#') continue;
                    int bx = gx, by = gy;
                    for (int r = 0; r < rotation; r++) { int tmp = bx; bx = 7 - by; by = tmp; } // clockwise
                    int x = 6 + bx, yTop = 5 + by;
                    px[(n - 1 - yTop) * n + x] = black;
                }
            }
            Texture2D t = NewTex(n);
            t.SetPixels32(px);
            t.Apply(false, false);
            return t;
        }

        // Round throw button in the team colour with a purse glyph.
        private static Texture2D MakeFire(Color team)
        {
            int n = FireArt;
            Color32[] px = new Color32[n * n];
            Color32 clear = new Color32(0, 0, 0, 0), black = new Color32(0, 0, 0, 255);
            Color32 fill = team, shade = Color.Lerp(team, Color.black, 0.3f), hi = Color.Lerp(team, Color.white, 0.6f);
            float c = (n - 1) * 0.5f;
            for (int yTop = 0; yTop < n; yTop++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (yTop - c) * (yTop - c));
                    Color32 col;
                    if (d > n * 0.5f) col = clear;
                    else if (d > n * 0.5f - 2f) col = black;
                    else if (yTop > c + 6f) col = shade;
                    else if (d > n * 0.5f - 3.2f && yTop < c && x < c) col = hi;
                    else col = fill;
                    px[(n - 1 - yTop) * n + x] = col;
                }
            }
            for (int gy = 0; gy < 8; gy++)
                for (int gx = 0; gx < 8; gx++)
                    if (Purse[gy][gx] == '#') px[(n - 1 - (gy + 7)) * n + gx + 8] = black;
            Texture2D t = NewTex(n);
            t.SetPixels32(px);
            t.Apply(false, false);
            return t;
        }
    }
}
