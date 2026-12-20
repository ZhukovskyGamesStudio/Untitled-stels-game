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
        /// <summary>A surface is asked this far off itself, along its normal: a wall's face answers for the room it looks into.</summary>
        public const float NormalOffset = 0.15f;

        public readonly int Floors, NX, NZ;
        readonly int[] m_Room;
        readonly uint[] m_Cells;
        readonly byte[] m_Windows; // bit 0: a window between rooms on the cell's +x side, bit 1: on its +z side

        public int Count => m_Room.Length;
        /// <summary>Every cell's bits, floor by floor, row by row along z.</summary>
        public uint[] Cells => m_Cells;
        int Index(int f, int x, int z) => (f * NZ + z) * NX + x;

        /// <summary>The room a cell's light belongs to (−1: outside, a sealed shaft).</summary>
        public int RoomAt(int f, int x, int z) => f < 0 || f >= Floors || x < 0 || z < 0 || x >= NX || z >= NZ ? -1 : m_Room[Index(f, x, z)];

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

        public LightGrid(HousePlan plan, IEnumerable<(int floor, Rect hole)> holes = null)
        {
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
                else if (o.Kind is EdgeType.Open or EdgeType.Breach) Unblock(w, o.At, Mathf.Min(LevelMetrics.ClearWidth(o.Width), w.Length) / 2f);
            }
        }

        /// <summary>Opens the cells' sides that lie on a grid wall within <paramref name="half"/> of a point of it.</summary>
        void Unblock(PlanWall w, float at, float half, bool window = false)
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
                else m_Cells[Index(w.Floor, x, z)] &= ~(alongZ ? BlockX : BlockZ);
            }
        }
    }
}
