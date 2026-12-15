// Stand-in for UnityEngine.WebGLInput: its module ships with Unity's WebGL build support and not in the
// NuGet package. Declares only what the game uses, and only for WebGL, as in Unity. Never part of the game build.
#if UNITY_WEBGL
namespace UnityEngine
{
    public static class WebGLInput
    {
        public static bool captureAllKeyboardInput { get; set; }
    }
}
#endif
