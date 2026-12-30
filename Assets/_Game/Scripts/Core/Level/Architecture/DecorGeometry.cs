using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Measures and span maths the architecture shares: the wall's thickness, window holes, how far trims reach round a
    /// corner, what is left of a wall face after its openings, signs and switches, a rectangle minus its holes.
    /// </summary>
    public static class DecorGeometry
    {
        internal const float T = LevelMetrics.WallThickness;

        /// <summary>How far past its opening a window's hole in the finishes and the strips reaches, each side (the frame overhangs it by 6 cm).</summary>
        internal const float WindowMargin = 0.08f;

        internal const float WindowBottom = LevelMetrics.WindowCenterY - LevelMetrics.WindowHeight / 2f - 0.08f;

        internal const float WindowTop = LevelMetrics.WindowCenterY + LevelMetrics.WindowHeight / 2f + 0.08f;

        /// <summary>Whole decals for an expected count (the fraction is a chance of one more).</summary>
        internal static int Count(System.Random rng, float expected)
        {
            int n = Mathf.FloorToInt(expected);
            return n + (rng.Value() < expected - n ? 1 : 0);
        }

        /// <summary>Height / width of a decal's texture (1 without one).</summary>
        internal static float Aspect(Material m)
        {
            var t = m != null ? m.mainTexture : null;
            return t != null && t.width > 0 ? (float)t.height / t.width : 1f;
        }

        /// <summary>
        /// From where to where a face's decoration runs along it: into the room's corners, past the corner post on that side;
        /// at the joint of a bent wall exactly to the joint. A post in the middle of a straight wall is shared with the face
        /// that runs on behind it: half each.
        /// </summary>
        internal static (float, float) Reach(WallFace f) =>
            (f.CornerA ? (f.StraightA ? -T / 2f : -T) : f.JointA ? -T / 2f : 0f,
             f.Length + (f.CornerB ? (f.StraightB ? T / 2f : T) : f.JointB ? T / 2f : 0f));

        /// <summary>A chair rail's half height and how far a light switch's plate reaches up and down and to each side (kit_rail, the LightSwitch prefab).</summary>
        public const float RailHalf = 0.035f, SwitchHalfHeight = 0.0625f, SwitchHalfWidth = 0.0425f;

        /// <summary>The rail ends this far short of a switch's plate, and no shorter stub of it is left by a doorway.</summary>
        public const float SwitchClear = 0.03f, RailStub = 0.2f;

        /// <summary>
        /// Along-wall spans of this face where a light switch's plate sits across a rail at <paramref name="y"/> above the
        /// floor: the rail stops short of the plate (it ran over it — only the plate's top edge showed above the rail).
        /// </summary>
        internal static List<(float, float)> SwitchSpans(WallFace f, List<SwitchSpot> switches, float y)
        {
            var spans = new List<(float, float)>();
            if (switches == null) return spans;
            foreach (var s in switches)
            {
                if (Vector3.Dot(s.Facing, f.Normal) < 0.9f || Mathf.Abs(s.Position.y - f.A.y - y) > SwitchHalfHeight + RailHalf + 0.01f) continue;
                var d = new Vector3(s.Position.x - f.A.x, 0f, s.Position.z - f.A.z);
                if (Mathf.Abs(Vector3.Dot(d, f.Normal) - T / 2f) > 0.05f) continue; // another wall (the plate is on the face, A on the wall's axis)
                float u = Vector3.Dot(d, f.Along), half = SwitchHalfWidth + SwitchClear;
                if (u + half > -T && u - half < f.Length + T) spans.Add((u - half, u + half));
            }
            return spans;
        }

        /// <summary>How far a doorway's trim reaches onto the wall past the opening's edge (the kit's casing, the pilasters).</summary>
        public static float TrimReach(DoorTrim t) => t switch
        {
            DoorTrim.Casing => 0.17f,                         // jamb 12 cm + the head's cornice
            DoorTrim.SteelFrame => FrameFace + 0.005f,
            DoorTrim.Arch or DoorTrim.Pilasters => PilasterOffset + PilasterHalfWidth + 0.01f,
            _ => 0f,
        };

        /// <summary>How far the frame of a vent (its flanges) or of a squeeze slot reaches onto the wall past the opening's edge.</summary>
        public const float FrameReach = 0.08f;

        /// <summary>How wide a steel door frame's face is on the wall (kit_frame_jamb, kit_frame_head).</summary>
        internal const float FrameFace = 0.05f;

        /// <summary>From where to where a corner guard stands (kit_corner_guard): off the coved skirting, up to four feet over it.</summary>
        internal const float GuardFoot = 0.1f, GuardTop = 1.32f;

        /// <summary>
        /// A handrail's half height, how far its turned end reaches along the wall (kit_handrail, kit_handrail_end), how far it
        /// stays off a corner, off a door frame or a thing on the wall and off a street door (its own casing is wider), and the
        /// shortest one worth hanging.
        /// </summary>
        internal const float HandrailHalf = 0.06f, HandrailTurn = 0.058f, HandrailOffCorner = 0.1f, HandrailOff = 0.05f, HandrailOffDoor = 0.16f, HandrailLeast = 0.4f;

        /// <summary>The department's stripe along a hospital corridor: from here to here over the top of its lower band.</summary>
        internal const float StripeFrom = 0.18f, StripeTo = 0.24f;

        /// <summary>Along-wall spans of this face where something hangs on it (floor plan rectangles) and a rail must stop.</summary>
        internal static List<(float, float)> HungSpans(WallFace f, List<(int floor, Rect area)> hung)
        {
            var spans = new List<(float, float)>();
            if (hung == null) return spans;
            var a = new Vector2(f.A.x, f.A.z);
            var along = new Vector2(f.Along.x, f.Along.z);
            var n = new Vector2(f.Normal.x, f.Normal.z);
            foreach (var (floor, area) in hung)
            {
                if (floor != f.Floor) continue;
                var d = area.center - a;
                var half = area.size / 2f;
                float u = Vector2.Dot(d, along), hu = Mathf.Abs(along.x) * half.x + Mathf.Abs(along.y) * half.y;
                float out_ = Vector2.Dot(d, n), hn = Mathf.Abs(n.x) * half.x + Mathf.Abs(n.y) * half.y;
                if (out_ + hn < T / 2f || out_ - hn > T / 2f + HandrailTurn || u + hu < -T || u - hu > f.Length + T) continue;
                spans.Add((u - hu, u + hu));
            }
            return spans;
        }

        /// <summary>How far the wall finish quads stand off the wall (no z-fighting with it).</summary>
        public const float FinishLift = 0.006f;

        /// <summary>A pilaster's centre from the opening's edge, and half its base's width (kit_pilaster).</summary>
        internal const float PilasterOffset = 0.3f, PilasterHalfWidth = 0.23f;

        /// <summary>The height kit_pilaster is modelled at (style_kit.py), metres.</summary>
        internal const float PilasterHeight = 3f;

        /// <summary>The cornice hangs this far under the ceiling (kit_crown): pilasters stop under it.</summary>
        public const float CrownDrop = 0.23f;

        /// <summary>How far whatever frames an opening reaches onto its wall: a vent's flanges, a slot's frame, the style's door trim.</summary>
        public static float ReachOf(WallOpening o, StyleGeometry g) => o.Vent || o.Squeeze || o.Vault ? FrameReach : TrimReach(g.Doors);

        /// <summary>Along-wall spans of this face covered by the frames and trims of openings in the same wall (and its other face).</summary>
        internal static List<(float, float)> TrimSpans(WallFace f, LevelShell shell, StyleGeometry g)
        {
            var spans = new List<(float, float)>();
            var dir = f.Along;
            foreach (var o in shell.Openings)
            {
                float reach = ReachOf(o, g);
                if (reach <= 0f || o.Exterior || o.Floor != f.Floor || Mathf.Abs(Vector3.Dot(o.Along, dir)) < 0.99f) continue;
                var d = new Vector3(o.Center.x - f.A.x, 0f, o.Center.z - f.A.z);
                if (Mathf.Abs(Vector3.Dot(d, f.Normal)) > 0.05f) continue; // another wall
                float u = Vector3.Dot(d, dir), half = o.Width / 2f + reach;
                if (u + half < -T || u - half > f.Length + T) continue;
                spans.Add((u - half, u + half));
            }
            return spans;
        }

        /// <summary>How far the pipes keep off what is mounted over a doorway (their bends' radius and a hand's width).</summary>
        public const float SignClear = 0.2f;

        /// <summary>Along-wall spans of this face under what is mounted over its doorways (<see cref="LevelShell.Signs"/>).</summary>
        internal static List<(float, float)> SignSpans(WallFace f, LevelShell shell)
        {
            var spans = new List<(float, float)>();
            foreach (var s in shell.Signs)
            {
                if (s.Floor != f.Floor || Mathf.Abs(Vector3.Dot(s.Along, f.Along)) < 0.99f) continue;
                var d = new Vector3(s.Center.x - f.A.x, 0f, s.Center.z - f.A.z);
                if (Mathf.Abs(Vector3.Dot(d, f.Normal)) > 0.05f) continue; // another wall
                float u = Vector3.Dot(d, f.Along), half = s.HalfWidth + SignClear;
                if (u + half > -T && u - half < f.Length + T) spans.Add((u - half, u + half));
            }
            return spans;
        }

        /// <summary>The parts of [<paramref name="u0"/>, <paramref name="u1"/>] outside <paramref name="spans"/> (pieces under 5 cm dropped).</summary>
        public static List<(float a, float b)> Around(float u0, float u1, List<(float a, float b)> spans)
        {
            var parts = new List<(float, float)>();
            spans.Sort((x, y) => x.a.CompareTo(y.a));
            float cur = u0;
            foreach (var (a, b) in spans)
            {
                if (b <= cur) continue;
                if (a >= u1) break;
                if (a - cur >= 0.05f) parts.Add((cur, a));
                cur = Mathf.Max(cur, b);
            }
            if (u1 - cur >= 0.05f) parts.Add((cur, u1));
            return parts;
        }

        /// <summary>
        /// Along-wall spans of the holes in this face: its windows (only outer walls have them) and every opening of the wall
        /// it is a face of (a doorway, an inner window, a crawl way: a full-height face may run past one).
        /// </summary>
        internal static List<(float, float)> WindowHoles(WallFace f, LevelShell shell)
        {
            var holes = new List<(float, float)>();
            var dir = f.Along;
            foreach (var o in shell.Openings)
            {
                if (o.Floor != f.Floor || Mathf.Abs(Vector3.Dot(o.Along, f.Normal)) > 0.1f) continue;
                var d = new Vector3(o.Center.x - f.A.x, 0f, o.Center.z - f.A.z);
                if (Mathf.Abs(Vector3.Dot(d, f.Normal)) > 0.3f) continue; // (the opening's centre line, half a wall behind the face)
                float u = Vector3.Dot(d, dir);
                if (u < -o.Width / 2f || u > f.Length + o.Width / 2f) continue;
                holes.Add((u - o.Width / 2f, u + o.Width / 2f));
            }
            if (!f.Exterior) { holes.Sort((a, b) => a.Item1.CompareTo(b.Item1)); return holes; }
            foreach (var (pos, _, width) in shell.Windows)
            {
                if (LevelLayout.FloorOf(pos.y - LevelMetrics.WindowCenterY) != f.Floor) continue;
                var d = new Vector3(pos.x - f.A.x, 0f, pos.z - f.A.z);
                float across = Vector3.Dot(d, f.Normal);
                if (Mathf.Abs(across) > 0.2f) continue;
                float u = Vector3.Dot(d, dir);
                float half = width / 2f + WindowMargin;
                if (u < -half || u > f.Length + half) continue;
                holes.Add((u - half, u + half));
            }
            holes.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            return holes;
        }

        internal static bool Inside(List<(float a, float b)> holes, float u, float margin)
        {
            foreach (var (a, b) in holes) if (u > a - margin && u < b + margin) return true;
            return false;
        }

        /// <summary>The horizontal normal of a wall running along <paramref name="along"/>, the same whichever face it is seen from.</summary>
        public static Vector3 Across(Vector3 along)
        {
            var n = new Vector3(-along.z, 0f, along.x).normalized;
            return n.x < -1e-4f || (Mathf.Abs(n.x) <= 1e-4f && n.z < 0f) ? -n : n;
        }

        /// <summary>A rectangle minus holes (pure): the pieces left, at most four round each hole.</summary>
        public static List<(Vector2 min, Vector2 max)> CutHoles(Vector2 min, Vector2 max, List<Rect> holes)
        {
            var pieces = new List<(Vector2, Vector2)> { (min, max) };
            if (holes == null) return pieces;
            foreach (var h in holes)
            {
                var next = new List<(Vector2, Vector2)>();
                foreach (var (a, b) in pieces)
                {
                    float hx0 = Mathf.Max(a.x, h.xMin), hx1 = Mathf.Min(b.x, h.xMax), hz0 = Mathf.Max(a.y, h.yMin), hz1 = Mathf.Min(b.y, h.yMax);
                    if (hx0 >= hx1 - 1e-4f || hz0 >= hz1 - 1e-4f) { next.Add((a, b)); continue; }
                    if (hz0 > a.y + 1e-4f) next.Add((a, new Vector2(b.x, hz0)));                              // below the hole
                    if (hz1 < b.y - 1e-4f) next.Add((new Vector2(a.x, hz1), b));                              // above it
                    if (hx0 > a.x + 1e-4f) next.Add((new Vector2(a.x, hz0), new Vector2(hx0, hz1)));          // left of it
                    if (hx1 < b.x - 1e-4f) next.Add((new Vector2(hx1, hz0), new Vector2(b.x, hz1)));          // right of it
                }
                pieces = next;
            }
            return pieces;
        }
    }
}
