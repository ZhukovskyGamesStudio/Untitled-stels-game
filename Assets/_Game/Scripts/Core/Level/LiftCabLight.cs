using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The light a lift's cab gives itself (pure, unit tested; picture only): a small steel box under one lamp, outside
    /// every room of the house, so no room's solve reaches it — and metal shows only what it mirrors. The box's six faces
    /// are cut into patches, the lamp's light goes round them (<see cref="Bounces"/> rounds), and each face keeps its mean.
    /// </summary>
    public static class LiftCabLight
    {
        /// <summary>Patches along a face's side; rounds of bounced light.</summary>
        const int Side = 4, Bounces = 12;
        /// <summary>What brushed steel and the dark rubber floor turn back of the light on them.</summary>
        public const float Steel = 0.4f, Rubber = 0.1f;

        /// <summary>The lamp in the cab: its place from the box's middle, how far it is drawn, its cone's full angles (degrees); it shines down.</summary>
        public struct Lamp
        {
            public Vector3 At;
            public float Range, Outer, Inner;
        }

        /// <summary>How much of what falls on the face that looks this way (<see cref="Way"/>) it turns back.</summary>
        public static float Albedo(int way) => way == 2 ? Rubber : Steel;

        /// <summary>The six ways a face looks, as the rooms' light has them: +x, −x, +y (the floor), −y (the ceiling), +z, −z.</summary>
        public static Vector3 Way(int way)
        {
            var n = Vector3.zero;
            n[way >> 1] = (way & 1) == 0 ? 1f : -1f;
            return n;
        }

        /// <summary>
        /// The light on each face (by <see cref="Way"/>) besides what the renderer draws of a lamp of brightness 1: what the
        /// other faces send it, and what the lamp's range takes of its straight light (drawn to 2.5 m so that it does not
        /// reach the landing, it leaves the cab's own floor all but dark). And how bright each face looks, all light on it counted.
        /// </summary>
        public static (float[] light, float[] seen) Solve(Vector3 half, Lamp lamp)
        {
            const int perFace = Side * Side, count = 6 * perFace;
            var at = new Vector3[count];
            var area = new float[count];
            var straight = new float[count];
            var missing = new float[count];
            for (int way = 0; way < 6; way++)
            {
                int axis = way >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3;
                var n = Way(way);
                for (int k = 0; k < perFace; k++)
                {
                    int i = way * perFace + k;
                    var p = -Vector3.Scale(n, half);
                    p[u] = ((k % Side + 0.5f) / Side * 2f - 1f) * half[u];
                    p[v] = ((k / Side + 0.5f) / Side * 2f - 1f) * half[v];
                    at[i] = p;
                    area[i] = 4f * half[u] * half[v] / perFace;
                    var to = lamp.At - p;
                    float d2 = Mathf.Max(to.sqrMagnitude, 0.01f), d = Mathf.Sqrt(d2);
                    float cone = Mathf.InverseLerp(Mathf.Cos(lamp.Outer * 0.5f * Mathf.Deg2Rad), Mathf.Cos(lamp.Inner * 0.5f * Mathf.Deg2Rad), to.y / d);
                    straight[i] = Mathf.Max(0f, Vector3.Dot(n, to) / d) * cone * cone / d2;
                    // (URP's window to the range)
                    float window = lamp.Range > 0f ? Mathf.Clamp01(1f - d2 * d2 / (lamp.Range * lamp.Range * lamp.Range * lamp.Range)) : 0f;
                    missing[i] = straight[i] * (1f - window * window);
                }
            }
            // (what a patch sees of each other one; the box is closed: together, everything)
            var sees = new float[count, count];
            for (int i = 0; i < count; i++)
            {
                float sum = 0f;
                var n = Way(i / perFace);
                for (int j = 0; j < count; j++)
                {
                    if (i / perFace == j / perFace) continue;
                    var to = at[j] - at[i];
                    float d2 = to.sqrMagnitude;
                    float cos = Vector3.Dot(n, to) * -Vector3.Dot(Way(j / perFace), to) / d2;
                    sum += sees[i, j] = Mathf.Max(0f, cos) * area[j] / (Mathf.PI * d2 + area[j]);
                }
                for (int j = 0; j < count; j++) sees[i, j] /= sum;
            }
            var bounced = new float[count];
            for (int round = 0; round < Bounces; round++)
            {
                var next = new float[count];
                for (int i = 0; i < count; i++)
                    for (int j = 0; j < count; j++)
                        next[i] += sees[i, j] * Albedo(j / perFace) * (straight[j] + bounced[j]);
                bounced = next;
            }
            float[] light = new float[6], seen = new float[6];
            for (int i = 0; i < count; i++)
            {
                light[i / perFace] += (bounced[i] + missing[i]) / perFace;
                seen[i / perFace] += Albedo(i / perFace) * (bounced[i] + straight[i]) / perFace;
            }
            return (light, seen);
        }
    }
}
