// Minimal stand-in for UnityEngine.UI (package com.unity.ugui) so the game scripts can be compile-checked
// without a Unity install. Only the members the game actually uses are declared. NOT part of the game build.
namespace UnityEngine.UI
{
    public class Image : MonoBehaviour
    {
        public Color color { get; set; }
        public Sprite sprite { get; set; }
    }
}
