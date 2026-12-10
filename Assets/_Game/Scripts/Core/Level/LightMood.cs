using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The soft warm light of a house (Data/Config/Level → Building → Mood): its lamps' colours pulled to a warm tint and
    /// dimmed a little, the style's ambient (the picture's fill light) warmed and lifted so shadows are less harsh.
    /// </summary>
    [System.Serializable]
    public class LightMood
    {
        [Tooltip("The warm tint the lamps' colours are multiplied towards (an incandescent bulb).")]
        public Color Tint = new(1f, 0.82f, 0.62f);
        [Tooltip("How far the lamps go to the tint: 0 keeps their own colours, 1 multiplies by the tint in full.")]
        [Range(0f, 1f)] [SerializeField] internal float Warmth = 0.6f;
        [Tooltip("The lamps' brightness, share of their own: under 1 is softer. Robots see by it too.")]
        [Range(0.4f, 1.2f)] public float Brightness = 0.88f;
        [Tooltip("The tint of the ambient light (the picture only: robots do not see by it).")]
        [SerializeField] internal Color AmbientTint = new(1f, 0.86f, 0.7f);
        [Tooltip("How far the ambient goes to its tint.")]
        [Range(0f, 1f)] [SerializeField] internal float AmbientWarmth = 0.7f;
        [Tooltip("The ambient's strength, share of the style's own: over 1 fills the shadows (softer contrast).")]
        [Range(0.5f, 2f)] [SerializeField] internal float AmbientFill = 1.25f;

        /// <summary>A lamp's colour in this mood (pure): its own, multiplied towards the tint.</summary>
        public Color Lamp(Color own) => Mul(own, Color.Lerp(Color.white, Tint, Warmth));

        /// <summary>The ambient in this mood (pure): the style's own, warmed and lifted.</summary>
        public Color Ambient(Color own) => Mul(own, Color.Lerp(Color.white, AmbientTint, AmbientWarmth)) * AmbientFill;

        static Color Mul(Color a, Color b) => new(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
    }
}
