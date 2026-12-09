using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    // LevelBuilder: floors and ceilings — slabs with their holes, duct pieces, grates, the roof.
    public sealed partial class LevelBuilder
    {
        /// <summary>
        /// The slab under floor <paramref name="f"/> (the ground slab for floor 0): everywhere the floor has rooms or
        /// pockets, minus the holes of stairs arriving from below; atriums (voids) have none. Cells merge into rectangles.
        /// </summary>
        void BuildSlab(int f)
        {
            var plan = m_Plan;
            var holes = new List<Rect>();
            foreach (var s in m_Layout.Stairs) if (s.Floor + 1 == f) holes.Add(PlanGenerator.HoleOf(s));
            if (m_Layout.HasLift) holes.Add(m_Layout.LiftWell); // the lift's cab rides through every floor (a pit under the ground floor: its floor is the cab's)
            if (f == 0) // the shaft down to the basement, the exit hatch's well (3 x 3 cells each)
                holes.AddRange(m_Layout.ShaftHoles);
            bool Solid(int x, int z)
            {
                var k = plan.KindAt(f, x, z);
                if (k != CellKind.Room && k != CellKind.Pocket) return false;
                var c = HousePlan.CellCenter(x, z);
                foreach (var h in holes) if (h.Contains(c)) return false;
                return true;
            }
            float thick = f == 0 ? 0.2f : LevelMetrics.SlabThickness;
            float y = f == 0 ? -0.1f : LevelLayout.FloorY(f) - LevelMetrics.SlabThickness / 2f;
            // the ducts of the void under this floor run through it: a deck on top, a ceiling board under (a grate's hole in it)
            var net = f >= 1 && f - 1 < m_Layout.Vents.Count ? m_Layout.Vents[f - 1] : null;
            bool Duct(int x, int z) => net != null && net.Cells.Contains(new Vector2Int(x / 2, z / 2));
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => Solid(x, z) && !Duct(x, z)))
                SlabPiece(f == 0 ? "Floor" : "Slab", m_Art.FloorSlab, r, y, thick, f, true);
            if (net != null) DuctPieces(m_Art.FloorSlab, net, (x, z) => Solid(x, z) && Duct(x, z), f, LevelLayout.FloorY(f));
        }

        void SlabPiece(string name, GameObject prefab, RectInt r, float y, float thick, int floor, bool floorFinish)
        {
            float x0 = r.xMin * HousePlan.Res, x1 = r.xMax * HousePlan.Res, z0 = r.yMin * HousePlan.Res, z1 = r.yMax * HousePlan.Res;
            Block(prefab, name, new Vector3((x0 + x1) / 2f, y, (z0 + z1) / 2f), new Vector3(x1 - x0, thick, z1 - z0));
            if (floorFinish) Shell.Floors.Add(new FloorRect { Min = new Vector2(x0, z0), Max = new Vector2(x1, z1), Y = y + thick / 2f, Floor = floor });
        }

        /// <summary>
        /// Over the cells of a duct: the deck (the floor above, its top at <paramref name="top"/>) and the ceiling board of the
        /// room below — but where a grate is. Between them the duct's headroom (<see cref="LevelMetrics.VoidHeight"/>).
        /// </summary>
        void DuctPieces(GameObject prefab, VentNet net, System.Func<int, int, bool> cell, int floor, float top)
        {
            var plan = m_Plan;
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, cell))
                SlabPiece("Deck", prefab, r, top - LevelMetrics.DeckThickness / 2f, LevelMetrics.DeckThickness, floor, floor < m_Layout.Floors);
            float ceiling = top - LevelMetrics.SlabThickness;
            bool Board(int x, int z) => cell(x, z) && !net.IsGrate(new Vector2Int(x / 2, z / 2));
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, Board))
                SlabPiece("CeilingBoard", m_Art.FloorSlab, r, ceiling + LevelMetrics.CeilingBoard / 2f, LevelMetrics.CeilingBoard, floor, false);
            foreach (var g in net.Grates)
                Shell.CeilingHoles.Add(new CeilingHole { Floor = floor - 1, Area = new Rect(g.Cell.x * VentPlan.Res, g.Cell.y * VentPlan.Res, VentPlan.Res, VentPlan.Res) });
        }

        /// <summary>The grates in the ceilings (the way into the ducts), every storey's.</summary>
        void BuildGrates()
        {
            if (m_Art.VentGrate == null) return;
            int index = 0;
            foreach (var net in m_Layout.Vents)
                foreach (var g in net.Grates)
                {
                    var go = Place(m_Art.VentGrate, $"VentGrate_{index}", g.Position, Quaternion.Euler(0f, VentPlan.LidYaw(g.Position, m_Layout.Doorways), 0f));
                    if (go.TryGetComponent<VentGrate>(out var grate)) grate.Setup(index, g.Room, g.Closed);
                    index++;
                }
        }

        /// <summary>The roof over the top floor (over its rooms, pockets and the top of atriums).</summary>
        void BuildRoof()
        {
            int top = m_Layout.Floors - 1;
            float y = LevelLayout.FloorY(top + 1) - LevelMetrics.SlabThickness / 2f;
            var net = top < m_Layout.Vents.Count ? m_Layout.Vents[top] : null;
            bool In(int x, int z) => x >= 0 && z >= 0 && x < m_Plan.NX && z < m_Plan.NZ && m_Plan.KindAt(top, x, z) != CellKind.Outside;
            bool Duct(int x, int z) => net != null && net.Cells.Contains(new Vector2Int(x / 2, z / 2));
            foreach (var r in LevelGeometry.Rectangles(m_Plan.NX, m_Plan.NZ, (x, z) => In(x, z) && !Duct(x, z)))
            {
                // the eaves: 0.2 m over the facade, only on the sides where the building ends
                bool Edge(int x0c, int x1c, int z0c, int z1c)
                {
                    for (int x = x0c; x <= x1c; x++) for (int z = z0c; z <= z1c; z++) if (In(x, z)) return false;
                    return true;
                }
                float ex0 = Edge(r.xMin - 1, r.xMin - 1, r.yMin, r.yMax - 1) ? 0.2f : 0f, ex1 = Edge(r.xMax, r.xMax, r.yMin, r.yMax - 1) ? 0.2f : 0f;
                float ez0 = Edge(r.xMin, r.xMax - 1, r.yMin - 1, r.yMin - 1) ? 0.2f : 0f, ez1 = Edge(r.xMin, r.xMax - 1, r.yMax, r.yMax) ? 0.2f : 0f;
                float x0 = r.xMin * HousePlan.Res - ex0, x1 = r.xMax * HousePlan.Res + ex1, z0 = r.yMin * HousePlan.Res - ez0, z1 = r.yMax * HousePlan.Res + ez1;
                Block(m_Art.Roof, "Roof", new Vector3((x0 + x1) / 2f, y, (z0 + z1) / 2f), new Vector3(x1 - x0, LevelMetrics.SlabThickness, z1 - z0));
            }
            if (net != null) DuctPieces(m_Art.Roof, net, (x, z) => In(x, z) && Duct(x, z), m_Layout.Floors, LevelLayout.FloorY(top + 1));
        }
    }
}
