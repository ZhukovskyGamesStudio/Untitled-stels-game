using System;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What a pane of glass mirrors of its room (pure, unit tested; the shader has the same walk line for line —
    /// Art/Shaders/Glass.hlsl): the room's picture was taken from its middle, and laid on the walls' box everything that
    /// stands before a wall — a bed, a curtain — came out at the wrong place and size. The picture's eye also knows how far
    /// it saw each way; the mirrored ray is walked until it goes behind what the eye saw, and the picture is read there.
    /// </summary>
    public static class GlassMarch
    {
        /// <summary>Steps along the ray, halvings of the step that met something.</summary>
        public const int Steps = 24, Halvings = 6;
        /// <summary>A ray this far behind what the eye saw, metres (and by the share of the distance), passed behind it and did not meet it.</summary>
        public const float Thick = 0.12f, ThickShare = 0.03f;

        /// <summary>How far along a ray a step stands: closer together near the glass.</summary>
        public static float Along(int step, float length)
        {
            float u = step / (float)Steps;
            return length * u * (0.3f + 0.7f * u);
        }

        /// <summary>
        /// Where the ray from <paramref name="from"/> along <paramref name="way"/> (unit) meets the room, from the eye (not a
        /// unit vector). <paramref name="depth"/>: how far the eye saw a way. <paramref name="hidden"/>: it ended behind something, out
        /// of the eye's sight — what is there is not in the picture.
        /// </summary>
        public static Vector3 Meet(Func<Vector3, float> depth, Vector3 eye, Vector3 from, Vector3 way, float length, out bool hidden)
        {
            float Behind(float t)
            {
                var v = from + way * t - eye;
                float s = v.magnitude;
                return s - depth(v / Mathf.Max(s, 1e-4f));
            }
            float free = 0f;
            hidden = Behind(0f) > 0f; // (the pane itself out of the eye's sight, in its reveal or behind a cabinet: nothing is met until the ray comes out)
            for (int i = 1; i <= Steps; i++)
            {
                float t = Along(i, length);
                if (Behind(t) <= 0f)
                {
                    free = t;
                    hidden = false;
                    continue;
                }
                if (hidden) continue;
                float a = free, b = t;
                for (int k = 0; k < Halvings; k++)
                {
                    float m = (a + b) * 0.5f;
                    if (Behind(m) > 0f) b = m; else a = m;
                }
                var at = from + way * b - eye;
                if (Behind(b) < Thick + ThickShare * at.magnitude) return at;
                hidden = true;
            }
            return from + way * length - eye;
        }

        /// <summary>
        /// How much of a stretch <paramref name="width"/> wide round a place <paramref name="d"/> off a lamp face's middle lies
        /// on the face, <paramref name="half"/> to each side of it: what a pixel of the pane holds of the lamp, along one axis.
        /// </summary>
        public static float Cover(float d, float half, float width)
        {
            width = Mathf.Max(width, 1e-3f);
            return Mathf.Clamp01((Mathf.Min(d + width * 0.5f, half) - Mathf.Max(d - width * 0.5f, -half)) / width);
        }

        /// <summary>
        /// How bright a lamp's face is itself (a white wall in the unit light shows 1): a flat face that lights a surface
        /// straight below, <paramref name="light"/> a metre off, evenly from all of its sides' 2 × 2 half lengths.
        /// </summary>
        public static float Radiance(float light, float halfX, float halfZ) => light * Mathf.PI / Mathf.Max(4f * halfX * halfZ, 1e-3f);

        /// <summary>How far a ray goes inside a box until it leaves it (from outside it: to where it would).</summary>
        public static float Exit(Vector3 from, Vector3 way, Vector3 min, Vector3 max)
        {
            float t = float.MaxValue;
            for (int k = 0; k < 3; k++)
                if (Mathf.Abs(way[k]) > 1e-5f) t = Mathf.Min(t, ((way[k] > 0f ? max[k] : min[k]) - from[k]) / way[k]);
            return Mathf.Max(t, 0f);
        }
    }
}
