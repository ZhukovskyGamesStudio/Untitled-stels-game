using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>How the colours of the world change, by kind of material.</summary>
    [Serializable]
    public class StylePalette
    {
        public StyleTint Building = new();
        public StyleTint Furniture = new();
        public StyleTint Robots = new();
        public StyleTint Players = new();
        public StyleTint Loot = new();
    }

    [Serializable]
    public class StyleTint
    {
        public Color Tint = Color.white;
        [Range(0, 1), Tooltip("0 = own colour, 1 = the tint")] public float Amount;
        [Tooltip("Saturation multiplier")] public float Saturation = 1f;
        [Tooltip("Brightness multiplier")] public float Brightness = 1f;
        [Tooltip("Smoothness override (-1 = keep)")] public float Smoothness = -1f;

        public bool IsIdentity => Amount <= 0f && Mathf.Approximately(Saturation, 1f) && Mathf.Approximately(Brightness, 1f) && Smoothness < 0f;

        /// <summary>The colour of a material in this style (pure).</summary>
        public Color Apply(Color c)
        {
            var o = Color.Lerp(c, Tint, Amount);
            float grey = 0.2126f * o.r + 0.7152f * o.g + 0.0722f * o.b;
            o = Color.LerpUnclamped(new Color(grey, grey, grey, o.a), o, Saturation) * Brightness;
            o.a = c.a;
            return o;
        }
    }
}
