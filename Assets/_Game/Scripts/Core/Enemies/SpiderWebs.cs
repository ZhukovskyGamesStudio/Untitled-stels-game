using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The spider's web (pure, unit tested): webs spun across its room like the walls of a simple maze — each a whole
    /// sheet from the floor up to the ceiling, from one long wall towards the other, leaning a few degrees at random, leaving
    /// a gap at alternating ends: no stepping over, no ducking under, the way through zig-zags from gap to gap. None runs
    /// past a doorway. A few more dress the walls and the ceiling (<see cref="Dressing"/>). A player who touches one brings
    /// the spider (<see cref="SpiderBot"/>); every peer spins the same webs from the room and the spider's place.
    /// </summary>
    public static class SpiderWebs
    {
        /// <summary>Where a sheet hangs: across the room (the maze), on a wall's face, or under the ceiling.</summary>
        public enum Place : byte { Across, Wall, Ceiling }

        public struct Strand
        {
            /// <summary>The sheet's foot line (A to B: along the floor, or high on a wall) and the height of its top.</summary>
            public Vector3 A { get; init; }
            public Vector3 B { get; init; }
            public float Top { get; init; }
            /// <summary>
            /// Degrees the sheet leans off the upright, turning about its foot line (positive: its top towards the left of
            /// A→B); a ceiling sheet — how far it droops from the level.
            /// </summary>
            public float Lean { get; init; }
            public Place Kind { get; init; }
            /// <summary>A ceiling sheet: how far it reaches from its edge (A–B, in the ceiling) into the room, to the left of A→B.</summary>
            public float Width { get; init; }
            public float Height => Top - A.y;
        }

        /// <summary>The sheets hang this far over the floor.</summary>
        public const float Foot = 0.03f;
        /// <summary>
        /// How far a sheet's edges go into the wall it is spun from and into the ceiling, metres: anchored in them, as a real
        /// web looks (stopping short of them it hung in the air like a curtain).
        /// </summary>
        public const float IntoWall = 0.04f, IntoCeiling = 0.04f;
        /// <summary>A sheet leans this many degrees off the upright (a ceiling one droops as much), at random between.</summary>
        public const float LeanMin = 3f, LeanMax = 7f;
        /// <summary>A sheet on a wall starts this high over the floor and stands this far off the wall's face at its foot.</summary>
        public const float WallFootMin = 1.3f, WallFootMax = 1.8f, OffWall = 0.03f;

        /// <summary>
        /// The wires of a room (<paramref name="room"/> in x/z, its floor at <paramref name="floorY"/>): across the shorter
        /// side every <paramref name="spacing"/> metres along the longer, a gap of <paramref name="gap"/> at alternating
        /// ends, at most <paramref name="max"/>, none within 1.5 m of a doorway (<paramref name="doors"/>); each leaning a
        /// few degrees either way, drawn from <paramref name="look"/> (its own stream: the maze stays where it was; none — upright).
        /// </summary>
        public static List<Strand> Plan(Rect room, float floorY, IReadOnlyList<Vector3> doors, System.Random rng,
            float spacing = 1.7f, float gap = 1.0f, int max = 6, float ceiling = Stealth.Level.LevelMetrics.WallHeight,
            System.Random look = null)
        {
            var list = new List<Strand>();
            bool alongX = room.width >= room.height;
            float length = alongX ? room.width : room.height, across = alongX ? room.height : room.width;
            if (length < 3f || across < gap + 1.2f) return list;
            // (the room's rect runs along the walls' middles: their faces are half a wall in)
            const float inset = Stealth.Level.LevelMetrics.WallThickness / 2f - IntoWall;
            int n = Mathf.Min(max, Mathf.FloorToInt((length - spacing) / spacing));
            float start = (length - (n - 1) * spacing) / 2f;
            for (int i = 0; i < n; i++)
            {
                float u = start + i * spacing;
                // the wire's line, and its ends from one long wall to the gap before the other
                float from = inset, to = across - inset;
                if (i % 2 == 0) to -= gap; else from += gap;
                rng.NextDouble(); // (the wires' height once: the stream of the rest stays as it was)
                float y = floorY + Foot;
                Vector3 P(float along, float side) => alongX
                    ? new Vector3(room.xMin + along, y, room.yMin + side)
                    : new Vector3(room.xMin + side, y, room.yMin + along);
                var a = P(u, from);
                var b = P(u, to);
                float lean = look == null ? 0f : (look.Next(2) == 0 ? -1f : 1f) * Mathf.Lerp(LeanMin, LeanMax, (float)look.NextDouble());
                bool nearDoor = false;
                foreach (var d in doors)
                    if (Mathf.Abs(d.y - floorY) < 1.5f && DistanceToSegment(new Vector2(d.x, d.z), new Vector2(a.x, a.z), new Vector2(b.x, b.z)) < 1.5f) { nearDoor = true; break; }
                if (!nearDoor) list.Add(new Strand { A = a, B = b, Top = floorY + ceiling + IntoCeiling, Lean = lean });
            }
            return list;
        }

        /// <summary>
        /// The webs that only dress the room around the maze (their own stream <paramref name="rng"/>): one to
        /// <paramref name="walls"/> sheets on the walls' faces, high up and leaning onto the wall, and one to
        /// <paramref name="ceilings"/> under the ceiling along a wall, drooping a little — none by a doorway
        /// (<paramref name="doors"/>). A body brushing a wall's sheet touches it; the ceiling's are out of reach.
        /// </summary>
        public static List<Strand> Dressing(Rect room, float floorY, IReadOnlyList<Vector3> doors, System.Random rng,
            int walls = 3, int ceilings = 2, float ceiling = Stealth.Level.LevelMetrics.WallHeight)
        {
            var list = new List<Strand>();
            if (room.width < 2.5f || room.height < 2.5f) return list;
            const float face = Stealth.Level.LevelMetrics.WallThickness / 2f;
            float top = floorY + ceiling;
            int wantWalls = 1 + rng.Next(Mathf.Max(1, walls)), wantCeilings = 1 + rng.Next(Mathf.Max(1, ceilings));
            int madeWalls = 0, madeCeilings = 0, tries = 0;
            while ((madeWalls < wantWalls || madeCeilings < wantCeilings) && tries++ < 40)
            {
                bool onWall = madeWalls < wantWalls;
                int side = rng.Next(4); // the wall: 0 at −z, 1 at +x, 2 at +z, 3 at −x
                float wallLength = side % 2 == 0 ? room.width : room.height;
                float length = Mathf.Lerp(0.9f, 1.6f, (float)rng.NextDouble());
                float u = Mathf.Lerp(0.5f, wallLength - 0.5f - length, (float)rng.NextDouble()); // along the wall, clear of the corners
                float lean = Mathf.Lerp(LeanMin, LeanMax, (float)rng.NextDouble());
                float reach = Mathf.Lerp(0.6f, 1.2f, (float)rng.NextDouble());
                if (wallLength < length + 1f) continue;
                // a point <paramref name="off"/> in from the wall's face; going up `along` keeps the wall on the left
                Vector3 Face(float along, float y, float off) => side switch
                {
                    0 => new Vector3(room.xMax - along, y, room.yMin + face + off),
                    1 => new Vector3(room.xMax - face - off, y, room.yMax - along),
                    2 => new Vector3(room.xMin + along, y, room.yMax - face - off),
                    _ => new Vector3(room.xMin + face + off, y, room.yMin + along),
                };
                Strand s;
                if (onWall)
                {
                    // up the wall from high over the floor into the ceiling, its top leaning onto the wall's face (on the left)
                    float foot = floorY + Mathf.Lerp(WallFootMin, WallFootMax, (float)rng.NextDouble()), height = top + IntoCeiling - foot;
                    float off = OffWall + height * Mathf.Tan(lean * Mathf.Deg2Rad);
                    s = new Strand { A = Face(u, foot, off), B = Face(u + length, foot, off), Top = top + IntoCeiling, Lean = lean, Kind = Place.Wall };
                }
                else
                {
                    // under the ceiling: its edge in the corner of wall and ceiling, reaching into the room — to the left of
                    // A→B, so it runs the other way along the wall
                    float y = top + IntoCeiling * 0.5f;
                    s = new Strand { A = Face(u + length, y, -IntoWall), B = Face(u, y, -IntoWall), Top = y, Lean = lean, Kind = Place.Ceiling, Width = reach };
                }
                bool nearDoor = false;
                foreach (var d in doors)
                    if (Mathf.Abs(d.y - floorY) < 1.5f && DistanceToSegment(new Vector2(d.x, d.z), new Vector2(s.A.x, s.A.z), new Vector2(s.B.x, s.B.z)) < 1.3f) { nearDoor = true; break; }
                if (nearDoor) continue;
                list.Add(s);
                if (onWall) madeWalls++; else madeCeilings++;
            }
            return list;
        }

        /// <summary>The web's models (Tools/Blender/spiders/web.py, Web0…): the first <see cref="Sheets"/> stand across a room, then one for a wall's face, one for under the ceiling.</summary>
        public const int Sheets = 3, Variants = Sheets + 2;

        /// <summary>Which of the web's models hangs there; <paramref name="roll"/>, 0 up to <see cref="Sheets"/>, picks among those that stand across.</summary>
        public static int Variant(Place kind, int roll) => kind switch { Place.Wall => Sheets, Place.Ceiling => Sheets + 1, _ => roll };

        /// <summary>
        /// How the web's model (a unit square: up along its Y, along its Z) is put over a sheet: its corner at A, turned
        /// along A→B and leant (a ceiling sheet: laid level to the left of A→B, drooping), stretched to it.
        /// </summary>
        public static (Vector3 position, Quaternion rotation, Vector3 scale) Pose(in Strand s)
        {
            var along = s.B - s.A;
            float length = along.magnitude;
            var dir = length > 1e-4f ? along / length : Vector3.forward;
            if (s.Kind == Place.Ceiling)
                return (s.A, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, 90f + s.Lean), new Vector3(1f, s.Width, length));
            float slant = Mathf.Cos(s.Lean * Mathf.Deg2Rad);
            return (s.A, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, s.Lean), new Vector3(1f, s.Height / Mathf.Max(0.1f, slant), length));
        }

        /// <summary>A sheet as something to stand on: the spider's feet hold it like a wall, on either face (nothing else does).</summary>
        public readonly struct Sheet
        {
            public Vector3 Origin { get; init; }
            /// <summary>Its edges' directions (from A towards B, and up it) and out of one of its faces.</summary>
            public Vector3 Along { get; init; }
            public Vector3 Up { get; init; }
            public Vector3 Normal { get; init; }
            public float Length { get; init; }
            public float Height { get; init; }
            public Place Kind { get; init; }

            /// <summary>Where a ray (<paramref name="dir"/> of length 1) meets it within <paramref name="reach"/>, and out of the face it met.</summary>
            public bool Meets(Vector3 from, Vector3 dir, float reach, out float distance, out Vector3 normal)
            {
                float off = Vector3.Dot(from - Origin, Normal), closing = Vector3.Dot(dir, Normal);
                normal = off >= 0f ? Normal : -Normal;
                distance = Mathf.Abs(closing) > 1e-5f ? -off / closing : -1f;
                if (distance < 0f || distance > reach) return false;
                var at = from + dir * distance - Origin;
                float along = Vector3.Dot(at, Along), up = Vector3.Dot(at, Up);
                return along >= 0f && along <= Length && up >= 0f && up <= Height;
            }
        }

        /// <summary>The sheet as it hangs (<see cref="Pose"/>).</summary>
        public static Sheet Surface(in Strand s)
        {
            var (at, turn, size) = Pose(s);
            return new Sheet { Origin = at, Along = turn * Vector3.forward, Up = turn * Vector3.up, Normal = turn * Vector3.right, Length = size.z, Height = size.y, Kind = s.Kind };
        }

        /// <summary>A body (feet at <paramref name="feet"/>, this tall and wide) touches the sheet (a leaning one where the body's middle meets it).</summary>
        public static bool Touches(in Strand s, Vector3 feet, float height, float radius = 0.3f)
        {
            if (s.Kind == Place.Ceiling) return false; // out of reach
            if (feet.y + height < s.A.y || feet.y > s.Top) return false;
            // the sheet's line at the height of the body's middle (within the sheet): a leaning sheet is off its foot line there
            float h = Mathf.Clamp((Mathf.Max(feet.y, s.A.y) + Mathf.Min(feet.y + height, s.Top)) / 2f - s.A.y, 0f, s.Height);
            var up = Pose(s).rotation * Vector3.up;
            var shift = up.y > 1e-3f ? new Vector3(up.x, 0f, up.z) * (h / up.y) : Vector3.zero;
            return DistanceToSegment(new Vector2(feet.x - shift.x, feet.z - shift.z), new Vector2(s.A.x, s.A.z), new Vector2(s.B.x, s.B.z)) < radius + 0.03f;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }
    }
}
