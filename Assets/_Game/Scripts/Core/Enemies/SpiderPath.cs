using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Where the spider's body goes in its room (pure): round it in the corner between the walls and the ceiling, slantwise,
    /// so that the legs of one side stand on the wall and the other side's on the ceiling; from wall to wall in an arc, not
    /// nose first into the corner; over the ceiling to the opposite wall; over a web of its room as over a wall; and its leap. Its feet find their own places (ProceduralLegs).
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

        /// <summary>The distance along the loop nearest to a point.</summary>
        public static float Nearest(Vector3 min, Vector3 max, Vector3 p)
        {
            float w = max.x - min.x, d = max.z - min.z, x = Mathf.Clamp(p.x, min.x, max.x), z = Mathf.Clamp(p.z, min.z, max.z);
            float best = Mathf.Abs(p.z - min.z), t = x - min.x;
            void Try(float dist, float at) { if (dist < best) (best, t) = (dist, at); }
            Try(Mathf.Abs(p.x - max.x), w + (z - min.z));
            Try(Mathf.Abs(p.z - max.z), w + d + (max.x - x));
            Try(Mathf.Abs(p.x - min.x), 2f * w + d + (max.z - z));
            return t;
        }

        // ------------------------------------------------------------------ over a web

        /// <summary>It turns off its wall onto a sheet this far before it; nearer than <see cref="TooNear"/> it turns back instead.</summary>
        public const float TurnOff = 0.9f, TooNear = 0.25f;
        /// <summary>A sheet shorter than this is no way anywhere, metres.</summary>
        const float ShortSheet = 1.6f;
        /// <summary>It comes onto the sheet this far from the wall, leaves it this far before its free edge, and comes to the far wall this far past it; its feet' plane is so far off the sheet.</summary>
        const float On = 0.8f, Leave = 0.35f, Past = 0.5f, OffSheet = 0.09f;

        /// <summary>A sheet across the room, as a way: from the wall it is spun from towards its free edge.</summary>
        static (Vector3 foot, Vector3 out_) Way(in SpiderWebs.Sheet sheet, Vector3 min, Vector3 max)
        {
            float Off(Vector3 p) => Mathf.Min(Mathf.Min(Mathf.Abs(p.x - min.x), Mathf.Abs(p.x - max.x)), Mathf.Min(Mathf.Abs(p.z - min.z), Mathf.Abs(p.z - max.z)));
            var end = sheet.Origin + sheet.Along * sheet.Length;
            return Off(sheet.Origin) <= Off(end) ? (sheet.Origin, sheet.Along) : (end, -sheet.Along);
        }

        /// <summary>On the sheet, <paramref name="a"/> metres from its wall at the world's height <paramref name="y"/>.</summary>
        static Vector3 At(in SpiderWebs.Sheet sheet, (Vector3 foot, Vector3 out_) way, float a, float y) =>
            way.foot + way.out_ * a + sheet.Up * ((y - way.foot.y) / sheet.Up.y);

        /// <summary>A sheet it can walk over to the opposite wall, and where on the loop it is spun from.</summary>
        public static bool Walkable(in SpiderWebs.Sheet sheet, Vector3 min, Vector3 max, float height, out float t)
        {
            t = 0f;
            if (sheet.Kind != SpiderWebs.Place.Across || sheet.Length < ShortSheet) return false;
            t = Nearest(min, max, At(sheet, Way(sheet, min, max), 0f, height));
            return true;
        }

        /// <summary>
        /// The way over a web as over a wall: from <paramref name="from"/>, on the wall it is spun from, onto its near face,
        /// along it (sinking <paramref name="dip"/> metres on the way), at its free edge up into the corner under the
        /// ceiling, over the ceiling past the edge and onto the opposite wall — a point every few centimetres, each with
        /// the body's orientation. Where on the loop it ends, going which way.
        /// </summary>
        public static (float t, float dir) Bridge(List<(Vector3 pos, Quaternion rot)> path, in SpiderWebs.Sheet sheet, (Vector3 pos, Quaternion rot) from,
            Vector3 min, Vector3 max, float height, float ceiling, float dip)
        {
            var way = Way(sheet, min, max);
            var out_ = way.out_;
            var n = sheet.Normal * (Vector3.Dot(from.pos - sheet.Origin, sheet.Normal) >= 0f ? 1f : -1f);
            var side = new Vector3(n.x, 0f, n.z).normalized;
            float on = On, off = sheet.Length - Leave, low = height - 0.25f;
            dip = Mathf.Min(dip, (off - on) * 0.4f);
            var edge = At(sheet, way, sheet.Length, height);
            var far = edge + out_ * 100f - side * Past;
            far = new Vector3(Mathf.Clamp(far.x, min.x, max.x), height, Mathf.Clamp(far.z, min.z, max.z));
            float t = Nearest(min, max, far), dir = Vector3.Dot(Wall(min, max, height, t, 1f).rot * Vector3.forward, side) < 0f ? 1f : -1f;
            var to = Wall(min, max, height, t, dir);
            var over = (edge + out_ * (Vector3.Dot(to.pos - edge, out_) * 0.45f)) + side * 0.05f;
            over.y = ceiling - Under;

            path.Clear();
            path.Add(from);
            var a = (from.pos, up: from.rot * Vector3.up, go: from.rot * Vector3.forward);
            void To(Vector3 pos, Vector3 up, Vector3 go)
            {
                go = go.normalized;
                up = up.normalized;
                float chord = (pos - a.pos).magnitude;
                int steps = Mathf.Max(1, Mathf.CeilToInt(chord / 0.03f));
                for (int i = 1; i <= steps; i++)
                {
                    float s = i / (float)steps, s2 = s * s, s3 = s2 * s;
                    var p = a.pos * (2f * s3 - 3f * s2 + 1f) + a.go * (chord * (s3 - 2f * s2 + s)) + pos * (3f * s2 - 2f * s3) + go * (chord * (s3 - s2));
                    var heading = a.pos * (6f * s2 - 6f * s) + a.go * (chord * (3f * s2 - 4f * s + 1f)) + pos * (6f * s - 6f * s2) + go * (chord * (3f * s2 - 2f * s));
                    var back = Vector3.Slerp(a.up, up, Mathf.SmoothStep(0f, 1f, s));
                    path.Add((p, Quaternion.LookRotation(Vector3.ProjectOnPlane(heading, back), back)));
                }
                a = (pos, up, go);
            }
            To(At(sheet, way, on, low) + n * OffSheet, n, out_ - Vector3.up * (dip > 0.1f ? 0.4f : 0f));
            To(At(sheet, way, (on + off) / 2f, low - dip) + n * OffSheet, n, out_);
            To(At(sheet, way, off, height) + n * Off, n + Vector3.down, out_ + Vector3.up * 0.15f);
            To(over, Vector3.down, out_ - side * 0.7f);
            To(to.pos, to.rot * Vector3.up, to.rot * Vector3.forward);
            return (t, dir);
        }

        /// <summary><paramref name="left"/> metres on along a path from between its points <paramref name="step"/> − 1 and <paramref name="step"/>; true at its end.</summary>
        public static bool Follow(IReadOnlyList<(Vector3 pos, Quaternion rot)> path, ref int step, ref Vector3 pos, ref Quaternion rot, float left)
        {
            while (step < path.Count)
            {
                var (to, facing) = path[step];
                float there = (to - pos).magnitude;
                if (there > left)
                {
                    float k = left / there;
                    (pos, rot) = (Vector3.Lerp(pos, to, k), Quaternion.Slerp(rot, facing, k));
                    return false;
                }
                (pos, rot) = (to, facing);
                left -= there;
                step++;
            }
            return true;
        }

        // ------------------------------------------------------------------ through the air

        /// <summary>How high the leap's arc goes over the straight way, and how far it pushes itself off what it stood on, metres.</summary>
        const float Arc = 0.55f, PushOff = 0.35f;

        /// <summary>
        /// The leap at <paramref name="k"/> (0…1) of it: off what it stands on along its own up, and only once it is clear of it
        /// turned to land on its feet (turned at once, its legs went into the wall).
        /// </summary>
        public static (Vector3 pos, Quaternion rot) Leap((Vector3 pos, Quaternion rot) from, Vector3 to, float k)
        {
            float rise = Mathf.Sin(k * Mathf.PI);
            var flat = to - from.pos;
            flat.y = 0f; // (straight down its wall it lands along it, not tail first in it)
            var land = Quaternion.LookRotation(flat.sqrMagnitude > 0.5f ? flat : Vector3.ProjectOnPlane(from.rot * Vector3.forward, Vector3.up) + Vector3.forward * 1e-3f, Vector3.up);
            return (Vector3.Lerp(from.pos, to, k) + Vector3.up * (rise * Arc) + from.rot * Vector3.up * (rise * PushOff),
                Quaternion.Slerp(from.rot, land, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.65f, k))));
        }

        /// <summary>Back up to its wall: it turns to it only over the floor and comes to it from the room.</summary>
        public static (Vector3 pos, Quaternion rot) Return((Vector3 pos, Quaternion rot) from, (Vector3 pos, Quaternion rot) wall, float k) =>
            (Vector3.Lerp(from.pos, wall.pos, k) + wall.rot * Vector3.up * (Mathf.Sin(k * Mathf.PI) * PushOff),
                Quaternion.Slerp(from.rot, wall.rot, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.9f, k))));
    }
}
