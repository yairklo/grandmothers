// Stand-in for UnityEngine.UI, which ships as a Unity package (com.unity.ugui) and not on NuGet.
// Declares only what the game uses; extend it when a script needs more. Never part of the game build.
namespace UnityEngine.UI
{
    public class Image : MonoBehaviour
    {
        public Color color { get; set; }
        public Sprite sprite { get; set; }
    }
}
