using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// What a style's light and colour were before they were reworked — only the numbers that changed: the player can
    /// switch back to see the difference (Settings → Look; <see cref="Stealth.Level.VisualStyles.OldLook"/>).
    /// </summary>
    [System.Serializable]
    public class StyleOldLook
    {
        [Tooltip("The style has such a look (off: old and new are the same)")] public bool Has;
        public StyleTonemap Tonemap = StyleTonemap.Neutral;
        public float Exposure, Contrast, Saturation, RoomFill, LampPool;
        public Color Ambient = Color.black;
    }
}
