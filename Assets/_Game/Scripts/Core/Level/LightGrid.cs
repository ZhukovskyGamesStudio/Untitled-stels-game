using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The house as light sees it (pure): whose every cell of the plan's raster is, which of its sides are shut, where no
    /// slab lies over it. The rooms' solved light (<see cref="Stealth.Level"/>'s RoomRadiosity) is worked out over it, and the
    /// shader reads it (<see cref="Cells"/>, Art/Shaders/RoomGI.hlsl) to blend a surface's light only between cells with
    /// nothing standing between them: nothing crosses a wall.
    /// </summary>
    public sealed class LightGrid
    {
        /// <summary>A cell's bits: what stands on its +x and +z sides, no slab over it (RoomGI.hlsl reads them).</summary>
        public const uint BlockX = 1u << 31, BlockZ = 1u << 30, OpenUp = 1u << 29;
        /// <summary>More of a cell's bits: it is a room's (not the yard, not a sealed shaft); a slanted wall runs by it, so the raster's sides are not where its walls are.</summary>
        public const uint Inside = 1u << 28, Slanted = 1u << 27;
        /// <summary>And: the open air (a yard, a court, a terrace) — not a sealed shaft, which is nobody's either; the cell's room + 1 in the low bits (0: none).</summary>
        public const uint Outdoor = 1u << 26, RoomBits = 0xFFFu;
        /// <summary>And: the light in the sky falls nowhere in the cell nor beside it (<see cref="SkyRooms"/>).</summary>
        public const uint NoSky = 1u << 25;
        /// <summary>
        /// And: how high the open side at +x (five bits from <see cref="HeadXAt"/>) and at +z (from <see cref="HeadZAt"/>) is,
        /// in tenths of a metre — over that the wall goes on (0: open to the ceiling, as a house's passages are).
        /// </summary>
        public const int HeadXAt = 12, HeadZAt = 17;
        public const uint HeadBits = 31u;
        public const float HeadStep = 0.1f;
        /// <summary>
        /// A spot with no shadow map and a range up to this (metres) is shut in by the plan's walls (<see cref="WallBetween"/>,
        /// StealthWallBetween in the shader): the desk lamps, the equipment's working lights, a table lamp the budget left
        /// without shadows. Standing by a wall they lit the next room's floor and corner (play of 2026-12-22). A little
        /// over what such a lamp may reach (LightLeakTests: 3 m; the desk lamp's 3.2). The ceiling lamps are longer and are
        /// not asked: a doorway with a door is shut here, and theirs must shine through an open one. Point lights are not
        /// asked either (the glow at the player's eyes hangs behind the head — by a wall, in the next room's cell).
        /// </summary>
        public const float ShortLamp = 3.5f;
        /// <summary>The longest walk over the cells <see cref="WallBetween"/> makes (two ranges of cells along the longest lamp asked, and a spare: the bunker's, <see cref="CampLightPlan.LampRange"/>).</summary>
        public const int WalkSteps = 40;
        /// <summary>A lamp this near (in cells) to a shut side of its cell hangs in the wall itself (the exit sign over a door lights both rooms): nothing is said of it.</summary>
        public const float InWall = 0.12f;
        /// <summary>A surface is asked this far off itself, along its normal: a wall's face answers for the room it looks into.</summary>
        public const float NormalOffset = 0.15f;

        public readonly int Floors, NX, NZ;
        /// <summary>A room's height, floor to ceiling (metres).</summary>
        public readonly float WallHeight;
        readonly int[] m_Room;
        readonly uint[] m_Cells;
        readonly byte[] m_Windows; // bit 0: a window between rooms on the cell's +x side, bit 1: on its +z side

        public int Count => m_Room.Length;
        /// <summary>Every cell's bits, floor by floor, row by row along z.</summary>
        public uint[] Cells => m_Cells;
        int Index(int f, int x, int z) => (f * NZ + z) * NX + x;

        /// <summary>The room a cell's light belongs to (−1: outside, a sealed shaft).</summary>
        public int RoomAt(int f, int x, int z) => f < 0 || f >= Floors || x < 0 || z < 0 || x >= NX || z >= NZ ? -1 : m_Room[Index(f, x, z)];

        /// <summary>A cell's bits (0 off the plan).</summary>
        public uint CellAt(int f, int x, int z) => In(f, x, z) ? m_Cells[Index(f, x, z)] : 0u;

        /// <summary>The open air: off the plan, a yard, a court, a terrace.</summary>
        public bool Outside(int f, int x, int z) => !In(f, x, z) || (m_Cells[Index(f, x, z)] & Outdoor) != 0u;

        /// <summary>Tells every cell whether the light in the sky falls there (<see cref="SkyRooms.Lit"/>; null: nothing is known, it may anywhere).</summary>
        public void TellSky(bool[] lit)
        {
            for (int i = 0; i < m_Cells.Length; i++)
            {
                if (lit != null && m_Room[i] >= 0 && !lit[i]) m_Cells[i] |= NoSky;
                else m_Cells[i] &= ~NoSky;
            }
        }

        /// <summary>A window between rooms (no glass) stands in the wall on this side of the cell: light passes over its sill, nothing walks through.</summary>
        public bool Window(int f, int x, int z, int dx, int dz)
        {
            if (RoomAt(f, x, z) < 0 || RoomAt(f, x + dx, z + dz) < 0) return false;
            int lx = dx < 0 ? x - 1 : x, lz = dz < 0 ? z - 1 : z;
            return (m_Windows[Index(f, lx, lz)] & (dx != 0 ? 1 : 2)) != 0;
        }

        /// <summary>Nothing shut stands between a cell and its neighbour one step along x or z (an open passage, a breach, a railing).</summary>
        public bool Opens(int f, int x, int z, int dx, int dz)
        {
            if (RoomAt(f, x, z) < 0 || RoomAt(f, x + dx, z + dz) < 0) return false;
            int lx = dx < 0 ? x - 1 : x, lz = dz < 0 ? z - 1 : z;
            return (m_Cells[Index(f, lx, lz)] & (dx != 0 ? BlockX : BlockZ)) == 0;
        }

        /// <summary>How high the open side of a cell is: under its lintel, or the whole wall.</summary>
        public float HeadOf(int f, int x, int z, int dx, int dz)
        {
            int lx = dx < 0 ? x - 1 : x, lz = dz < 0 ? z - 1 : z;
            float head = In(f, lx, lz) ? Head(m_Cells[Index(f, lx, lz)], dx != 0) : 0f;
            return head > 0f ? head : WallHeight;
        }

        static float Head(uint cell, bool alongX) => ((cell >> (alongX ? HeadXAt : HeadZAt)) & HeadBits) * HeadStep;

        /// <summary><paramref name="head"/>: how high an open passage is (metres, up to 3.1; null, 0: to the ceiling). <paramref name="buried"/>: not a house but rooms under the ground (the bunker) — no sky there, and none of the house's room numbers in the cells.</summary>
        public LightGrid(HousePlan plan, IEnumerable<(int floor, Rect hole)> holes = null, float wallHeight = LevelMetrics.WallHeight, System.Func<PlanOpening, float> head = null, bool buried = false)
        {
            WallHeight = wallHeight;
            Floors = plan.Floors;
            NX = plan.NX;
            NZ = plan.NZ;
            m_Room = new int[Floors * NX * NZ];
            m_Cells = new uint[m_Room.Length];
            m_Windows = new byte[m_Room.Length];
            for (int f = 0; f < Floors; f++)
                for (int z = 0; z < NZ; z++)
                    for (int x = 0; x < NX; x++)
                        // a room's floor, the air of an atrium over it, the pocket behind its own slanted wall (the wall's
                        // face is asked a little off itself, and that may fall there)
                        m_Room[Index(f, x, z)] = plan.KindAt(f, x, z) == CellKind.Outside ? -1 : plan.IdAt(f, x, z);
            for (int f = 0; f < Floors; f++)
                for (int z = 0; z < NZ; z++)
                    for (int x = 0; x < NX; x++)
                    {
                        int i = Index(f, x, z), room = m_Room[i];
                        if (room < 0 || RoomAt(f, x + 1, z) != room) m_Cells[i] |= BlockX;
                        if (room < 0 || RoomAt(f, x, z + 1) != room) m_Cells[i] |= BlockZ;
                        if (plan.KindAt(f + 1, x, z) == CellKind.Void) m_Cells[i] |= OpenUp;
                        if (room >= 0) m_Cells[i] |= Inside | (room + 1 <= RoomBits ? (uint)(room + 1) : 0u);
                        else if (plan.KindAt(f, x, z) == CellKind.Outside) m_Cells[i] |= Outdoor;
                    }
            // by a slanted wall the raster's steps are not the wall: nothing is said of the cells along it
            foreach (var w in plan.Walls)
            {
                if (!w.Shaped || w.Floor < 0 || w.Floor >= Floors) continue;
                for (float t = 0f; t <= w.Length + 0.001f; t += HousePlan.Res / 2f)
                {
                    var at = w.At(Mathf.Min(t, w.Length));
                    int cx = Mathf.FloorToInt(at.x / HousePlan.Res), cz = Mathf.FloorToInt(at.y / HousePlan.Res);
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                            if (cx + dx >= 0 && cz + dz >= 0 && cx + dx < NX && cz + dz < NZ) m_Cells[Index(w.Floor, cx + dx, cz + dz)] |= Slanted;
                }
            }
            if (holes != null)
                foreach (var (floor, hole) in holes)
                {
                    if (floor < 0 || floor >= Floors) continue;
                    for (int z = Mathf.FloorToInt(hole.yMin / HousePlan.Res); z <= Mathf.FloorToInt((hole.yMax - 0.01f) / HousePlan.Res); z++)
                        for (int x = Mathf.FloorToInt(hole.xMin / HousePlan.Res); x <= Mathf.FloorToInt((hole.xMax - 0.01f) / HousePlan.Res); x++)
                            if (RoomAt(floor, x, z) >= 0) m_Cells[Index(floor, x, z)] |= OpenUp;
                }
            // what stands open in a wall: a passage without a door, a hole broken through, the railing of a gallery
            foreach (var w in plan.Walls)
                if (w.Railing && !w.Shaped) Unblock(w, w.Length / 2f, w.Length / 2f);
            foreach (var o in plan.Openings)
            {
                if (o.Wall < 0 || o.Wall >= plan.Walls.Count) continue;
                var w = plan.Walls[o.Wall];
                if (w.Shaped) continue;
                if (o.Kind == EdgeType.InnerWindow) Unblock(w, o.At, Mathf.Min(LevelMetrics.InnerWindowWidth, w.Length) / 2f, true);
                else if (o.Kind is EdgeType.Open or EdgeType.Breach) Unblock(w, o.At, Mathf.Min(LevelMetrics.ClearWidth(o.Width), w.Length) / 2f, head: head?.Invoke(o) ?? 0f);
            }
            if (buried)
                for (int i = 0; i < m_Cells.Length; i++) m_Cells[i] = (m_Cells[i] & ~(RoomBits | Outdoor)) | NoSky;
        }

        /// <summary>
        /// A wall or a slab of the plan stands between a surface's point and a lamp (pure; the shader's StealthWallBetween is
        /// this, line for line): the cells are walked from the point's — asked <see cref="NormalOffset"/> off the surface, so a
        /// wall's face is the room it looks into — to the lamp's, along the straight line on the plan, and a shut side on the
        /// way is a wall. Positions in the plan's metres (x, height over the ground floor's floor, z). Nothing is said — false
        /// — where either end is off the plan or outside the rooms, by a slanted wall, and of a lamp that hangs in a wall
        /// (<see cref="InWall"/>); a passage under a lintel lets by only what goes under it; a storey apart is shut unless no slab lies over the lower cell.
        /// </summary>
        public bool WallBetween(Vector3 point, Vector3 normal, Vector3 lamp)
        {
            var q = point + normal * NormalOffset;
            int f = Mathf.FloorToInt(q.y / LevelMetrics.FloorHeight), fl = Mathf.FloorToInt(lamp.y / LevelMetrics.FloorHeight);
            float ax = q.x / HousePlan.Res, az = q.z / HousePlan.Res, bx = lamp.x / HousePlan.Res, bz = lamp.z / HousePlan.Res;
            int cx = Mathf.FloorToInt(ax), cz = Mathf.FloorToInt(az), tx = Mathf.FloorToInt(bx), tz = Mathf.FloorToInt(bz);
            if (!In(f, cx, cz) || !In(fl, tx, tz)) return false;
            uint from = m_Cells[Index(f, cx, cz)], to = m_Cells[Index(fl, tx, tz)];
            if ((from & to & Inside) == 0u || ((from | to) & Slanted) != 0u) return false;
            float ux = bx - tx, uz = bz - tz;
            if ((ux < InWall && Shut(fl, tx - 1, tz, BlockX)) || (ux > 1f - InWall && Shut(fl, tx, tz, BlockX))
                || (uz < InWall && Shut(fl, tx, tz - 1, BlockZ)) || (uz > 1f - InWall && Shut(fl, tx, tz, BlockZ))) return false;
            // a storey apart: a slab between unless none lies over the lower cell (an atrium, a stairwell) — then the walls of the lamp's storey are walked
            if (f != fl)
            {
                if (Mathf.Abs(f - fl) > 1 || (m_Cells[Index(Mathf.Min(f, fl), cx, cz)] & OpenUp) == 0u) return true;
                f = fl;
            }
            int sx = bx >= ax ? 1 : -1, sz = bz >= az ? 1 : -1;
            float ix = 1f / Mathf.Max(Mathf.Abs(bx - ax), 1e-5f), iz = 1f / Mathf.Max(Mathf.Abs(bz - az), 1e-5f);
            float nx = (sx > 0 ? cx + 1 - ax : ax - cx) * ix, nz = (sz > 0 ? cz + 1 - az : az - cz) * iz;
            // (until the lamp's cell, or the line's end: a lamp on a cell's line or corner is reached before its cell is)
            for (int i = 0; i < WalkSteps && (cx != tx || cz != tz) && Mathf.Min(nx, nz) < 0.999f; i++)
            {
                bool alongX = nx < nz;
                int dx = alongX ? sx : 0, dz = alongX ? 0 : sz;
                if (!In(f, cx + dx, cz + dz)) return false;
                if ((m_Cells[Index(f, cx + dx, cz + dz)] & Slanted) != 0u) return false;
                uint side = m_Cells[Index(f, dx < 0 ? cx - 1 : cx, dz < 0 ? cz - 1 : cz)];
                if ((side & (alongX ? BlockX : BlockZ)) != 0u) return true;
                float head = Head(side, alongX);
                if (head > 0f && Mathf.Lerp(q.y, lamp.y, Mathf.Min(nx, nz)) - f * LevelMetrics.FloorHeight > head) return true;
                cx += dx;
                cz += dz;
                if (alongX) nx += ix; else nz += iz;
            }
            return false;
        }

        bool In(int f, int x, int z) => f >= 0 && f < Floors && x >= 0 && z >= 0 && x < NX && z < NZ;

        /// <summary>The +x or +z side of a cell is shut (off the plan: shut).</summary>
        bool Shut(int f, int x, int z, uint side) => !In(f, x, z) || (m_Cells[Index(f, x, z)] & side) != 0u;

        /// <summary>Opens the cells' sides that lie on a grid wall within <paramref name="half"/> of a point of it.</summary>
        void Unblock(PlanWall w, float at, float half, bool window = false, float head = 0f)
        {
            var mid = w.At(at);
            bool alongZ = Mathf.Abs(w.A.x - w.B.x) < 0.01f;
            int line = Mathf.RoundToInt((alongZ ? w.A.x : w.A.y) / HousePlan.Res);
            float centre = alongZ ? mid.y : mid.x;
            for (int k = Mathf.FloorToInt((centre - half) / HousePlan.Res); k <= Mathf.FloorToInt((centre + half) / HousePlan.Res); k++)
            {
                float c = (k + 0.5f) * HousePlan.Res;
                if (c < centre - half || c > centre + half) continue;
                int x = alongZ ? line - 1 : k, z = alongZ ? k : line - 1;
                if (RoomAt(w.Floor, x, z) < 0 || RoomAt(w.Floor, alongZ ? x + 1 : x, alongZ ? z : z + 1) < 0) continue;
                if (window) m_Windows[Index(w.Floor, x, z)] |= (byte)(alongZ ? 1 : 2);
                else
                {
                    m_Cells[Index(w.Floor, x, z)] &= ~(alongZ ? BlockX : BlockZ);
                    if (head > 0f) m_Cells[Index(w.Floor, x, z)] |= (uint)Mathf.Clamp(Mathf.RoundToInt(head / HeadStep), 1, (int)HeadBits) << (alongZ ? HeadXAt : HeadZAt);
                }
            }
        }
    }
}
