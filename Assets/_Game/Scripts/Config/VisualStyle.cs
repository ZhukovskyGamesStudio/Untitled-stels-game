using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// One look of the game (Data/Styles/*.asset): colour grading, the whole-screen filter (pixels, outlines, cel bands,
    /// paint, hatching, 1-bit, camcorder, neon), the air (ambient, fog) and the palette of the world. Purely visual — robots
    /// see exactly the same in every style. Applied by <see cref="Level.VisualStyles"/>; the defaults are the current look.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Visual Style")]
    public class VisualStyle : ScriptableObject
    {
        [Tooltip("Name shown to the player and in the comparison")]
        [SerializeField] internal string Title = "Как сейчас"; // loc-ok: authoring default (the player sees style.<name>)
        [Tooltip("Games and works that inspired the style")]
        [SerializeField] internal string References = "";
        [TextArea(2, 5), Tooltip("The idea in two sentences")]
        [SerializeField] internal string Pitch = "";

        [Tooltip("The look the style had before its light was reworked (Settings → Look sets the two side by side).")]
        [SerializeField] internal StyleOldLook Old = new();
        [SerializeField] internal StyleGrade Grade = new();
        [SerializeField] internal StyleWorld World = new();
        [SerializeField] internal StylePalette Palette = new();
        [SerializeField] internal StyleGeometry Geometry = new();
    }
}
