using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The rules of the small shadow maps of what moves under the ceiling fixtures (<see cref="MoverShadows"/>; pure):
    /// which fixtures get a map, where a place falls in a fixture's map, and how wide the fixture's size smears a
    /// shadow's edge. A map is one view from the fixture's light straight down, <see cref="HalfView"/> to each side:
    /// its column grows with the world's x, its row with the world's z, and a texel keeps how far under the light the
    /// nearest of what moves is, over <see cref="Far"/>, and whether anything is there at all; its coarser copies
    /// (each texel the mean of four) then hold, for a square of the map, the share covered and the mean drop of what
    /// covers it — a wide soft edge is one look at a coarse copy. Art/Shaders/MoverDepth.shader draws it and
    /// StealthMoverShade (SurfaceLighting.hlsl) reads it by these same lines.
    /// </summary>
    public static class MoverShadowRules
    {
        /// <summary>Maps a frame at most, and a map's side in texels (they lie in one row of a texture).</summary>
        public const int Max = 8, Side = 256;
        /// <summary>Half the view, degrees: at the floor 2.5 m under a light the map is 8.6 m across, 3.4 cm a texel.</summary>
        public const float HalfView = 60f;
        /// <summary>Nothing nearer the light than this or further under it is drawn, metres.</summary>
        public const float Near = 0.1f, Far = 4.5f;
        /// <summary>A fixture gets a map while someone stands within this of it on the plan, metres, and it is no further than this from the eye.</summary>
        public const float Reach = 4.5f, EyeReach = 24f;
        /// <summary>A place is shaded by what is this much nearer the light than itself, metres — wholly by what is twice that.</summary>
        public const float Bias = 0.05f;
        /// <summary>The coarsest copy of the map an edge is read from: a square 32 texels across.</summary>
        public const int Levels = 5;

        /// <summary>A map's texels a metre across, at one metre under the light, over the map's side (the shader's scale).</summary>
        public static float Scale => 0.5f / Mathf.Tan(HalfView * Mathf.Deg2Rad);

        /// <summary>Someone standing at <paramref name="feet"/> is under the light: near it on the plan, and on its storey.</summary>
        public static bool Under(Vector3 light, Vector3 feet)
        {
            float drop = light.y - feet.y, dx = feet.x - light.x, dz = feet.z - light.z;
            return drop > 0.3f && drop < Far && dx * dx + dz * dz <= Reach * Reach;
        }

        /// <summary>
        /// Someone standing at <paramref name="feet"/> may fall in the light's map, on its storey: whoever does is drawn
        /// in it, further out than <see cref="Under"/> reaches too — where the map covers, it alone shades.
        /// </summary>
        public static bool InView(Vector3 light, Vector3 feet)
        {
            float drop = light.y - feet.y, dx = feet.x - light.x, dz = feet.z - light.z;
            float edge = Far * Mathf.Tan(HalfView * Mathf.Deg2Rad) + 0.6f;
            return drop > 0.3f && drop < Far && dx * dx + dz * dz <= edge * edge;
        }

        /// <summary>
        /// The fixtures that get a map: those with someone under them, the nearest to the eye first, <see cref="Max"/>
        /// at most (the rest keep the bodies' capsules). <paramref name="picked"/> gets their numbers in <paramref name="lights"/>.
        /// </summary>
        public static void Pick(IReadOnlyList<Vector3> lights, IReadOnlyList<Vector3> movers, Vector3 eye, List<int> picked)
        {
            picked.Clear();
            for (int i = 0; i < lights.Count; i++)
            {
                if ((lights[i] - eye).sqrMagnitude > EyeReach * EyeReach) continue;
                bool any = false;
                for (int m = 0; m < movers.Count && !any; m++) any = Under(lights[i], movers[m]);
                if (any) picked.Add(i);
            }
            // (a few at most, every frame: sorted in place, nothing allocated)
            for (int k = 1; k < picked.Count; k++)
            {
                int moved = picked[k];
                float near = (lights[moved] - eye).sqrMagnitude;
                int to = k;
                while (to > 0 && (lights[picked[to - 1]] - eye).sqrMagnitude > near) { picked[to] = picked[to - 1]; to--; }
                picked[to] = moved;
            }
            if (picked.Count > Max) picked.RemoveRange(Max, picked.Count - Max);
        }

        /// <summary>
        /// Where a place falls in a light's map, in texels (x the column, y the row), and how far under the light it is.
        /// False where the map does not cover it: over the light, past <see cref="Far"/>, or within a texel of the edge.
        /// </summary>
        public static bool Texel(Vector3 light, Vector3 place, out Vector2 texel, out float drop)
        {
            drop = light.y - place.y;
            texel = default;
            if (drop <= Near || drop >= Far) return false;
            texel = new Vector2(0.5f + (place.x - light.x) * Scale / drop, 0.5f + (place.z - light.z) * Scale / drop) * Side;
            return Mathf.Min(Mathf.Min(texel.x, texel.y), Side - Mathf.Max(texel.x, texel.y)) > 1f;
        }

        /// <summary>
        /// How wide a shadow's edge is at a place, in texels of the map: a square light of this half side, what casts
        /// <paramref name="blocker"/> metres under it, the place <paramref name="receiver"/> metres under it.
        /// </summary>
        public static float Penumbra(float half, float blocker, float receiver) =>
            blocker <= 0f || receiver <= blocker ? 0f : 2f * half * (receiver - blocker) / blocker * Side * Scale / receiver;

        /// <summary>The copy of the map an edge this many texels wide is read from (0: the map itself; between two, both).</summary>
        public static float Level(float width) => Mathf.Clamp(Mathf.Log(Mathf.Max(width * 0.75f, 1f), 2f), 0f, Levels);

        /// <summary>
        /// What of the light is left at a place <paramref name="drop"/> metres under it, where the square read is
        /// <paramref name="covered"/> (0 … 1) by things whose mean drop is <paramref name="over"/>.
        /// </summary>
        public static float Open(float covered, float over, float drop) => 1f - Mathf.Clamp01(covered) * Mathf.Clamp01((drop - Bias - over) / Bias);
    }
}
