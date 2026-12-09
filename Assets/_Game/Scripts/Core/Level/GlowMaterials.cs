using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A glow shown by sharing materials instead of tinting by property block (2026-12-02): a renderer with a block is
    /// drawn outside the SRP Batcher, set up on its own — the ceiling lamps' panels, cores and halos were most of the
    /// frame's ~155 such draws. Each glow is rounded to a step (<see cref="Key"/>: 64 steps per unit of the square root,
    /// finer than the eye tells apart even in a fade) and every renderer showing the same step of the same base
    /// material shares one copy of it; a flickering lamp moves between copies. Rendering only.
    /// </summary>
    public static class GlowMaterials
    {
        /// <summary>Steps per unit of the square root of a channel.</summary>
        public const int Steps = 64;

        /// <summary>A channel's step (pure): the square root keeps the steps fine where a glow is faint.</summary>
        public static int Key(float v) => Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0f, v)) * Steps), 0, 0xFFFF);

        /// <summary>The value a step stands for (pure).</summary>
        public static float Value(int key)
        {
            float s = key / (float)Steps;
            return s * s;
        }

        static readonly Dictionary<(Material, int, bool, int, int, int, int), Material> s_Made = new();
        static readonly Dictionary<Material, Material> s_BaseOf = new();

        /// <summary>
        /// Shows <paramref name="value"/> in <paramref name="property"/> of the renderer's material: as a colour
        /// (<see cref="Material.SetColor(int, Color)"/>, gamma — as a block's colour was) or, <paramref name="vector"/>, as
        /// raw numbers (linear). The renderer keeps its own material's base: a material the style puts on it later is the new base.
        /// </summary>
        public static void Show(Renderer r, int property, Vector4 value, bool vector)
        {
            if (r == null) return;
            var now = r.sharedMaterial;
            if (now == null) return;
            var source = s_BaseOf.TryGetValue(now, out var b) && b != null ? b : now;
            var key = (source, property, vector, Key(value.x), Key(value.y), Key(value.z), Key(value.w));
            if (!s_Made.TryGetValue(key, out var made) || made == null)
            {
                made = new Material(source) { name = $"{source.name} (glow {key.Item4},{key.Item5},{key.Item6})", hideFlags = HideFlags.DontSave };
                var v = new Vector4(Value(key.Item4), Value(key.Item5), Value(key.Item6), Value(key.Item7));
                if (vector) made.SetVector(property, v);
                else made.SetColor(property, new Color(v.x, v.y, v.z, v.w));
                s_Made[key] = made;
                s_BaseOf[made] = source;
            }
            if (now != made) r.sharedMaterial = made;
        }

        /// <summary>Whether the renderer shows one of these copies now (false: the style has put another material on it since).</summary>
        public static bool Shows(Renderer r) => r != null && r.sharedMaterial != null && s_BaseOf.ContainsKey(r.sharedMaterial);

        /// <summary>How many copies there are (dev tooling).</summary>
        public static int Count => s_Made.Count;
    }
}
