using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How far apart two finishes of one room read (CIELAB): a room whose walls and floor are two tints of one hue at
    /// nearly one brightness is one colour from floor to ceiling under any lamp, and its furniture has nothing to stand
    /// against (the hospital's mint panels over its mint floor: the lighting design test of 2026-12-22).
    /// The house looks are held to <see cref="Apart"/> by FinishContrastTests.
    /// </summary>
    public static class FinishContrast
    {
        /// <summary>The least distance between a room's walls and its floor (CIE76 ΔE: about 2 is just seen, 18 is two colours at a glance).</summary>
        public const float Apart = 18f;

        /// <summary>CIELAB (D65) of a linear sRGB colour as seen (a finish's tint times its map's average).</summary>
        public static Vector3 Lab(Color linear)
        {
            float x = (0.4124f * linear.r + 0.3576f * linear.g + 0.1805f * linear.b) / 0.9505f;
            float y = 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
            float z = (0.0193f * linear.r + 0.1192f * linear.g + 0.9505f * linear.b) / 1.089f;
            static float F(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3f) : 7.787f * t + 16f / 116f;
            float fx = F(x), fy = F(y), fz = F(z);
            return new Vector3(116f * fy - 16f, 500f * (fx - fy), 200f * (fy - fz));
        }

        /// <summary>The distance between two colours as seen (linear sRGB), CIE76 ΔE.</summary>
        public static float Distance(Color a, Color b) => Vector3.Distance(Lab(a), Lab(b));
    }
}
