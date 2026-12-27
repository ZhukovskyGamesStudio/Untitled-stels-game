using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The light a room gets through its openings from the fixtures of the rooms behind them, in the house's baked lamp
    /// shadows (<see cref="LampBake"/>, step 3 of the render plan; pure): which openings pass light and between which
    /// rooms (<see cref="Sides"/>), the byte each is told by in the map (<see cref="Bytes"/>), whether a straight way
    /// goes through one (<see cref="Passes"/> — the kernel's Through, line for line), how a point keeps the light
    /// (<see cref="Encode"/>, <see cref="Light"/> — the shader's StealthLampBakeDoorLight), and what a door lets of it by
    /// (<see cref="Let"/>). The map keeps, a point of <see cref="LampBakeGrid"/>, that light for a surface facing up,
    /// across x and across z: of the opening that gives the point the most and, apart, of the next one, each with its
    /// opening's byte (<see cref="Read"/>: how a place between the points reads them); a small table (a column a byte, a row
    /// a room's colour) holds what that opening gives now — the colour and strength of the room behind, and how far its
    /// door stands open.
    /// </summary>
    public static class LampBakeDoors
    {
        /// <summary>The most light a point keeps, in the kernel's units (a fixture's brightest face counts 1): more is cut. Light through a doorway is a few hundredths.</summary>
        public const float Most = 0.25f;
        /// <summary>The bytes openings are told by: 0 is "none", 255 the mark of a point inside a solid (the fill gives it its neighbours').</summary>
        public const int FirstByte = 1, LastByte = 254;
        /// <summary>What glazed leaves let through when shut.</summary>
        public const float Glazed = 0.85f;
        /// <summary>What a crawl way's grille lets through: the free share between its slats and frame (its model: slats 6 cm deep, 1.2 cm thick, tilted 35°, 18 cm apart).</summary>
        public const float Grille = 0.7f;

        /// <summary>One opening seen from one of its two rooms: the room lit through it, the room whose fixtures light it, and where it stands.</summary>
        public struct Side
        {
            /// <summary>The plan's opening (−1: a railing — the wall itself is the opening).</summary>
            internal int Opening;
            internal int Wall;
            /// <summary>The room that gets the light, and the room it comes from.</summary>
            internal int Room, Behind;
            /// <summary>The middle of the opening on the plan (x, z) and the wall's direction there.</summary>
            internal Vector2 Centre, Along;
            /// <summary>Half its width along the wall; the heights between which a way counts as through it.</summary>
            internal float Half, Low, High;
            /// <summary>What the map calls it (0: no byte was free — it gives no light).</summary>
            internal byte Byte;
        }

        /// <summary>
        /// Whether a fixture behind an opening can light any point over <paramref name="cell"/> (a rectangle on the plan, x
        /// and z, on the side the opening lights) — the kernel's test for a point (LampBake.urtshader, BakeDoors: within the
        /// light's range, the wall between the point and the fixture, the straight way to the fixture's middle through the
        /// wall no further from the opening's middle than half its width and the fixture's <paramref name="size"/>), taken
        /// for every point of the cell at once: never "no" where the kernel would go to the fixture from one of them.
        /// </summary>
        public static bool Reaches(in Side side, Vector2 fixture, float size, float range, Rect cell)
        {
            float dx = Mathf.Max(0f, Mathf.Max(cell.xMin - fixture.x, fixture.x - cell.xMax)), dz = Mathf.Max(0f, Mathf.Max(cell.yMin - fixture.y, fixture.y - cell.yMax));
            if (!(dx * dx + dz * dz < range * range)) return false;
            var n = new Vector2(-side.Along.y, side.Along.x);
            // (how far past the wall the fixture hangs; a point has the wall between itself and the fixture when it stands
            // on the wall's other side: the cell's corners on that side, and the wall itself where the cell crosses it)
            float past = Vector2.Dot(fixture - side.Centre, n);
            if (past == 0f) return false; // (on the wall's line: no point has the wall between itself and the fixture)
            float lo = float.MaxValue, hi = float.MinValue;
            int before = 0;
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector2((i & 1) == 0 ? cell.xMin : cell.xMax, (i & 2) == 0 ? cell.yMin : cell.yMax);
                float mine = Vector2.Dot(side.Centre - p, n);
                // (where the corner itself is along the wall: a point on the wall under the cell crosses the wall where it stands)
                float along = Vector2.Dot(p - side.Centre, side.Along);
                lo = Mathf.Min(lo, along);
                hi = Mathf.Max(hi, along);
                if (!(mine * past > 0f)) continue;
                before++;
                along = Vector2.Dot(p + (fixture - p) * (mine / (mine + past)) - side.Centre, side.Along);
                lo = Mathf.Min(lo, along);
                hi = Mathf.Max(hi, along);
            }
            if (before == 0) return false;
            float wide = side.Half + size + 0.01f;
            return lo <= wide && hi >= -wide;
        }

        /// <summary>An opening of this kind passes a lamp's light (a lift's doors and a painted-on wall do not; a crawl way is a straight hole through the wall behind a grille, <see cref="Grille"/>).</summary>
        public static bool Lets(EdgeType kind) => kind is EdgeType.Door or EdgeType.Open or EdgeType.Breach or EdgeType.Hole or EdgeType.InnerWindow or EdgeType.Squeeze or EdgeType.Vent;

        /// <summary>
        /// Every opening between two rooms, once from each room, sorted by the room lit (the kernel walks a room's run
        /// of them): doors, open passages, breaches, holes, crawl ways, windows without glass, and the railings of galleries. On a
        /// floor above its own a tall room is its void: a gallery's railing, or a window onto an atrium, has that room
        /// behind it.
        /// </summary>
        public static List<Side> Sides(HousePlan plan)
        {
            var sides = new List<Side>();
            void Both(int opening, int wall, PlanWall w, int roomA, int roomB, float at, float half)
            {
                if (roomA < 0 || roomB < 0 || roomA == roomB || half <= 0f) return;
                float floor = LevelLayout.FloorY(w.Floor);
                var side = new Side
                {
                    Opening = opening, Wall = wall, Centre = w.At(at), Along = w.Dir, Half = half,
                    Low = floor - 0.05f, High = floor + LevelMetrics.WallHeight + 0.05f,
                };
                side.Room = roomA;
                side.Behind = roomB;
                sides.Add(side);
                side.Room = roomB;
                side.Behind = roomA;
                sides.Add(side);
            }
            // The rooms on a wall's two sides at a place along it. A wall on a void's edge names a room on one side only:
            // on the other is the void of the room that stands open there.
            (int a, int b) Rooms(PlanWall w, float at)
            {
                int a = w.RoomA, b = w.RoomB;
                if ((a < 0) == (b < 0)) return (a, b);
                int known = a >= 0 ? a : b;
                var place = w.At(at);
                var across = new Vector2(-w.Dir.y, w.Dir.x) * (HousePlan.Res * 0.5f);
                int one = plan.SpaceAt(w.Floor, place + across), other = plan.SpaceAt(w.Floor, place - across);
                int beyond = one >= 0 && one != known ? one : other >= 0 && other != known ? other : -1;
                return a < 0 ? (beyond, b) : (a, beyond);
            }
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (!w.Railing || w.Length <= 0.01f) continue;
                var (a, b) = Rooms(w, w.Length / 2f);
                Both(-1, i, w, a, b, w.Length / 2f, w.Length / 2f);
            }
            for (int i = 0; i < plan.Openings.Count; i++)
            {
                var o = plan.Openings[i];
                if (o.Wall < 0 || o.Wall >= plan.Walls.Count || !Lets(o.Kind)) continue;
                var w = plan.Walls[o.Wall];
                if (w.Railing || w.Length <= 0.01f) continue; // (the railing is open already)
                var (a, b) = Rooms(w, o.At);
                Both(i, o.Wall, w, a, b, o.At, Mathf.Min(o.Width, w.Length) / 2f);
            }
            sides.Sort((a, b) => a.Room != b.Room ? a.Room.CompareTo(b.Room) : a.Wall != b.Wall ? a.Wall.CompareTo(b.Wall) : a.Opening.CompareTo(b.Opening));
            return sides;
        }

        /// <summary>
        /// A byte for each side so that no two sides of rooms of one colour share one (the shader finds a side by the
        /// pixel's room's colour and the byte the map holds): side after side the byte fewest sides have taken that its
        /// colour has not — so a house of up to 254 sides gives each its own, and a byte is shared only past that. A side
        /// whose room has no colour, or whose colour's bytes are all taken, gets 0 and gives no light.
        /// </summary>
        public static void Bytes(List<Side> sides, IReadOnlyDictionary<int, byte> colourOf)
        {
            var uses = new int[LastByte + 1];
            var taken = new HashSet<int>(); // (colour × 256 + byte)
            for (int i = 0; i < sides.Count; i++)
            {
                var s = sides[i];
                s.Byte = 0;
                if (colourOf.TryGetValue(s.Room, out byte colour) && colour != 0)
                {
                    int best = 0;
                    for (int b = FirstByte; b <= LastByte; b++)
                        if (!taken.Contains(colour * 256 + b) && (best == 0 || uses[b] < uses[best])) best = b;
                    if (best != 0)
                    {
                        s.Byte = (byte)best;
                        uses[best]++;
                        taken.Add(colour * 256 + best);
                    }
                }
                sides[i] = s;
            }
        }

        /// <summary>
        /// The straight way from <paramref name="from"/> to <paramref name="to"/> crosses the side's wall inside its
        /// opening (pure; LampBake.urtshader's Through is this, line for line): the two ends on either side of the wall's
        /// line, the crossing within half the width of the middle and between the heights.
        /// </summary>
        public static bool Passes(Vector3 from, Vector3 to, in Side s)
        {
            var d = new Vector2(to.x - from.x, to.z - from.z);
            var n = new Vector2(-s.Along.y, s.Along.x);
            float across = Vector2.Dot(d, n);
            if (Mathf.Abs(across) < 1e-5f) return false;
            float t = Vector2.Dot(s.Centre - new Vector2(from.x, from.z), n) / across;
            if (t <= 0f || t >= 1f) return false;
            var hit = new Vector2(from.x, from.z) + d * t;
            float y = from.y + (to.y - from.y) * t;
            return Mathf.Abs(Vector2.Dot(hit - s.Centre, s.Along)) <= s.Half && y >= s.Low && y <= s.High;
        }

        /// <summary>The plan's opening a door stands in (by its place on its floor, as <see cref="RoomSight.OpeningAt"/> finds it), −1: none there.</summary>
        public static int OpeningAt(HousePlan plan, Vector3 position)
        {
            int floor = LevelLayout.FloorOf(position.y + 0.3f);
            var p = new Vector2(position.x, position.z);
            int best = -1;
            float near = 0.45f * 0.45f;
            for (int i = 0; i < plan.Openings.Count; i++)
            {
                var o = plan.Openings[i];
                if (o.Wall < 0 || o.Wall >= plan.Walls.Count) continue;
                var w = plan.Walls[o.Wall];
                if (w.Floor != floor) continue;
                float d = (w.A + w.Dir * o.At - p).sqrMagnitude;
                if (d < near) { near = d; best = i; }
            }
            return best;
        }

        /// <summary>How the map keeps a point's light (a byte's worth: its square root over <see cref="Most"/>).</summary>
        public static float Encode(float light) => Mathf.Sqrt(Mathf.Clamp01(light / Most));

        /// <summary>
        /// The light a surface facing <paramref name="normal"/> takes of a point's three kept values (up, across x,
        /// across z; pure, the shader's rule): each by the normal's part along it — what a tilted surface gets of light
        /// that comes from one side —, in the kernel's units over <see cref="Most"/> (the table's entry carries the rest).
        /// </summary>
        public static float Light(Vector3 stored, Vector3 normal) =>
            Mathf.Max(normal.y, 0f) * stored.x * stored.x + Mathf.Abs(normal.x) * stored.y * stored.y + Mathf.Abs(normal.z) * stored.z * stored.z;

        /// <summary>
        /// The light at a place between the map's points (pure, the shader's rule): <paramref name="points"/> — the eight
        /// round it (x, then y, then z), each point's strongest opening, then the same eight points' next one —,
        /// <paramref name="t"/> how far the place is from the first towards the last along each axis. Each opening the
        /// points name counts by its own light there, times what it gives now (<paramref name="table"/>, by its byte):
        /// where a neighbour is lit most through another opening, or a shut one, nothing is cut at the cell's side.
        /// </summary>
        public static Vector3 Read(IReadOnlyList<(Vector3 light, byte opening)> points, Vector3 t, Vector3 normal, System.Func<int, Vector3> table)
        {
            var light = Vector3.zero;
            float Share(int i) => ((i & 1) != 0 ? t.x : 1f - t.x) * ((i & 2) != 0 ? t.y : 1f - t.y) * ((i & 4) != 0 ? t.z : 1f - t.z);
            for (int i = 0; i < 16; i++)
            {
                int opening = points[i].opening;
                if (opening == 0) continue;
                var sum = Vector3.zero;
                bool met = false;
                for (int j = 0; j < 16; j++)
                {
                    if (points[j].opening != opening) continue;
                    met |= j < i;
                    sum += points[j].light * Share(j);
                }
                if (!met) light += table(opening) * Light(sum, normal);
            }
            return light;
        }

        /// <summary>
        /// What a door lets through of the light behind it (pure): all of it with no door, by how far it stands open
        /// otherwise — glazed leaves let most of it through shut (<see cref="Glazed"/>).
        /// </summary>
        public static float Let(bool door, bool glazed, bool shut, float open) =>
            !door ? 1f : glazed ? Mathf.Lerp(Glazed, 1f, Mathf.Clamp01(open)) : shut ? 0f : Mathf.Clamp01(open);

        /// <summary>
        /// The table's entry of a side: the light of the room behind as it burns now — its fixtures' colour
        /// (<paramref name="colour"/>: their sum, linear), the brightest face's strength (<paramref name="strongest"/>:
        /// what a square metre of it sends, the unit the kernel counted in), how much brighter the drawn lamp is straight
        /// down than an even one (<paramref name="gain"/>) — times what the door lets by. Multiplied by
        /// <see cref="Light"/> it is what the surface gets, as a lamp's light is counted (colour × cosine over distance squared).
        /// </summary>
        public static Vector3 Entry(Vector3 colour, float strongest, float gain, float let)
        {
            float lum = 0.2126f * colour.x + 0.7152f * colour.y + 0.0722f * colour.z;
            return lum > 1e-6f && strongest > 0f ? colour * (strongest * gain * let * Most / lum) : Vector3.zero;
        }
    }
}
