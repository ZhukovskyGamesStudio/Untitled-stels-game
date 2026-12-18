using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Each piece of furniture's own shade (pure, picture only): no two cabinets, beds or chairs of a house were bought,
    /// painted or bleached by the sun alike — a value −1…1 from a hash of where the piece stands (not the level's random
    /// streams: nothing else moves with it), which Stealth/Surface turns into a little lighter or darker and, darker,
    /// a little warmer (<c>_PieceVary</c>, StyleWorld.PieceVary). Carried in a merged mesh's vertices, in the fraction of
    /// the shape channel's y (<see cref="Encode"/>): its integer part keeps naming the model's maps and their sign.
    /// </summary>
    public static class PieceHue
    {
        /// <summary>The shade of the piece standing at <paramref name="at"/>, −1…1.</summary>
        public static float Of(Vector3 at)
        {
            unchecked
            {
                int h = Mathf.RoundToInt(at.x * 20f) * 73856093 ^ Mathf.RoundToInt(at.y * 20f) * 19349663 ^ Mathf.RoundToInt(at.z * 20f) * 83492791;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return ((h & 0xFFFF) / 65535f) * 2f - 1f;
            }
        }

        /// <summary>
        /// The shape channel's y with the shade in its fraction (pure): |y| = 0 or 2 (the maps' sign) + 0.2 × (0.1 + 0.8 × shade
        /// as 0…1), the sign kept; shade 0 changes nothing (a part that is not varied reads as none).
        /// </summary>
        public static float Encode(float y, float hue)
        {
            if (hue == 0f) return y;
            float f = 0.1f + 0.8f * (Mathf.Clamp(hue, -1f, 1f) * 0.5f + 0.5f);
            return y < 0f ? y - 0.2f * f : y + 0.2f * f;
        }

        /// <summary>The shade back from a shape channel's y (pure; as SurfaceForward.hlsl reads it): 0 where none was put.</summary>
        public static float Decode(float y)
        {
            float a = Mathf.Abs(y), f = (a - Mathf.Floor(a)) * 5f;
            return f > 0.05f && f < 0.95f ? (f - 0.1f) / 0.8f * 2f - 1f : 0f;
        }
    }
}
