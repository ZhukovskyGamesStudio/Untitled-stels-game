using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// Where a hand takes a drawer or a door of a piece of furniture (pure, tested): shut, it is pulled by its handle — or, with
    /// none, by its free edge —; open, it is pushed home by the palm on its front. Everything as the part stands shut, in the
    /// world: the hand rides on the part from there (<c>StoragePart</c>).
    /// </summary>
    public static class PartHandle
    {
        static readonly string[] s_Names = { "Handle", "Pull", "Knob", "Latch" };

        /// <summary>A part of another material that rides on a door or a drawer is its handle, by its name (<c>AccentHandleDoor2</c>, <c>TrimPullDrawer0</c>).</summary>
        public static bool Is(string name)
        {
            foreach (var n in s_Names)
                if (name.Contains(n)) return true;
            return false;
        }

        /// <summary>
        /// The bar, the lever or the knob itself among the separate pieces of a handle's mesh (their boxes, world): the one
        /// that stands out farthest and is longest. The same mesh often holds more — a locker's number plate, a fridge's badge, a
        /// desk's lock —, and the middle of it all lay beside the handle.
        /// </summary>
        /// <param name="face">How far along <paramref name="forward"/> (world) the part's own front is.</param>
        public static Bounds? Bar(IReadOnlyList<Bounds> pieces, float face, Vector3 forward, Vector3 side) => Best(pieces, face, forward, side, Told.ByName);

        /// <summary>
        /// The handle among all that a part is made of and all that rides on it, for one with no handle by name: what is held off
        /// the front by its posts, or, there being none, what stands out of it at all (a pull sunk into the door); null: neither.
        /// </summary>
        public static Bounds? BuiltIn(IReadOnlyList<Bounds> pieces, float face, Vector3 forward, Vector3 side) =>
            Best(pieces, face, forward, side, Told.HeldOff) ?? Best(pieces, face, forward, side, Told.StandingOut);

        enum Told { ByName, HeldOff, StandingOut }

        static Bounds? Best(IReadOnlyList<Bounds> pieces, float face, Vector3 forward, Vector3 side, Told told)
        {
            Bounds? best = null;
            float most = 0f;
            foreach (var b in pieces)
            {
                float deep = Along(b, forward) / 2f, middle = Vector3.Dot(b.center, forward), wide = Along(b, side);
                if (told != Told.ByName && Mathf.Min(wide, b.size.y) > Broadest) continue;
                if (told == Told.HeldOff && middle - deep < face + Gap || told == Told.StandingOut && middle + deep < face + Stands) continue;
                float worth = Mathf.Max(middle + deep - face, Flush) * Mathf.Max(wide, b.size.y); // (one sunk into the front: the longest)
                if (worth <= most) continue;
                (best, most) = (b, worth);
            }
            return best;
        }

        /// <summary>The boxes of a mesh's separate pieces — what no triangle joins (its corners as they lie, twins at one place are one).</summary>
        public static List<Bounds> Pieces(IReadOnlyList<Vector3> corners, IReadOnlyList<int> triangles)
        {
            var root = new int[corners.Count];
            var known = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < root.Length; i++)
            {
                var at = Vector3Int.RoundToInt(corners[i] / OnePlace);
                if (!known.TryGetValue(at, out root[i])) known[at] = root[i] = i;
            }
            int Of(int i)
            {
                while (root[i] != i) i = root[i] = root[root[i]];
                return i;
            }
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                int a = Of(triangles[i]);
                root[Of(triangles[i + 1])] = a;
                root[Of(triangles[i + 2])] = Of(a);
            }
            var pieces = new List<Bounds>();
            var piece = new Dictionary<int, int>();
            foreach (int i in triangles)
            {
                int of = Of(i);
                if (!piece.TryGetValue(of, out int k))
                {
                    piece[of] = pieces.Count;
                    pieces.Add(new Bounds(corners[i], Vector3.zero));
                    continue;
                }
                var b = pieces[k];
                b.Encapsulate(corners[i]);
                pieces[k] = b;
            }
            return pieces;
        }

        /// <summary>
        /// What the fist closes round to pull a part open: its <paramref name="handle"/> along the way it runs, or the edge of its
        /// <paramref name="front"/> away from its hinge (a drawer's, a flap's upper one, a sash's lower one).
        /// <paramref name="forward"/>: out into the room; <paramref name="side"/>: to the right of who faces it;
        /// <paramref name="level"/>: the height (world) one takes an upright handle at, if it is that long.
        /// </summary>
        public static HandPlace Take(PartMotion motion, Bounds front, Bounds? handle, Vector3 forward, Vector3 side, bool rightHinge, float level)
        {
            var place = new HandPlace { Job = HandJob.Lever, Normal = forward };
            if (handle is { } bar)
            {
                float wide = Along(bar, side), high = bar.size.y, deep = Along(bar, forward);
                bool lies = wide >= high;
                place.Along = lies ? side : Vector3.up;
                place.Radius = Mathf.Clamp(Mathf.Min(Mathf.Min(wide, high), deep) / 2f, Thinnest, Thickest);
                place.Point = Out(bar, forward, place.Radius);
                if (!lies) place.Point.y = Level(bar, level);
                return place;
            }
            place.Radius = EdgeRadius;
            place.Point = Out(front, forward, EdgeRadius);
            if (motion == PartMotion.Door)
            {
                place.Along = Vector3.up;
                place.Point += side * ((rightHinge ? -1f : 1f) * (Along(front, side) / 2f - EdgeRadius));
                place.Point.y = Level(front, level);
                return place;
            }
            place.Along = side;
            place.Point.y = motion == PartMotion.Sash ? front.min.y + EdgeRadius : front.max.y - EdgeRadius;
            return place;
        }

        /// <summary>
        /// Where the palm pushes an open part shut: a drawer in its middle (on its handle, where it has one), a door near its
        /// free edge, a flap under it; a sash is pulled down by what it was lifted by.
        /// </summary>
        public static HandPlace Push(PartMotion motion, Bounds front, Bounds? handle, Vector3 forward, Vector3 side, bool rightHinge, float level)
        {
            if (motion == PartMotion.Sash) return Take(motion, front, handle, forward, side, rightHinge, level);
            var place = new HandPlace { Job = HandJob.Shove, Normal = forward };
            if (motion == PartMotion.Drawer)
            {
                place.Point = Out(handle ?? front, forward, 0f);
                return place;
            }
            place.Point = Out(front, forward, 0f);
            float half = Along(front, side) / 2f;
            if (motion == PartMotion.Door)
            {
                place.Point += side * ((rightHinge ? -1f : 1f) * (half - Mathf.Min(FromEdge, half)));
                place.Point.y = Level(front, level);
            }
            else place.Point.y = front.max.y - Mathf.Min(FromEdge, front.size.y / 2f);
            return place;
        }

        /// <summary>
        /// The step up to a part to be opened (<paramref name="step"/> over the floor, by somebody <paramref name="before"/> metres
        /// before its front) as far as the part leaves room: it comes <paramref name="outBy"/> metres out at them.
        /// </summary>
        public static Vector3 StepClear(Vector3 step, Vector3 forward, float before, float outBy)
        {
            float nearer = -Vector3.Dot(step, forward), room = Mathf.Max(0f, before - outBy - Body);
            return nearer > room ? step + forward * (nearer - room) : step;
        }

        /// <summary>How far a person <paramref name="before"/> metres before a front steps back out of the way of what comes <paramref name="outBy"/> metres out of it, metres.</summary>
        public static float StepBack(float before, float outBy) => Mathf.Clamp(outBy + Body - before, 0f, BackMost);

        static float Along(Bounds b, Vector3 way) => Vector3.Dot(b.size, StorageMath.Abs(way));

        /// <summary>The middle of a box, brought out to its front but for <paramref name="under"/> metres.</summary>
        static Vector3 Out(Bounds b, Vector3 forward, float under) => b.center + forward * (Along(b, forward) / 2f - under);

        /// <summary>As high as asked along an upright handle or edge, off its ends.</summary>
        static float Level(Bounds b, float level)
        {
            float room = Mathf.Min(FromEnd, b.size.y / 2f);
            return Mathf.Clamp(level, b.min.y + room, b.max.y - room);
        }

        // a bar with no name is held off the front by this much, or stands so far out of it, and is no broader; corners nearer
        // than this are one; a handle sunk into the front is taken to stand out so much, metres
        const float Gap = 0.004f, Stands = 0.008f, Broadest = 0.06f, OnePlace = 0.0002f, Flush = 0.001f;

        // a handle's bar is no thinner and no thicker from its middle line than this; an edge taken for want of one is taken so
        // deep; a hand on something upright stays so far off its ends; the palm goes so far from a front's free edge; and a
        // person's body needs so much room before a part that comes out, and gives way to one by no more than that, metres
        const float Thinnest = 0.005f, Thickest = 0.02f, EdgeRadius = 0.01f, FromEnd = 0.06f, FromEdge = 0.12f, Body = 0.28f, BackMost = 0.35f;
    }
}
