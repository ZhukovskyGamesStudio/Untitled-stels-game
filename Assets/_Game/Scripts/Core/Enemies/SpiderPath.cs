using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Where the spider's body goes in its room (pure): round it in the corner between the walls and the ceiling, slantwise,
    /// so that the legs of one side stand on the wall and the other side's on the ceiling; from wall to wall in an arc, not
    /// nose first into the corner; and over the ceiling to the opposite wall. Its feet find their own places (ProceduralLegs).
    /// </summary>
    public static class SpiderPath
    {
        /// <summary>The plane of its feet passes this far off the wall's face, metres (the ceiling is as far: <see cref="Slant"/> between them).</summary>
        public const float Off = 0.15f;
        /// <summary>How far its back is turned from the wall down away from the ceiling, degrees.</summary>
        public const float Slant = 45f;
        /// <summary>The arc it turns a corner of the room in, metres (less in a small room).</summary>
        public const float Turn = 0.75f;
        /// <summary>On the ceiling its feet's plane is this far under it; it comes flat to it this far out from the wall.</summary>
        public const float Under = 0.05f, Out = 0.75f;

        static float TurnIn(float w, float d) => Mathf.Min(Turn, 0.4f * Mathf.Min(w, d));

        /// <summary>
        /// Its place <paramref name="t"/> metres along the loop round these corners at this height, going the way of
        /// <paramref name="dir"/> (1 or −1): its up is out of the corner it crawls in.
        /// </summary>
        public static (Vector3 pos, Quaternion rot) Wall(Vector3 min, Vector3 max, float height, float t, float dir)
        {
            float w = max.x - min.x, d = max.z - min.z;
            t = Mathf.Repeat(t, 2f * (w + d));
            Vector3 corner, along;
            float side;
            if (t < w) (corner, along, side) = (new Vector3(min.x, 0f, min.z), Vector3.right, w);
            else if (t < w + d) (corner, along, side, t) = (new Vector3(max.x, 0f, min.z), Vector3.forward, d, t - w);
            else if (t < 2f * w + d) (corner, along, side, t) = (new Vector3(max.x, 0f, max.z), Vector3.left, w, t - w - d);
            else (corner, along, side, t) = (new Vector3(min.x, 0f, max.z), Vector3.back, d, t - 2f * w - d);
            var inward = new Vector3(-along.z, 0f, along.x);
            var p = corner + along * t;
            float r = TurnIn(w, d);
            float turned = t < r ? (t / r - 1f) * 45f : t > side - r ? (1f - (side - t) / r) * 45f : 0f; // degrees into the corner's quarter: half on each side of it
            if (turned != 0f)
            {
                var centre = corner + along * (turned < 0f ? r : side - r) + inward * r;
                var back = Quaternion.AngleAxis(-turned, Vector3.up);
                (along, inward) = (back * along, back * inward);
                p = centre - inward * r;
            }
            p.y = height;
            float slant = Slant * Mathf.Deg2Rad;
            return (p, Quaternion.LookRotation(along * dir, inward * Mathf.Cos(slant) + Vector3.down * Mathf.Sin(slant)));
        }

        /// <summary>
        /// The points of the way over the ceiling from one place on a wall to another: out onto the ceiling, straight across,
        /// back into the far wall's corner (every point with the body's orientation at it). False: they are too near.
        /// </summary>
        public static bool Crossing(List<(Vector3 pos, Quaternion rot)> path, (Vector3 pos, Quaternion rot) from, (Vector3 pos, Quaternion rot) to, float ceiling)
        {
            Vector3 a = Flat(from, ceiling), b = Flat(to, ceiling);
            var across = b - a;
            if (across.sqrMagnitude < 1f) return false;
            var overhead = Quaternion.LookRotation(across.normalized, Vector3.down);
            path.Clear();
            path.Add((a, overhead));
            path.Add((b, overhead));
            path.Add(to);
            return true;
        }

        /// <summary>The place on the ceiling beside one in a wall's corner.</summary>
        static Vector3 Flat((Vector3 pos, Quaternion rot) at, float ceiling)
        {
            var inward = at.rot * Vector3.up;
            inward.y = 0f;
            var p = at.pos + inward.normalized * (Out - Off);
            p.y = ceiling - Under;
            return p;
        }
    }
}
