using System.Runtime.InteropServices;
using UnityEngine;

// Background music on or off. In the WebGL page the music button and the M key
// (index.html, room.js) hold the choice, saved between visits; in the Editor and
// native players the M key toggles it. Only the scene's looping "Music" source
// is muted: sound effects keep playing. GameController adds this on every scene
// load, so the choice also holds after Leave reloads the scene.
public sealed class MusicSwitch : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int Granny_MusicOn();
    private const bool FromPage = true;
#else
    private static int Granny_MusicOn() => 1;
    private const bool FromPage = false;
#endif

    private static bool on = true; // static on purpose: survives the scene reload
    private AudioSource music;

    private void Start()
    {
        GameObject source = GameObject.Find("Music");
        music = source != null ? source.GetComponent<AudioSource>() : null;
    }

    private void Update()
    {
        if (FromPage) on = Granny_MusicOn() != 0;
        else if (Input.GetKeyDown(KeyCode.M)) on = !on;
        if (music != null && music.mute == on) music.mute = !on;
    }
}
