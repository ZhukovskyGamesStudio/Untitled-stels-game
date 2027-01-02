using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>What a raster cell of a floor is.</summary>
    public enum CellKind : byte
    {
        /// <summary>Outside the building (the gas, a courtyard).</summary>
        Outside,
        /// <summary>Floor of a room (<see cref="HousePlan.IdAt"/> = the room).</summary>
        Room,
        /// <summary>Sealed space behind a shaped wall (a cut or rounded corner): nobody gets in, nothing is placed.</summary>
        Pocket,
        /// <summary>No floor: the upper part of a room more than one storey high (an atrium) — id = that room.</summary>
        Void,
    }

    public enum RoomShape : byte { Rect, L, T, U, Cross, Corridor, Hall, Rotunda, Octagon }

    /// <summary>How a corner of a room is shaped.</summary>
    public enum CornerCut : byte { None, Chamfer, Round }

    /// <summary>A room of the plan: a region of raster cells on one floor, possibly several storeys high.</summary>
    public sealed class PlanRoom
    {
        public int Id { get; init; }
        public int Floor { get; init; }
        /// <summary>Storeys of height: 2 or 3 = an atrium (the floors above have a void over it).</summary>
        public int Levels { get; init; } = 1;
        public RoomType Type;
        public RoomShape Shape;
        /// <summary>The rectangles the room was made of (raster cells, before corners were shaped).</summary>
        public readonly List<RectInt> Rects = new();
        /// <summary>Walls that follow cut or rounded corners (world x/z, on this floor): built as they are.</summary>
        public readonly List<(Vector2 a, Vector2 b)> Shaped = new();
        /// <summary>Whose a hospital's treatment room or office is (<see cref="HospitalPosts.Assign"/>).</summary>
        internal RoomPost Post;
        public bool Dark, Flicker;
        /// <summary>Floor area in m² (cells that are this room's floor).</summary>
        public float Area;
        /// <summary>A free point near the middle of the room (world, at its floor's height).</summary>
        public Vector3 Center;
        /// <summary>Bounding box of the room in world x/z.</summary>
        public Rect Bounds;
        /// <summary>How many doorways from the lobby (privacy: loot and guards go deeper).</summary>
        public int Depth;
        /// <summary>The apartment block: the flat the room belongs to (−1: the landing, the stairs, any room of another house).</summary>
        public int Flat { get; init; } = -1;
        /// <summary>A building of blocks: the cluster the room belongs to on its floor (its rooms open off its hall), −1 none.</summary>
        public int Cluster { get; init; } = -1;
        /// <summary>The cluster's way in: its private hall or its anteroom (it opens onto the corridor).</summary>
        public bool ClusterDoor { get; init; }
        /// <summary>Its type is decided for a reason of its own (the exit hatch's wet room): rule enforcement and zoning leave it.</summary>
        internal bool Kept;
        /// <summary>A hospital: the department its part of the floor is (<see cref="HospitalUnit"/>; None elsewhere and in a corridor).</summary>
        public HospitalUnit Unit { get; init; }
        /// <summary>A hospital: the floor's landmark on its main corridor, open to it (<see cref="Level.Landmark"/>; None elsewhere).</summary>
        public Landmark Landmark { get; init; }
        /// <summary>A hospital laid out program first: the brief's department the room is in (a filler too), null elsewhere and for the corridors, the halls and the lobby.</summary>
        internal BriefDepartment Department { get; init; }
        /// <summary>The final house: what the room is for (None elsewhere, in its corridors and stair halls).</summary>
        internal FinalRole Role { get; init; }
        /// <summary>What the brief names the room for (<see cref="BriefClaim"/>; None in every other house): the level steps read it.</summary>
        public BriefClaim Claim { get; init; }
        /// <summary>The brief's dead room (<see cref="BriefRoom.Dead"/>): the renegades', if the house has them (<see cref="DangerZones"/>).</summary>
        internal bool BriefDead { get; init; }

        /// <summary>Another step's by the brief: a step looking for a room of its own (not by its claim, <paramref name="mine"/>) passes it by.</summary>
        internal bool ClaimedBut(BriefClaim mine) => Claim != BriefClaim.None && Claim != mine;
    }

    /// <summary>
    /// A straight piece of wall between two different things of one floor (two rooms, a room and the outside, a pocket…).
    /// Openings are cut into it (<see cref="HousePlan.Openings"/>).
    /// </summary>
    public sealed class PlanWall
    {
        public int Floor;
        public Vector2 A { get; init; }
        public Vector2 B { get; init; }
        /// <summary>Rooms on either side (−1 = none: outside, a pocket, a void).</summary>
        public int RoomA { get; init; } = -1;
        public int RoomB { get; init; } = -1;
        public bool Exterior { get; init; }
        /// <summary>Follows a cut or rounded corner (not on the raster grid).</summary>
        public bool Shaped { get; init; }
        /// <summary>Railing instead of a wall: the edge of a gallery over an atrium (see-through, waist high).</summary>
        public bool Railing { get; init; }
        /// <summary>Goes up to the slab above even where there is no slab (a room under a void continues up).</summary>
        public bool FullHeight;
        public float Length => (B - A).magnitude;
        public Vector2 Dir => (B - A).normalized;
        public Vector2 At(float t) => A + Dir * t;
        public bool Separates(int a, int b) => (RoomA == a && RoomB == b) || (RoomA == b && RoomB == a);
    }

    /// <summary>
    /// A sloped duct from storey <see cref="Floor"/>'s crawl void up to the next storey's (<see cref="RiserPlanner"/>): a
    /// straight run of <see cref="Run"/> duct cells (<see cref="VentPlan.Res"/> m) from the flat duct cell <see cref="Low"/>
    /// of the lower void in <see cref="Dir"/> to the flat duct cell <see cref="High"/> of the upper one. Its middle rises
    /// through a room of the upper storey, boxed in a sealed strip (pocket cells) along the room's wall.
    /// </summary>
    public struct PlanRiser
    {
        /// <summary>Duct cells of the slope (about 36°: a storey up over six metres).</summary>
        public const int Run = 6;
        /// <summary>
        /// The sealed strip across the slope, plan cells from the duct column's first (0, 1: the slope's own metre): one more
        /// each side for the walls round it (−1 … 2), or flush with the room's wall on one side (0 … 2, −1 … 1: rooms lie on
        /// whole metres, the duct grid too — that wall takes 0.15 m off the slope's metre).
        /// </summary>
        public int AcrossFrom { get; init; }
        public int AcrossTo { get; init; }

        /// <summary>The storey under the lower void.</summary>
        public int Floor { get; init; }
        /// <summary>The lower void's last flat duct cell before the slope.</summary>
        public Vector2Int Low { get; init; }
        /// <summary>Up the slope (a unit step of the duct grid).</summary>
        public Vector2Int Dir { get; init; }
        /// <summary>The upper void's first flat duct cell after the slope.</summary>
        public Vector2Int High => Low + Dir * (Run + 1);
        /// <summary>The slope's <paramref name="k"/>-th duct cell (0 … <see cref="Run"/> − 1).</summary>
        public Vector2Int Slope(int k) => Low + Dir * (k + 1);

        /// <summary>A duct cell of the slope?</summary>
        public bool OnSlope(Vector2Int c)
        {
            for (int k = 0; k < Run; k++) if (Slope(k) == c) return true;
            return false;
        }

        /// <summary>The foot of the slope (world): the middle of the lower void's floor where it starts to rise.</summary>
        public Vector3 Foot => new(((Low.x + 0.5f) + Dir.x * 0.5f) * VentPlan.Res, LevelLayout.FloorY(Floor) + LevelMetrics.WallHeight + LevelMetrics.CeilingBoard,
            ((Low.y + 0.5f) + Dir.y * 0.5f) * VentPlan.Res);
    }

    /// <summary>
    /// A balcony of the apartment block (floors above the ground, one above the other): a slab outside the facade in front of
    /// its door (an exterior <see cref="EdgeType.Door"/> opening), <see cref="Length"/> along the wall, <see cref="Depth"/> out.
    /// </summary>
    public struct PlanBalcony
    {
        public int Floor;
        /// <summary>Where its door is, on the wall's centre line (world x, z).</summary>
        public Vector2 Center { get; init; }
        /// <summary>Out of the house (unit, x/z).</summary>
        public Vector2 Out { get; init; }
        public float Length { get; init; }
        public float Depth { get; init; }

        /// <summary>The balcony's floor in the world (x, z): from the wall's outer face out.</summary>
        public Rect Area
        {
            get
            {
                var along = new Vector2(-Out.y, Out.x);
                var a = Center + Out * (LevelMetrics.WallThickness / 2f) - along * (Length / 2f);
                var b = Center + Out * (LevelMetrics.WallThickness / 2f + Depth) + along * (Length / 2f);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
        }
    }

    /// <summary>
    /// A roof terrace (a hospital's top floor past its rooms: <see cref="BuildingLevel"/>): the roof of the floor below to walk
    /// on, outside on its floor (the street's gas), a railing round its open edges.
    /// </summary>
    public struct PlanTerrace
    {
        public int Floor;
        public RectInt Cells;
    }

    /// <summary>
    /// A fire ladder up the facade from the street to a roof terrace: its rungs against the outer wall at <see cref="At"/>
    /// (on the wall's line, world x, z), climbed like the shaft's ladder (<see cref="Path"/>), a gap in the terrace's railing
    /// over it.
    /// </summary>
    public struct PlanFireLadder
    {
        /// <summary>The terrace's floor (the ladder's top).</summary>
        public int Floor;
        public Vector2 At { get; init; }
        /// <summary>Out of the house (unit, x/z).</summary>
        public Vector2Int Out { get; init; }

        /// <summary>The rungs from the wall's outer face, metres (the city's fire ladder: Tools/Blender/street.py).</summary>
        public const float Rungs = 0.33f;
        /// <summary>The gap in the railing over it, metres along the wall.</summary>
        public const float Gap = 1.6f;

        /// <summary>Along the wall (unit: the out turned left).</summary>
        public Vector2 Along => new(-Out.y, Out.x);

        /// <summary>Where a climber is held (x, z): out from the rungs by <see cref="LadderMath.ColumnToRungs"/>.</summary>
        public Vector2 Column => At + (Vector2)Out * (WallThickness / 2f + Rungs + LadderMath.ColumnToRungs);

        /// <summary>The top's "shaft": the open air over the ladder at the terrace's floor (its middle; half its side <see cref="Basement.ShaftHalf"/>).</summary>
        public Vector3 Shaft => new(Column.x, LevelLayout.FloorY(Floor), Column.y);

        /// <summary>The climb (as <see cref="Basement.ClimbPath"/>): the foot in the street, the ladder's bottom and top, a step onto the terrace.</summary>
        public Vector3[] Path()
        {
            var c = Column;
            var o = (Vector2)Out;
            var foot = c + o * 0.6f;
            var exit = At - o * 0.9f;
            float top = LevelLayout.FloorY(Floor);
            return new[] { new Vector3(foot.x, 0f, foot.y), new Vector3(c.x, 0.1f, c.y), new Vector3(c.x, top, c.y), new Vector3(exit.x, top + 0.05f, exit.y) };
        }
    }

    /// <summary>A doorway, an open passage, a vent or a slot cut into a wall.</summary>
    public struct PlanOpening
    {
        public int Wall { get; init; }
        public EdgeType Kind { get; init; }
        /// <summary>Distance from the wall's A to the middle of the opening, metres.</summary>
        public float At;
        /// <summary>Nominal width (the clear width is a wall thickness less); an open passage spans the whole wall.</summary>
        public float Width;
        /// <summary>A vent up under the ceiling (<see cref="LevelMetrics.HighVentSill"/>): reached by the crates stacked under it on both sides.</summary>
        public bool High;
        /// <summary>A hospital's street door: its main entrance, or the ambulances'.</summary>
        public StreetDoor Street { get; init; }
    }

    /// <summary>
    /// The openings of a plan in the order they were cut, and which of them are in each wall: whoever asks about a wall gets
    /// that wall's, not the house's (kept as they are put in: nothing is worked out by a reader, readers may be on any thread).
    /// </summary>
    public sealed class PlanOpenings : Collection<PlanOpening>
    {
        static readonly IReadOnlyList<int> s_None = new int[0];
        readonly List<PlanOpening> m_List;
        readonly List<List<int>> m_In = new();

        public PlanOpenings() : this(new List<PlanOpening>()) { }
        PlanOpenings(List<PlanOpening> list) : base(list) => m_List = list;

        /// <summary>The numbers of the openings in a wall, in the order they were cut.</summary>
        public IReadOnlyList<int> In(int wall) => wall >= 0 && wall < m_In.Count && m_In[wall] != null ? m_In[wall] : s_None;

        public void AddRange(IEnumerable<PlanOpening> openings)
        {
            foreach (var o in openings) Add(o);
        }

        public new List<PlanOpening>.Enumerator GetEnumerator() => m_List.GetEnumerator();

        void Note(int i)
        {
            int wall = m_List[i].Wall;
            while (m_In.Count <= wall) m_In.Add(null);
            (m_In[wall] ??= new List<int>()).Add(i);
        }

        void NoteAll()
        {
            m_In.Clear();
            for (int i = 0; i < m_List.Count; i++) Note(i);
        }

        protected override void InsertItem(int index, PlanOpening item)
        {
            base.InsertItem(index, item);
            if (index == m_List.Count - 1) Note(index); else NoteAll();
        }

        protected override void SetItem(int index, PlanOpening item)
        {
            bool same = m_List[index].Wall == item.Wall;
            base.SetItem(index, item);
            if (!same) NoteAll();
        }

        protected override void RemoveItem(int index)
        {
            base.RemoveItem(index);
            NoteAll();
        }

        protected override void ClearItems()
        {
            base.ClearItems();
            m_In.Clear();
        }
    }

    /// <summary>What a door onto the street is for: a hospital's main entrance and its emergency entrance have a canopy of their own (<see cref="EntrancePorch"/>).</summary>
    public enum StreetDoor { Plain, Main, Emergency }

    /// <summary>
    /// A lift: the well its cab rides in, cells, the same on every floor — the front of a sealed shaft (pocket cells) with its
    /// doorway (<see cref="EdgeType.Lift"/>) onto the landing on each floor.
    /// </summary>
    public sealed class PlanLift
    {
        public RectInt Well { get; init; }
        /// <summary>From the well onto the landing (a unit step of the raster).</summary>
        public Vector2Int Out { get; init; }
        /// <summary>A hospital's bed lift, not the visitors'.</summary>
        public bool Beds { get; init; }
        /// <summary>The well in the world (x, z).</summary>
        public Rect Area => new(Well.xMin * HousePlan.Res, Well.yMin * HousePlan.Res, Well.width * HousePlan.Res, Well.height * HousePlan.Res);
    }

    /// <summary>
    /// The floor plan of a house (pure data, identical on every peer for the same seed): a raster of 0.5 m cells per floor
    /// saying which room every spot belongs to, the rooms, the walls derived from the raster (straight, on the grid) and
    /// from shaped corners (diagonal, arcs), and the openings in them. The raster answers the quick questions
    /// (which room am I in, is this floor free, can I see there), the walls are what gets built.
    /// </summary>
    public sealed class HousePlan
    {
        public const float Res = 0.5f;

        public readonly int Floors, NX, NZ;
        readonly CellKind[] m_Kind;
        readonly int[] m_Id;
        public readonly List<PlanRoom> Rooms = new();
        public readonly List<PlanWall> Walls = new();
        public readonly PlanOpenings Openings = new();

        /// <summary>
        /// The street's floor: 0, or 1 over the apartment block's basement (a real block's technical underground, where its
        /// hatches come up). The floors below it are under the ground: no windows, no doors out, the street a floor up.
        /// </summary>
        public int Ground;

        /// <summary>Laid out program first (<see cref="BuildingLevel"/>): its rooms know their departments, its zones come from them.</summary>
        internal bool FromBrief;

        /// <summary>The first room the brief names for this, null none.</summary>
        internal PlanRoom Claimed(BriefClaim claim)
        {
            foreach (var r in Rooms) if (r.Claim == claim) return r;
            return null;
        }

        public HousePlan(int floors, int nx, int nz)
        {
            Floors = floors;
            NX = nx;
            NZ = nz;
            m_Kind = new CellKind[floors * nx * nz];
            m_Id = new int[floors * nx * nz];
            for (int i = 0; i < m_Id.Length; i++) m_Id[i] = -1;
        }

        public float SizeX => NX * Res;
        public float SizeZ => NZ * Res;

        int Index(int f, int x, int z) => (f * NZ + z) * NX + x;

        public bool InRange(int f, int x, int z) => f >= 0 && f < Floors && x >= 0 && z >= 0 && x < NX && z < NZ;

        public CellKind KindAt(int f, int x, int z) => InRange(f, x, z) ? m_Kind[Index(f, x, z)] : CellKind.Outside;
        public int IdAt(int f, int x, int z) => InRange(f, x, z) ? m_Id[Index(f, x, z)] : -1;

        public void Set(int f, int x, int z, CellKind kind, int id)
        {
            if (!InRange(f, x, z)) return;
            int i = Index(f, x, z);
            m_Kind[i] = kind;
            m_Id[i] = id;
        }

        public static Vector2Int CellOf(Vector2 p) => new(Mathf.FloorToInt(p.x / Res), Mathf.FloorToInt(p.y / Res));
        public static Vector2 CellCenter(int x, int z) => new((x + 0.5f) * Res, (z + 0.5f) * Res);

        /// <summary>The room whose floor is at <paramref name="p"/> (its floor from p.y), or null.</summary>
        public PlanRoom RoomAt(Vector3 p)
        {
            int f = Mathf.Clamp(LevelLayout.FloorOf(p.y), 0, Floors - 1);
            var c = CellOf(new Vector2(p.x, p.z));
            return KindAt(f, c.x, c.y) == CellKind.Room ? Rooms[IdAt(f, c.x, c.y)] : null;
        }

        /// <summary>The room a point of a floor belongs to, also over the room's void on a floor above (−1 = none).</summary>
        public int SpaceAt(int f, Vector2 p)
        {
            var c = CellOf(p);
            var k = KindAt(f, c.x, c.y);
            return k == CellKind.Room || k == CellKind.Void ? IdAt(f, c.x, c.y) : -1;
        }

        /// <summary>
        /// The lifts of the apartment block (one) and of the hospital (<see cref="LiftPlanner"/>), in the order their numbers go by
        /// (<see cref="LiftRules.Key"/>); at most <see cref="LiftRules.Most"/>.
        /// </summary>
        public readonly List<PlanLift> Lifts = new();
        /// <summary>The apartment block's balconies (floors above the ground).</summary>
        public readonly List<PlanBalcony> Balconies = new();
        /// <summary>The sloped ducts from a storey's void up to the next one's (<see cref="RiserPlanner"/>).</summary>
        public readonly List<PlanRiser> Risers = new();
        /// <summary>The roof terraces (a hospital's top floor) and the fire ladders up to them.</summary>
        public readonly List<PlanTerrace> Terraces = new();
        public readonly List<PlanFireLadder> FireLadders = new();

        /// <summary>A cell of a floor is a roof terrace's.</summary>
        public bool IsTerrace(int f, int x, int z)
        {
            foreach (var t in Terraces) if (t.Floor == f && t.Cells.Contains(new Vector2Int(x, z))) return true;
            return false;
        }

        public bool IsFloor(int f, Vector2 p)
        {
            var c = CellOf(p);
            return KindAt(f, c.x, c.y) == CellKind.Room;
        }

        /// <summary>Inside the building on the ground floor (rooms and pockets; not a courtyard).</summary>
        public bool IsInside(Vector2 p)
        {
            var c = CellOf(p);
            var k = KindAt(Ground, c.x, c.y);
            return k == CellKind.Room || k == CellKind.Pocket;
        }

        public IEnumerable<PlanRoom> RoomsOn(int floor)
        {
            foreach (var r in Rooms) if (r.Floor == floor) yield return r;
        }

        // ------------------------------------------------------------------ walls

        /// <summary>
        /// Walls from the raster: wherever two neighbouring cells differ (another room, outside, a pocket of another
        /// room, a void) a piece of wall runs along their border; equal neighbours along a line merge into one wall.
        /// A room and its own pocket get no grid wall (the shaped wall stands there); a room and the void of the room
        /// below get a railing where <paramref name="gallery"/> says so (the edge of a gallery), a wall otherwise.
        /// </summary>
        public void DeriveWalls(System.Func<int, int, int, bool> gallery = null)
        {
            Walls.Clear();
            for (int f = 0; f < Floors; f++)
            {
                // Lines x = k (between columns k-1 and k), running along z.
                for (int k = 0; k <= NX; k++)
                {
                    int start = -1;
                    (CellKind, int, CellKind, int) run = default;
                    for (int z = 0; z <= NZ; z++)
                    {
                        bool has = false;
                        (CellKind, int, CellKind, int) key = default;
                        if (z < NZ)
                        {
                            var a = (KindAt(f, k - 1, z), IdAt(f, k - 1, z));
                            var b = (KindAt(f, k, z), IdAt(f, k, z));
                            has = NeedsWall(a, b);
                            key = (a.Item1, a.Item2, b.Item1, b.Item2);
                        }
                        if (start >= 0 && (!has || !key.Equals(run)))
                        {
                            AddGridWall(f, new Vector2(k * Res, start * Res), new Vector2(k * Res, z * Res), run, gallery);
                            start = -1;
                        }
                        if (has && start < 0) { start = z; run = key; }
                    }
                }
                // Lines z = k, running along x.
                for (int k = 0; k <= NZ; k++)
                {
                    int start = -1;
                    (CellKind, int, CellKind, int) run = default;
                    for (int x = 0; x <= NX; x++)
                    {
                        bool has = false;
                        (CellKind, int, CellKind, int) key = default;
                        if (x < NX)
                        {
                            var a = (KindAt(f, x, k - 1), IdAt(f, x, k - 1));
                            var b = (KindAt(f, x, k), IdAt(f, x, k));
                            has = NeedsWall(a, b);
                            key = (a.Item1, a.Item2, b.Item1, b.Item2);
                        }
                        if (start >= 0 && (!has || !key.Equals(run)))
                        {
                            AddGridWall(f, new Vector2(start * Res, k * Res), new Vector2(x * Res, k * Res), run, gallery);
                            start = -1;
                        }
                        if (has && start < 0) { start = x; run = key; }
                    }
                }
            }
            foreach (var r in Rooms)
                for (int lv = 0; lv < r.Levels; lv++)
                    foreach (var (a, b) in ShapedWalls(r))
                        Walls.Add(new PlanWall { Floor = r.Floor + lv, A = a, B = b, RoomA = lv == 0 ? r.Id : -1, Shaped = true, FullHeight = lv + 1 < r.Levels });
            // A room more than one storey high: its walls go up to the slab (there is none over it).
            foreach (var w in Walls)
            {
                if (w.Railing) continue;
                if (Tall(w.RoomA, w.Floor) || Tall(w.RoomB, w.Floor)) w.FullHeight = true;
            }
        }

        /// <summary>
        /// The slanted and round walls of a room as they are built. Where an arc touches the straight side of the room's
        /// box its pieces run almost along the grid wall there, inside its thickness: such a piece is left out (the
        /// grid wall is that stretch of the room's wall) and its neighbours end on the grid wall's axis — no wall inside
        /// a wall, no panels and cornices laid twice.
        /// </summary>
        public static List<(Vector2 a, Vector2 b)> ShapedWalls(PlanRoom r)
        {
            const float near = 0.12f; // within the grid wall's half thickness (and a little)
            var list = new List<(Vector2, Vector2)>();
            var box = r.Bounds;
            var sides = new List<(bool, float)> { (true, box.xMin), (true, box.xMax), (false, box.yMin), (false, box.yMax) };
            foreach (var c in r.Rects)
            {
                sides.Add((true, c.xMin * Res)); sides.Add((true, c.xMax * Res));
                sides.Add((false, c.yMin * Res)); sides.Add((false, c.yMax * Res));
            }
            foreach (var (a, b) in r.Shaped)
            {
                Vector2 p = a, q = b;
                bool skip = false;
                // the sides of the room's box and of every rectangle it is made of: (is x, coordinate)
                foreach (var (isX, at) in sides)
                {
                    float da = Mathf.Abs((isX ? a.x : a.y) - at), db = Mathf.Abs((isX ? b.x : b.y) - at);
                    if (da < near && db < near) { skip = true; break; }
                    if (da < near) { if (isX) p.x = at; else p.y = at; }
                    if (db < near) { if (isX) q.x = at; else q.y = at; }
                }
                if (!skip && (q - p).sqrMagnitude > 0.01f) list.Add((p, q));
            }
            return list;
        }

        bool Tall(int room, int floor) => room >= 0 && Rooms[room].Floor == floor && Rooms[room].Levels > 1
                                           || room >= 0 && Rooms[room].Floor < floor && Rooms[room].Floor + Rooms[room].Levels - 1 > floor;

        static bool NeedsWall((CellKind kind, int id) a, (CellKind kind, int id) b)
        {
            if (a.kind == CellKind.Outside && b.kind == CellKind.Outside) return false;
            if (a.kind == b.kind && a.id == b.id) return false;
            // a room and its own pocket: the shaped wall stands there instead
            if (a.kind == CellKind.Pocket && b.kind == CellKind.Room && a.id == b.id) return false;
            if (b.kind == CellKind.Pocket && a.kind == CellKind.Room && a.id == b.id) return false;
            // two voids of different rooms side by side: open air between atriums would need a wall; keep it
            return true;
        }

        void AddGridWall(int f, Vector2 a, Vector2 b, (CellKind ka, int ia, CellKind kb, int ib) key, System.Func<int, int, int, bool> gallery)
        {
            int roomA = key.ka == CellKind.Room ? key.ia : -1, roomB = key.kb == CellKind.Room ? key.ib : -1;
            bool exterior = key.ka == CellKind.Outside || key.kb == CellKind.Outside;
            bool voidEdge = (key.ka == CellKind.Void) != (key.kb == CellKind.Void) && !exterior;
            int voidRoom = key.ka == CellKind.Void ? key.ia : key.kb == CellKind.Void ? key.ib : -1;
            int other = key.ka == CellKind.Void ? roomB : roomA;
            bool railing = voidEdge && other >= 0 && gallery != null && gallery(f, voidRoom, other);
            // the wall around a void that goes on up (a three-storey atrium) reaches the next floor
            bool tallVoid = voidRoom >= 0 && Rooms[voidRoom].Floor + Rooms[voidRoom].Levels - 1 > f;
            Walls.Add(new PlanWall { Floor = f, A = a, B = b, RoomA = roomA, RoomB = roomB, Exterior = exterior, Railing = railing, FullHeight = tallVoid && !railing });
        }

        /// <summary>Openings of a wall, sorted by position.</summary>
        public List<PlanOpening> OpeningsOf(int wall)
        {
            var list = new List<PlanOpening>();
            foreach (int i in Openings.In(wall)) list.Add(Openings[i]);
            list.Sort((p, q) => p.At.CompareTo(q.At));
            return list;
        }

        /// <summary>The same openings as their numbers in <see cref="Openings"/> (a doorway's number is its opening's).</summary>
        public List<int> OpeningIndicesOf(int wall)
        {
            var list = new List<int>(Openings.In(wall));
            list.Sort((p, q) => Openings[p].At.CompareTo(Openings[q].At));
            return list;
        }

        /// <summary>Can an opening of <paramref name="width"/> sit on a wall at <paramref name="at"/>: clear of its ends and other openings.</summary>
        public bool FreeOn(int wall, float at, float width, float margin = 0.45f)
        {
            var w = Walls[wall];
            if (w.Railing || w.Shaped) return false;
            if (at - width / 2f < margin || at + width / 2f > w.Length - margin) return false;
            foreach (int i in Openings.In(wall))
            {
                var o = Openings[i];
                if (o.Kind == EdgeType.Open) return false;
                if (Mathf.Abs(o.At - at) < (o.Width + width) / 2f + margin) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ sight

        /// <summary>
        /// The straight line between two points of a floor crosses no solid wall (doorways, vents, slots, open passages
        /// and railings let the view through) and never leaves the building.
        /// </summary>
        public bool CanSee(int f, Vector2 from, Vector2 to)
        {
            if (!InsideAt(f, from) || !InsideAt(f, to)) return false;
            for (int i = 0; i < Walls.Count; i++)
            {
                var w = Walls[i];
                if (w.Floor != f || w.Railing) continue;
                if (!Intersects(from, to, w.A, w.B, out float t)) continue;
                if (!ThroughOpening(i, t)) return false;
            }
            return true;
        }

        /// <summary>
        /// How far (0..1 of the segment) the view goes from <paramref name="from"/> towards <paramref name="to"/> before a
        /// solid wall; 1 = nothing in the way. <paramref name="walls"/> — the walls worth testing (null = every wall of the floor).
        /// </summary>
        public float SightShare(int f, Vector2 from, Vector2 to, List<int> walls = null)
        {
            float best = 1f;
            int count = walls?.Count ?? Walls.Count;
            float len = (to - from).magnitude;
            for (int k = 0; k < count; k++)
            {
                int i = walls != null ? walls[k] : k;
                var w = Walls[i];
                if (w.Floor != f || w.Railing) continue;
                if (!Intersects(from, to, w.A, w.B, out float along)) continue;
                if (ThroughOpening(i, along)) continue;
                // where along the ray: the crossing point projected on the ray
                var hit = w.A + w.Dir * along;
                float share = len > 1e-4f ? (hit - from).magnitude / len : 0f;
                if (share < best) best = share;
            }
            return best;
        }

        /// <summary>The walls of a floor that come within <paramref name="radius"/> of a point (for many rays from it).</summary>
        public void WallsNear(int f, Vector2 p, float radius, List<int> output)
        {
            output.Clear();
            for (int i = 0; i < Walls.Count; i++)
            {
                var w = Walls[i];
                if (w.Floor != f || w.Railing) continue;
                var min = Vector2.Min(w.A, w.B) - Vector2.one * radius;
                var max = Vector2.Max(w.A, w.B) + Vector2.one * radius;
                if (p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y) output.Add(i);
            }
        }

        /// <summary>A point of a floor is inside the building (a room or the void of an atrium).</summary>
        public bool IsInside(int f, Vector2 p) => InsideAt(f, p);

        bool InsideAt(int f, Vector2 p)
        {
            var c = CellOf(p);
            var k = KindAt(f, c.x, c.y);
            return k == CellKind.Room || k == CellKind.Void;
        }

        bool ThroughOpening(int wall, float t)
        {
            var own = Openings.In(wall);
            for (int i = 0; i < own.Count; i++) // (for every ray of a look that meets a wall)
            {
                var o = Openings[own[i]];
                if (o.Kind == EdgeType.Illusion) continue; // an illusion looks like a wall: nothing is seen through it
                if (o.Kind == EdgeType.Open) return true;
                if (Mathf.Abs(t - o.At) <= ClearWidth(o.Width) / 2f) return true;
            }
            return false;
        }

        /// <summary>Segment p0–p1 crosses segment a–b; <paramref name="along"/> = distance from a to the crossing.</summary>
        public static bool Intersects(Vector2 p0, Vector2 p1, Vector2 a, Vector2 b, out float along)
        {
            along = 0f;
            var r = p1 - p0;
            var s = b - a;
            float den = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(den) < 1e-6f) return false;
            var q = a - p0;
            float t = (q.x * s.y - q.y * s.x) / den;
            float u = (q.x * r.y - q.y * r.x) / den;
            if (t < 0f || t > 1f || u < 0f || u > 1f) return false;
            along = u * s.magnitude;
            return true;
        }
    }
}
