using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Which rooms of a house an eye can see into (pure, unit tested; reads the plan only, so it may run off the main
    /// thread — one call at a time). A fan of rays on the eye's floor, as the team's map is revealed
    /// (<see cref="HousePlan.SightShare"/>): a ray stops at a solid wall and goes through doorways, vents, slots and open
    /// passages. A doorway whose door is shut stops it too (<see cref="Shut"/>); a shut door with a vision slot or a
    /// porthole only from farther than <see cref="SlotDistance"/> — up close one looks through it. An outer wall counts
    /// as a window: the ray crosses the yard and marks the room it enters across it. Stairs and atria show the storey
    /// above and below, from the middle of the room they arrive in; so do the floors right under and over the eye where the
    /// slab between has an opening (<see cref="Cut"/>; a whole slab shows nothing). Erring towards seeing: the furniture of a room not seen is not drawn (<see cref="RoomCulling"/>).
    /// </summary>
    public sealed class RoomSight
    {
        /// <summary>What stands in an opening (per plan opening): nothing or an open door; a shut door with glass to peep through; a shut blind door.</summary>
        public const byte Open = 0, ShutSlot = 1, Shut = 2;

        /// <summary>How far an eye sees along its floor, metres (a house is not longer).</summary>
        public const float Reach = 90f;
        /// <summary>How far it sees on the storey a stair or an atrium opens, from that room's middle.</summary>
        public const float StairReach = 30f;
        /// <summary>A shut door's slot or porthole shows the room behind it only this near, metres (farther it is a few pixels).</summary>
        public const float SlotDistance = 8f;
        /// <summary>The rooms behind the doorways this near the eye are seen whatever the rays make of them (a door beside the eye, at a glancing angle), metres.</summary>
        public const float NearDoor = 6f;
        /// <summary>The floors under and over the eye are seen this far around it, metres, when the slab between has an opening that near.</summary>
        public const float ThroughSlab = 6f;
        /// <summary>How deep into a wing across the yard a ray marks rooms (through its window).</summary>
        const float AcrossYard = 4f;
        /// <summary>Rays of a fan: 0.4° apart — half a metre at 70 m, less than a doorway seen square on.</summary>
        const int Rays = 900;
        const float Step = HousePlan.Res * 0.5f;
        /// <summary>
        /// The ground round the house is told apart in squares this big, metres (<see cref="YardSeen"/>): what of the yard a
        /// window shows — the facades on it, the wings across it — and how far past the plan's edge they are kept.
        /// </summary>
        public const float YardCell = 4f, YardMargin = 16f;

        struct Gap
        {
            /// <summary>The middle along the wall and half the clear width (a whole open wall: an endless half).</summary>
            public float At { get; init; }
            public float Half { get; init; }
            public int Opening { get; init; }
            public Vector2 Middle { get; init; }
        }

        readonly LevelLayout m_L;
        readonly HousePlan m_P;
        readonly List<int>[] m_Walls;
        readonly Vector2[] m_Dirs = new Vector2[Rays];
        readonly float[] m_Open = new float[Rays];
        /// <summary>How far each ray goes before a wall light does not pass (a shut door's glass lets it through, from any distance).</summary>
        readonly float[] m_Lit = new float[Rays];
        int[] m_Counted = System.Array.Empty<int>();
        readonly List<Gap>[] m_Gaps;
        readonly int[] m_DoorwayOpening;
        readonly int m_YardX, m_YardZ;
        bool[] m_Yard;
        bool m_SawYard;
        /// <summary>The openings of the slabs: the floor whose slab it is, its place (x, z), and the rooms right over and under it.</summary>
        readonly List<(int slab, Rect area)> m_Cuts = new();
        readonly HashSet<(int slab, int room)> m_CutRooms = new();
        /// <summary>The grates of the ducts, by the storey of their room: from under one the eye looks up into the slab, not through it.</summary>
        readonly List<(int floor, Vector2 at, int room)> m_Grates = new();

        /// <summary>Rooms of the plan (the length of the array <see cref="See"/> fills).</summary>
        public int Rooms => m_P.Rooms.Count;
        /// <summary>Squares of the yard (the length of the yard's array <see cref="See"/> fills).</summary>
        public int YardCells => m_YardX * m_YardZ;
        /// <summary>The last look saw out of the house (through a window or an outer doorway): the street and the city show.</summary>
        public bool YardSeen => m_SawYard;
        /// <summary>Openings of the plan (the length of the doors' array <see cref="See"/> takes).</summary>
        public int Openings => m_P.Openings.Count;

        /// <summary>What a shut door of this kind is to the eye (pure): glazed leaves hide nothing, a slot or a porthole only from afar.</summary>
        public static byte ShutState(DoorKind kind) => kind switch
        {
            DoorKind.Slide or DoorKind.WoodDouble => Open,
            DoorKind.Clinic or DoorKind.ClinicSwing or DoorKind.Steel or DoorKind.Entrance => ShutSlot,
            _ => Shut,
        };

        public RoomSight(LevelLayout l)
        {
            m_L = l;
            m_P = l.Plan;
            m_Walls = new List<int>[m_P.Floors];
            for (int f = 0; f < m_P.Floors; f++) m_Walls[f] = new List<int>();
            for (int i = 0; i < m_P.Walls.Count; i++)
            {
                var w = m_P.Walls[i];
                if (!w.Railing && w.Floor >= 0 && w.Floor < m_P.Floors) m_Walls[w.Floor].Add(i);
            }
            m_Gaps = new List<Gap>[m_P.Walls.Count];
            for (int i = 0; i < m_P.Openings.Count; i++)
            {
                var o = m_P.Openings[i];
                if (o.Kind == EdgeType.Illusion || o.Wall < 0 || o.Wall >= m_Gaps.Length) continue; // (an illusion looks like a wall)
                var w = m_P.Walls[o.Wall];
                (m_Gaps[o.Wall] ??= new List<Gap>()).Add(new Gap
                {
                    At = o.At, Half = o.Kind == EdgeType.Open ? float.PositiveInfinity : LevelMetrics.ClearWidth(o.Width) / 2f,
                    Opening = i, Middle = w.A + w.Dir * o.At,
                });
            }
            m_YardX = Mathf.CeilToInt((m_P.SizeX + 2f * YardMargin) / YardCell);
            m_YardZ = Mathf.CeilToInt((m_P.SizeZ + 2f * YardMargin) / YardCell);
            BuiltCuts();
            for (int f = 0; f < l.Vents.Count; f++)
                foreach (var g in l.Vents[f].Grates) m_Grates.Add((f, new Vector2(g.Position.x, g.Position.z), g.Room));
            m_DoorwayOpening = new int[l.Doorways.Count];
            for (int i = 0; i < m_DoorwayOpening.Length; i++) m_DoorwayOpening[i] = OpeningAt(l.Doorways[i].Position);
            for (int k = 0; k < Rays; k++)
            {
                float a = k * (2f * Mathf.PI / Rays);
                m_Dirs[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
        }

        /// <summary>
        /// The openings the house is built with in the slabs between its storeys (SlabBuilder): over the stairs, the lifts'
        /// wells, the hatch into the sealed room, the slopes of the ducts. (The shafts down from the ground floor lead to no
        /// storey of the plan: <see cref="ViewZones"/>; the grates open into the ducts, under a whole deck: <see cref="Under"/>.)
        /// </summary>
        void BuiltCuts()
        {
            foreach (var s in m_L.Stairs) Cut(s.Floor + 1, StairHoles.HoleOf(s));
            foreach (var lift in m_P.Lifts)
                for (int f = 1; f < m_P.Floors; f++) Cut(f, lift.Area);
            if (m_L.SealedRoom >= 0 && m_L.SealedRoom < m_P.Rooms.Count) Cut(m_P.Rooms[m_L.SealedRoom].Floor + 1, m_L.SealedHole);
            for (int i = 0; i < m_P.Risers.Count; i++)
            {
                if (!VentPlan.Open(m_L, i)) continue;
                var s = m_P.Risers[i];
                for (int k = 0; k < PlanRiser.Run; k++)
                {
                    var c = s.Slope(k);
                    var area = new Rect(c.x * VentPlan.Res, c.y * VentPlan.Res, VentPlan.Res, VentPlan.Res);
                    Cut(s.Floor + 1, area);
                    Cut(s.Floor + 2, area);
                }
            }
        }

        /// <summary>
        /// The slab of floor <paramref name="slab"/> has an opening at <paramref name="area"/> (x, z): the storeys it parts see
        /// each other there. Beside those the house is built with — a hole knocked in it since. Not while a look is under way.
        /// </summary>
        public void Cut(int slab, Rect area)
        {
            if (slab < 1 || slab >= m_P.Floors) return; // (the ground's slab and the roof part no storeys of the plan)
            m_Cuts.Add((slab, area));
            var c0 = HousePlan.CellOf(area.min - Vector2.one * HousePlan.Res);
            var c1 = HousePlan.CellOf(area.max + Vector2.one * HousePlan.Res);
            for (int f = slab - 1; f <= slab; f++)
                for (int z = c0.y; z <= c1.y; z++)
                    for (int x = c0.x; x <= c1.x; x++)
                        if (m_P.KindAt(f, x, z) == CellKind.Room) m_CutRooms.Add((slab, m_P.IdAt(f, x, z)));
        }

        /// <summary>Whether the straight way from <paramref name="a"/> to <paramref name="b"/> leaves the house on this storey.</summary>
        bool AcrossOutside(int floor, Vector2 a, Vector2 b)
        {
            int steps = Mathf.CeilToInt((b - a).magnitude / (HousePlan.Res / 2f));
            for (int i = 1; i < steps; i++)
            {
                var c = HousePlan.CellOf(Vector2.Lerp(a, b, i / (float)steps));
                if (m_P.KindAt(floor, c.x, c.y) == CellKind.Outside) return true;
            }
            return false;
        }

        /// <summary>Whether the slab of floor <paramref name="slab"/> has an opening within <see cref="ThroughSlab"/> of <paramref name="from"/>.</summary>
        bool CutNear(int slab, Vector2 from)
        {
            foreach (var (s, r) in m_Cuts)
            {
                if (s != slab) continue;
                var near = new Vector2(Mathf.Clamp(from.x, r.xMin, r.xMax), Mathf.Clamp(from.y, r.yMin, r.yMax));
                if ((near - from).sqrMagnitude <= ThroughSlab * ThroughSlab) return true;
            }
            return false;
        }

        /// <summary>The plan's opening a door stands in (by its place on its floor), −1: none there.</summary>
        public int OpeningAt(Vector3 position)
        {
            int floor = LevelLayout.FloorOf(position.y + 0.3f);
            var p = new Vector2(position.x, position.z);
            int best = -1;
            float near = 0.45f * 0.45f;
            for (int i = 0; i < m_P.Openings.Count; i++)
            {
                var o = m_P.Openings[i];
                if (o.Wall < 0 || o.Wall >= m_P.Walls.Count) continue;
                var w = m_P.Walls[o.Wall];
                if (w.Floor != floor) continue;
                float d = (w.A + w.Dir * o.At - p).sqrMagnitude;
                if (d < near) { near = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Marks the rooms seen from <paramref name="eye"/> (by plan id); <paramref name="doors"/>: what stands in each
        /// opening of the plan (<see cref="Open"/>, <see cref="ShutSlot"/>, <see cref="Shut"/>; null: every door open).
        /// False: the eye is not inside the house (in the yard, on the street) — from there everything shows.
        /// <paramref name="yard"/> (<see cref="YardCells"/> long, or null): the squares of the ground outside the rays
        /// crossed (<see cref="YardIndex"/>); <see cref="YardSeen"/> says whether there were any.
        /// </summary>
        public bool See(Vector3 eye, bool[] seen, byte[] doors = null, bool[] yard = null, float[] share = null)
        {
            System.Array.Clear(seen, 0, seen.Length);
            if (share != null) System.Array.Clear(share, 0, share.Length);
            if (yard != null) System.Array.Clear(yard, 0, yard.Length);
            m_Yard = yard;
            m_SawYard = false;
            int floor = Mathf.Clamp(LevelLayout.FloorOf(eye.y), 0, m_P.Floors - 1);
            var from = new Vector2(eye.x, eye.z);
            if (!m_P.IsInside(floor, from)) return false;
            Fan(floor, from, Reach, seen, doors, share: share);
            // the eye's own room, and the rooms behind the doorways right by the eye
            Mark(seen, m_P.SpaceAt(floor, from));
            if (share != null) { int own = m_P.SpaceAt(floor, from); if (own >= 0 && own < share.Length) share[own] = Mathf.Max(share[own], 1f); }
            for (int i = 0; i < m_DoorwayOpening.Length; i++) // (a wall broken since has a doorway more: a new sight comes with it)
            {
                var d = m_L.Doorways[i];
                if (d.Floor != floor || (new Vector2(d.Position.x, d.Position.z) - from).sqrMagnitude > NearDoor * NearDoor) continue;
                int o = m_DoorwayOpening[i];
                if (doors != null && o >= 0 && doors[o] == Shut) continue;
                Mark(seen, d.RoomA);
                Mark(seen, d.RoomB);
            }
            // a storey up and down: through the stairs seen…
            foreach (var s in m_L.Stairs)
            {
                if (s.Floor == floor && Is(seen, s.Room)) Storey(s.RoomAbove, floor + 1, seen, doors);
                else if (s.Floor + 1 == floor && Is(seen, s.RoomAbove)) Storey(s.Room, floor - 1, seen, doors);
            }
            // …and every storey of an atrium seen (its galleries look into it)
            for (int i = 0; i < m_P.Rooms.Count; i++)
            {
                var r = m_P.Rooms[i];
                if (r.Levels <= 1 || !seen[i]) continue;
                var middle = new Vector2(r.Center.x, r.Center.z);
                for (int f = r.Floor; f < r.Floor + r.Levels && f < m_P.Floors; f++)
                    if (f != floor) Fan(f, middle, StairReach, seen, doors);
            }
            // right under and over the eye: an opening in the slab shows the room there — that room only (last: a
            // room seen through a hole shows no stair or atrium of its own, or an atrium over a server room saw out of
            // the windows of two storeys). Only where there is one (2026-12-17: every slab counted as open, and the storeys
            // over and under the eye, behind solid floors, were a third to a half of a frame's draws): near an opening every
            // room round the eye, farther off those that have one themselves
            // An eye within a slab (crawling in a duct: the room under its grate is a storey down) has both storeys round it
            // shown, its own by height too — the duct runs on past their walls —, and out of a window, across the corner of a
            // yard, it looks into the other wing's storeys
            bool under = eye.y < LevelLayout.FloorY(floor), over = eye.y > LevelLayout.FloorY(floor) + LevelMetrics.WallHeight;
            bool below = under || CutNear(floor, from), above = over || CutNear(floor + 1, from);
            for (float x = -ThroughSlab; x <= ThroughSlab; x += 1f)
                for (float z = -ThroughSlab; z <= ThroughSlab; z += 1f)
                {
                    if (x * x + z * z > ThroughSlab * ThroughSlab) continue;
                    var c = HousePlan.CellOf(from + new Vector2(x, z));
                    for (int f = floor - 1; f <= floor + 1; f++)
                    {
                        if (m_P.KindAt(f, c.x, c.y) != CellKind.Room) continue;
                        int id = m_P.IdAt(f, c.x, c.y);
                        if (f == floor) { if (under || over) Mark(seen, id); }
                        else if ((f < floor ? below : above) || m_CutRooms.Contains((Mathf.Max(f, floor), id)) || (m_SawYard && AcrossOutside(floor, from, from + new Vector2(x, z)))) Mark(seen, id);
                    }
                }
            return true;
        }

        /// <summary>
        /// From outside the house (the yard, the street): the rooms seen through its outer walls (every outer wall a window,
        /// as from inside) — on every storey, a ray across the ground from the eye into the first wing it meets, as deep
        /// as a look through a window goes (<see cref="AcrossYard"/>). The rooms facing away and those deep inside are not
        /// (2026-12-01: from outside every room of the house was drawn — the frames there took twice as long). False:
        /// the eye is farther than the rays go — then everything shows.
        /// </summary>
        public bool SeeFromOutside(Vector3 eye, bool[] seen, byte[] doors = null)
        {
            var from = new Vector2(eye.x, eye.z);
            // (the rays reach the plan's farthest corner; the eye counts as near while the plan's nearest point is within Reach)
            float nx = Mathf.Clamp(from.x, 0f, m_P.SizeX), nz = Mathf.Clamp(from.y, 0f, m_P.SizeZ);
            if ((from - new Vector2(nx, nz)).magnitude > Reach) return false;
            float far = 0f;
            foreach (var corner in new[] { Vector2.zero, new Vector2(m_P.SizeX, 0f), new Vector2(0f, m_P.SizeZ), new Vector2(m_P.SizeX, m_P.SizeZ) })
                far = Mathf.Max(far, (from - corner).magnitude);
            // the eye's own storey: the look from inside, started out here — through an open outer doorway (the lobby's
            // glass front, a garage's vehicle door, a balcony's door) as deep as the open doors go, a shut one stops it
            int own = Mathf.Clamp(LevelLayout.FloorOf(eye.y), 0, m_P.Floors - 1);
            Fan(own, from, Reach, seen, doors, fromOutside: true);
            // every storey: through the near walls' windows, as deep as a look through a window goes
            const float step = HousePlan.Res;
            for (int f = 0; f < m_P.Floors; f++)
                for (int k = 0; k < Rays; k++)
                {
                    var dir = m_Dirs[k];
                    // (only the stretch of the ray over the plan's rectangle: most rays from the yard miss most of it)
                    if (!ClipToPlan(from, dir, far, out float enter, out float leave)) continue;
                    float inside = -1f;
                    for (float s = enter; s <= leave; s += step)
                    {
                        var c = HousePlan.CellOf(from + dir * s);
                        var kind = m_P.KindAt(f, c.x, c.y);
                        if (kind == CellKind.Outside) { if (inside >= 0f) break; continue; } // (out of the wing again)
                        if (kind != CellKind.Room && kind != CellKind.Void) { if (inside >= 0f) break; continue; } // (a pocket: a wall)
                        Mark(seen, m_P.IdAt(f, c.x, c.y));
                        if (inside < 0f) inside = s;
                        if (s - inside > AcrossYard) break;
                    }
                }
            return true;
        }

        /// <summary>Where a ray from <paramref name="from"/> enters and leaves the plan's rectangle (pure slab test); false: it misses.</summary>
        bool ClipToPlan(Vector2 from, Vector2 dir, float far, out float enter, out float leave)
        {
            enter = 0f;
            leave = far;
            for (int axis = 0; axis < 2; axis++)
            {
                float o = axis == 0 ? from.x : from.y, d = axis == 0 ? dir.x : dir.y, max = axis == 0 ? m_P.SizeX : m_P.SizeZ;
                if (Mathf.Abs(d) < 1e-6f) { if (o < 0f || o > max) return false; continue; }
                float t0 = (0f - o) / d, t1 = (max - o) / d;
                if (t0 > t1) (t0, t1) = (t1, t0);
                enter = Mathf.Max(enter, t0);
                leave = Mathf.Min(leave, t1);
                if (enter > leave) return false;
            }
            return true;
        }

        /// <summary>The storey a stair opens: the room it arrives in and what is seen from that room's middle.</summary>
        void Storey(int room, int floor, bool[] seen, byte[] doors)
        {
            if (room < 0 || room >= m_P.Rooms.Count) return;
            Mark(seen, room);
            var c = m_P.Rooms[room].Center;
            Fan(floor, new Vector2(c.x, c.z), StairReach, seen, doors);
        }

        /// <summary>The square of the yard a point lies in, −1: farther from the plan than <see cref="YardMargin"/>.</summary>
        public int YardIndex(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x + YardMargin) / YardCell), z = Mathf.FloorToInt((p.y + YardMargin) / YardCell);
            return x < 0 || z < 0 || x >= m_YardX || z >= m_YardZ ? -1 : z * m_YardX + x;
        }

        /// <summary>A ray crossed the ground outside here.</summary>
        void Yard(Vector2 p)
        {
            m_SawYard = true;
            if (m_Yard == null) return;
            int i = YardIndex(p);
            if (i >= 0) m_Yard[i] = true;
        }

        /// <summary>
        /// What a piece of the house's shell in <paramref name="bounds"/> (world) stands in or against: the rooms whose
        /// cells it covers or touches (half a metre round it, a third of a metre over and under — a wall stands between
        /// two rooms, a slab between two storeys) and the squares of the yard it touches (a facade, the ground round the
        /// house) — and, for what lies in a slab, the rooms under it whose grates show it (a duct's deck over a grate stands
        /// with the storey above: from the room one saw past it). False: it reaches farther out than the yard is told apart — it is drawn whatever is seen. Pure.
        /// </summary>
        public bool Under(Bounds bounds, List<int> rooms, List<int> yard)
        {
            rooms.Clear();
            yard.Clear();
            var min = bounds.min - new Vector3(0.5f, 0.3f, 0.5f);
            var max = bounds.max + new Vector3(0.5f, 0.3f, 0.5f);
            if (YardIndex(new Vector2(min.x, min.z)) < 0 || YardIndex(new Vector2(max.x, max.z)) < 0) return false;
            int f0 = Mathf.Clamp(LevelLayout.FloorOf(min.y), 0, m_P.Floors - 1), f1 = Mathf.Clamp(LevelLayout.FloorOf(max.y), 0, m_P.Floors - 1);
            var c0 = HousePlan.CellOf(new Vector2(min.x, min.z));
            var c1 = HousePlan.CellOf(new Vector2(max.x, max.z));
            var ids = new HashSet<int>();
            var squares = new HashSet<int>();
            for (int f = f0; f <= f1; f++)
                for (int z = c0.y; z <= c1.y; z++)
                    for (int x = c0.x; x <= c1.x; x++)
                    {
                        var kind = m_P.KindAt(f, x, z);
                        if (kind == CellKind.Room || kind == CellKind.Void)
                        {
                            int id = m_P.IdAt(f, x, z);
                            if (id >= 0) ids.Add(id);
                        }
                        else if (kind == CellKind.Outside)
                        {
                            int i = YardIndex(new Vector2((x + 0.5f) * HousePlan.Res, (z + 0.5f) * HousePlan.Res));
                            if (i >= 0) squares.Add(i);
                        }
                    }
            foreach (var (f, at, room) in m_Grates)
            {
                // (within the slab, not what only touches it: the walls that stand on it or end under it)
                if (room < 0 || bounds.max.y < LevelLayout.FloorY(f) + LevelMetrics.WallHeight + 0.05f || bounds.min.y > LevelLayout.FloorY(f + 1) - 0.05f) continue;
                if (at.x < bounds.min.x - ThroughSlab || at.x > bounds.max.x + ThroughSlab || at.y < bounds.min.z - ThroughSlab || at.y > bounds.max.z + ThroughSlab) continue;
                ids.Add(room);
            }
            rooms.AddRange(ids);
            yard.AddRange(squares);
            return rooms.Count > 0 || yard.Count > 0;
        }

        /// <summary>Counts the room once for ray <paramref name="k"/> of this fan (<see cref="m_Counted"/> holds the last ray that counted it).</summary>
        void Share(float[] share, int room, int k)
        {
            if (room < 0 || room >= share.Length || m_Counted[room] == k + 1) return;
            m_Counted[room] = k + 1;
            share[room] += 1f / Rays;
        }

        static void Mark(bool[] seen, int room)
        {
            if (room >= 0 && room < seen.Length) seen[room] = true;
        }

        static bool Is(bool[] seen, int room) => room >= 0 && room < seen.Length && seen[room];

        /// <summary>
        /// The share of the view each room takes (<see cref="See"/>'s <c>share</c>, 0…1): the part of the eye's fan of rays
        /// that crosses it, rays going on through a shut door's glass too (its light reaches the eye that way, though the
        /// room is not drawn from farther than <see cref="SlotDistance"/>); the eye's own room is 1. What the lamps' shadow
        /// budget is shared out by (<see cref="LightBudget.Rank"/>).
        /// </summary>
        void Fan(int f, Vector2 from, float reach, bool[] seen, byte[] doors, bool fromOutside = false, float[] share = null)
        {
            if (f < 0 || f >= m_P.Floors || (!fromOutside && !m_P.IsInside(f, from))) return;
            if (share != null)
            {
                if (m_Counted.Length != share.Length) m_Counted = new int[share.Length];
                else System.Array.Clear(m_Counted, 0, m_Counted.Length);
            }
            for (int k = 0; k < Rays; k++) m_Lit[k] = reach;
            // how far each ray goes before a solid wall: every wall against the rays that point at it only (a wall spans
            // a few of the nine hundred; all of them against every wall was 70 ms a look)
            for (int k = 0; k < Rays; k++) m_Open[k] = reach;
            const float perRay = Rays / (2f * Mathf.PI);
            foreach (int i in m_Walls[f])
            {
                var w = m_P.Walls[i];
                var a = w.A - from;
                var b = w.B - from;
                float cross = Mathf.Abs(a.x * b.y - a.y * b.x), length = Mathf.Max(1e-4f, (b - a).magnitude);
                if (cross / length > reach) continue; // (its line is farther than the rays go)
                int first = 0, count = Rays;
                // (the eye on the wall's own line, at a doorway: the angles say nothing — every ray)
                if (cross > 0.02f * length)
                {
                    float a0 = Mathf.Atan2(a.y, a.x), a1 = Mathf.Atan2(b.y, b.x);
                    float turn = Mathf.Repeat(a1 - a0 + Mathf.PI, 2f * Mathf.PI) - Mathf.PI; // the short way round from A to B
                    float start = turn >= 0f ? a0 : a1;
                    first = Mathf.FloorToInt(Mathf.Repeat(start, 2f * Mathf.PI) * perRay) - 1;
                    count = Mathf.CeilToInt(Mathf.Abs(turn) * perRay) + 3;
                }
                var gaps = m_Gaps[i];
                for (int n = 0; n < count; n++)
                {
                    int k = ((first + n) % Rays + Rays) % Rays;
                    if (!HousePlan.Intersects(from, from + m_Dirs[k] * reach, w.A, w.B, out float along)) continue;
                    bool through = false, glass = false;
                    if (gaps != null)
                        foreach (var g in gaps)
                        {
                            if (Mathf.Abs(along - g.At) > g.Half) continue;
                            byte door = doors != null ? doors[g.Opening] : Open;
                            through |= door == Open || (door == ShutSlot && (g.Middle - from).sqrMagnitude <= SlotDistance * SlotDistance);
                            glass |= door == ShutSlot;
                        }
                    if (through) continue;
                    float hit = (w.A + w.Dir * along - from).magnitude;
                    if (hit < m_Open[k]) m_Open[k] = hit;
                    if (!glass && hit < m_Lit[k]) m_Lit[k] = hit;
                }
            }
            for (int k = 0; k < Rays; k++)
            {
                var dir = m_Dirs[k];
                float open = m_Open[k];
                bool outside = false;
                float s = 0f;
                // the open stretch: every room (and atrium void) the ray passes over
                for (; s <= open; s += Step)
                {
                    var at = from + dir * s;
                    var c = HousePlan.CellOf(at);
                    var kind = m_P.KindAt(f, c.x, c.y);
                    outside = kind == CellKind.Outside;
                    if (kind == CellKind.Room || kind == CellKind.Void)
                    {
                        int id = m_P.IdAt(f, c.x, c.y);
                        Mark(seen, id);
                        if (share != null) Share(share, id, k);
                    }
                    else if (outside) Yard(at); // (out through an open outer doorway)
                }
                // on through a shut glazed door's glass: its light, not its room (the share only)
                if (share != null)
                    for (float t = s; t <= m_Lit[k]; t += Step)
                    {
                        var c = HousePlan.CellOf(from + dir * t);
                        var kind = m_P.KindAt(f, c.x, c.y);
                        if (kind == CellKind.Room || kind == CellKind.Void) Share(share, m_P.IdAt(f, c.x, c.y), k);
                    }
                // past the wall that stopped it: an outer wall is a window — across the yard, into the wing beyond
                float inside = -1f;
                for (; s <= reach; s += Step)
                {
                    var at = from + dir * s;
                    var c = HousePlan.CellOf(at);
                    var kind = m_P.KindAt(f, c.x, c.y);
                    if (kind == CellKind.Outside)
                    {
                        if (inside >= 0f) break; // (out of that wing again)
                        outside = true;
                        Yard(at);
                        continue;
                    }
                    if (kind != CellKind.Room && kind != CellKind.Void) break;
                    if (!outside) break; // an inner wall: nothing is seen through it
                    Mark(seen, m_P.IdAt(f, c.x, c.y));
                    if (inside < 0f) inside = s;
                    if (s - inside > AcrossYard) break;
                }
            }
        }
    }
}
