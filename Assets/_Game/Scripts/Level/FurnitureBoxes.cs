using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The furniture as the rooms' solve takes it (<see cref="RoomRadiosity.Surfaces"/>): every solid part of a placed piece is
    /// met from straight above at a lattice of points; a cell those points mostly cover is a box as high as what is met there
    /// on the average, its colour what is seen from above. Main thread; kept between reads (a house is read a few times as it
    /// fills).
    /// </summary>
    public sealed class FurnitureBoxes
    {
        const int Side = RoomRadiosity.TopSamples, Per = Side * Side;

        readonly LightGrid m_Grid;
        readonly Vector3 m_Corner;    // (the plan's corner in the world)
        readonly float[] m_Heights;   // over the storey's floor; 0: nothing met — a cell's points in a row
        readonly float[] m_Lows;      // where the lowest part met there starts, over the floor; read only where something is met
        readonly int[] m_Owners;      // whose paint is met there: its place in m_Paints, from 1
        readonly List<Vector3> m_Paints = new();
        readonly List<int> m_Touched = new();

        /// <summary>A cell's box: its underside, its top (0: none) and its colour, as the last read has them (new arrays each read: the solve keeps them).</summary>
        public float[] Bottom { get; private set; }
        public float[] Top { get; private set; }
        public Vector3[] Albedo { get; private set; }

        public FurnitureBoxes(LightGrid grid, Vector3 corner = default)
        {
            m_Grid = grid;
            m_Corner = corner;
            m_Heights = new float[grid.Count * Per];
            m_Lows = new float[grid.Count * Per];
            m_Owners = new int[grid.Count * Per];
        }

        /// <summary>A new read: nothing met yet.</summary>
        public void Begin()
        {
            Array.Clear(m_Heights, 0, m_Heights.Length);
            Array.Clear(m_Owners, 0, m_Owners.Length);
            m_Paints.Clear();
            m_Touched.Clear();
            Bottom = new float[m_Grid.Count];
            Top = new float[m_Grid.Count];
            Albedo = new Vector3[m_Grid.Count];
        }

        /// <summary>One piece's solid parts; its colour is asked only if one of them is met.</summary>
        public void Meet(Collider[] parts, Func<Vector3> paintOf)
        {
            const float res = HousePlan.Res, step = res / Side;
            var grid = m_Grid;
            var down = new Ray(Vector3.zero, Vector3.down);
            int paint = 0;
            foreach (var col in parts)
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                var b = col.bounds;
                b.center -= m_Corner;
                int f = Mathf.Clamp(Mathf.FloorToInt((b.min.y + 0.1f) / LevelMetrics.FloorHeight), 0, grid.Floors - 1);
                float y0 = f * LevelMetrics.FloorHeight;
                if (b.max.y - y0 < 0.25f || b.min.y - y0 > grid.WallHeight * 0.8f) continue; // (low things on the floor, things on the ceiling; a desk's thin top counts)
                float from = b.max.y + 0.05f, reach = b.size.y + 0.1f, low = Mathf.Max(b.min.y - y0, 0f);
                int x1 = Mathf.Min(grid.NX * Side - 1, Mathf.FloorToInt(b.max.x / step - 0.5f)), z1 = Mathf.Min(grid.NZ * Side - 1, Mathf.FloorToInt(b.max.z / step - 0.5f));
                for (int sx = Mathf.Max(0, Mathf.CeilToInt(b.min.x / step - 0.5f)); sx <= x1; sx++)
                    for (int sz = Mathf.Max(0, Mathf.CeilToInt(b.min.z / step - 0.5f)); sz <= z1; sz++)
                    {
                        int x = sx / Side, z = sz / Side;
                        if (grid.RoomAt(f, x, z) < 0) continue;
                        down.origin = m_Corner + new Vector3((sx + 0.5f) * step, from, (sz + 0.5f) * step);
                        if (!col.Raycast(down, out var hit, reach)) continue;
                        int c = RoomRadiosity.CellIndex(grid, f, x, z), s = c * Per + (sz - z * Side) * Side + sx - x * Side;
                        // (top is only a mark here: the cell is met; its heights come in Settle, when every piece is in)
                        if (Top[c] == 0f) { Top[c] = 1f; m_Touched.Add(c); }
                        if (m_Heights[s] == 0f || low < m_Lows[s]) m_Lows[s] = low;
                        float h = Mathf.Max(hit.point.y - m_Corner.y - y0, 0.001f);
                        if (h <= m_Heights[s]) continue;
                        if (paint == 0) { m_Paints.Add(paintOf()); paint = m_Paints.Count; }
                        m_Heights[s] = h;
                        m_Owners[s] = paint;
                    }
            }
        }

        /// <summary>Every piece is in: the cells' boxes. Returns how many cells have one.</summary>
        public int Settle()
        {
            var grid = m_Grid;
            int furnished = 0;
            foreach (int c in m_Touched)
            {
                int f = c / (grid.NX * grid.NZ), z = c % (grid.NX * grid.NZ) / grid.NX, x = c % grid.NX;
                int walls = (grid.Opens(f, x, z, -1, 0) ? 0 : 1) | (grid.Opens(f, x, z, 1, 0) ? 0 : 2) | (grid.Opens(f, x, z, 0, -1) ? 0 : 4) | (grid.Opens(f, x, z, 0, 1) ? 0 : 8);
                float h = RoomRadiosity.TopOf(m_Heights, c * Per, walls);
                if (h <= 0f) { Top[c] = 0f; continue; } // (a corner of something: no box)
                Top[c] = f * LevelMetrics.FloorHeight + h;
                Bottom[c] = f * LevelMetrics.FloorHeight + RoomRadiosity.BottomOf(m_Heights, m_Lows, c * Per);
                var sum = Vector3.zero;
                int met = 0;
                for (int i = c * Per; i < (c + 1) * Per; i++)
                    if (m_Owners[i] > 0) { sum += m_Paints[m_Owners[i] - 1]; met++; }
                Albedo[c] = sum / met;
                furnished++;
            }
            return furnished;
        }
    }
}
