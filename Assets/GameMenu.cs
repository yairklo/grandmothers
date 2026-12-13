using UnityEngine;

// IMGUI keeps the menu usable in SampleScene without a Canvas or prefab edits.
internal sealed class GameMenu
{
    public enum Action { None, Local, Create, Join, Leave }

    private static readonly Color Ink = new Color32(20, 34, 50, 255);
    private static readonly Color Slate = new Color32(47, 67, 84, 255);
    private static readonly Color Paper = new Color32(254, 250, 235, 255);
    private static readonly Color Gold = new Color32(255, 201, 78, 255);
    private static readonly Color Mint = new Color32(122, 230, 202, 255);

    public string Code { get; private set; } = "";
    private string message = "";
    private readonly GUIStyle text = new GUIStyle { alignment = TextAnchor.MiddleCenter, wordWrap = true };
    private readonly GUIStyle field = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontSize = 23 };

    public void Reset(string notice)
    {
        Code = "";
        message = notice;
    }

    public Action Draw(PeerRoom room, bool local, Camera camera, Grandmother first, Grandmother second)
    {
        var oldMatrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 520f, Screen.height / 600f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Action action;
        if (local || (room != null && room.Ready))
        {
            string controls = local ? "P1   WASD      /      P2   Arrows" :
                room.IsHost ? "Host   /   WASD" : "Guest   /   Arrow keys";
            Fill(new Rect(14, 14, 246, 34), Ink);
            Label(new Rect(14, 14, 246, 34), controls, 16, Paper);
            Marker(first, local || room.IsHost, local ? "P1" : "YOU", camera, width, height, Gold);
            Marker(second, local || !room.IsHost, local ? "P2" : "YOU", camera, width, height, Mint);
            action = Button(new Rect(width - 104, 14, 90, 34), "Leave", Paper) ? Action.Leave : Action.None;
        }
        else
        {
            Fill(new Rect(0, 0, width, height), new Color(0.04f, 0.09f, 0.15f, 0.68f));
            GUI.BeginGroup(new Rect((width - 450) / 2, (height - 392) / 2, 450, 392));
            Fill(new Rect(0, 0, 450, 392), Ink);
            for (int i = 0; i < 10; i++) Fill(new Rect(30 + 40 * i, 25, 30, 4), Gold);
            Label(new Rect(0, 40, 450, 56), "Granny Crossing", 36, Paper);
            action = room == null ? MainMenu() : Lobby(room);
            GUI.EndGroup();
        }
        GUI.matrix = oldMatrix;
        return action;
    }

    private Action MainMenu()
    {
        if (Button(new Rect(30, 112, 390, 50), "Local two-player", Paper)) return Action.Local;
        Label(new Rect(0, 166, 450, 30), "One keyboard   /   WASD and arrow keys", 15, Paper);

        if (PeerRoom.Supported)
        {
            if (Button(new Rect(30, 215, 390, 50), "Create online room", Gold)) return Action.Create;
            bool enter = Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) &&
                GUI.GetNameOfFocusedControl() == "RoomCode";
            if (enter) Event.current.Use();

            var input = new Rect(30, 279, 208, 50);
            Fill(input, Slate);
            field.normal.textColor = field.focused.textColor = Paper;
            GUI.SetNextControlName("RoomCode");
            Code = GUI.TextField(input, Code, 6, field).ToUpperInvariant();
            if (Code.Length == 0 && GUI.GetNameOfFocusedControl() != "RoomCode")
                Label(input, "Room code", 17, Paper);

            if (Button(new Rect(250, 279, 170, 50), "Join room", Mint) || enter)
            {
                if (ValidCode(Code)) return Action.Join;
                message = "Enter the six-character room code.";
            }
        }
        else
        {
            Label(new Rect(0, 225, 450, 45), "Online rooms are available in WebGL.", 17, Mint);
        }
        Label(new Rect(10, 338, 430, 44), message, 15, Gold);
        return Action.None;
    }

    private static bool ValidCode(string code)
    {
        if (code.Length != 6) return false;
        foreach (char c in code)
            if (!(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9')) return false;
        return true;
    }

    private Action Lobby(PeerRoom room)
    {
        if (room.Code != null)
        {
            Label(new Rect(0, 118, 450, 30), "Share this room code", 19, Paper);
            Label(new Rect(0, 148, 450, 80), room.Code, 52, Gold);
            Label(new Rect(0, 232, 450, 36), "Waiting for player two...", 17, Mint);
        }
        else
        {
            Label(new Rect(0, 152, 450, 48), "Connecting...", 24, Gold);
        }
        return Button(new Rect(30, 305, 390, 50), "Cancel", Paper) ? Action.Leave : Action.None;
    }

    private void Marker(Grandmother player, bool visible, string caption, Camera camera,
        float width, float height, Color color)
    {
        if (!visible) return;
        var point = camera.WorldToViewportPoint(player.transform.position);
        var rect = new Rect(point.x * width - 23, (1 - point.y) * height - 53, 46, 21);
        Fill(rect, Ink);
        Label(rect, caption, 13, color);
    }

    private static void Fill(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private void Label(Rect rect, string caption, int size, Color color)
    {
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.normal.textColor = color;
        GUI.Label(rect, caption, text);
    }

    private bool Button(Rect rect, string caption, Color color)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        Fill(rect, hover ? Color.Lerp(color, Color.white, 0.35f) : color);
        Label(rect, caption, 18, Ink);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }
}
