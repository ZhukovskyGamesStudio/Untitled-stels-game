using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Floors and ceilings: the slabs between floors with their holes, the ducts' pieces, the grates, the roof.
    /// </summary>
    public sealed class SlabBuilder : SiteBuilder
    {
        public SlabBuilder(BuildSite site) : base(site) { }

        /// <summary>
        /// The slab under floor <paramref name="f"/> (the ground slab for floor 0): everywhere the floor has rooms or
        /// pockets, minus the holes of stairs arriving from below; atriums (voids) have none. Cells merge into rectangles.
        /// Where the floor below reaches further, its roof (a roof terrace's floor: <see cref="PlanTerrace"/>).
        /// </summary>
        internal void BuildSlab(int f)
        {
            var plan = Plan;
            var holes = new List<Rect>();
            foreach (var s in Layout.Stairs) if (s.Floor + 1 == f) holes.Add(StairHoles.HoleOf(s));
            // a lift's cab rides through every floor from the street's (a pit under it: its floor is the cab's; the basement's
            // shaft under the pit is sealed and floored)
            if (f >= Layout.Ground) foreach (var lift in Layout.Lifts) holes.Add(lift.Area);
            if (f == 0) // the shaft down to the basement, the exit hatch's well (3 x 3 cells each)
                holes.AddRange(Layout.ShaftHoles);
            if (Layout.SealedRoom >= 0 && Layout.Plan.Rooms[Layout.SealedRoom].Floor + 1 == f) holes.Add(Layout.SealedHole); // the hatch down into the conspiracy room
            var (boardOnly, deckOnly) = Slopes(f - 1);
            bool Slope(int x, int z) => boardOnly.Contains(new Vector2Int(x / 2, z / 2)) || deckOnly.Contains(new Vector2Int(x / 2, z / 2));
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
            var net = f >= 1 && f - 1 < Layout.Vents.Count ? Layout.Vents[f - 1] : null;
            bool Duct(int x, int z) => net != null && net.Hollow.Contains(new Vector2Int(x, z));
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => Solid(x, z) && !Duct(x, z) && !Slope(x, z)))
                SlabPiece(f == 0 ? "Floor" : "Slab", Art.FloorSlab, r, y, thick, f, true);
            if (f >= 1)
            {
                // a floor smaller than the one below: over the rest the roof of the floor below — a roof terrace's walked on
                // (the slab's, the navmesh bakes it), the rest the roof's
                bool Under(int x, int z)
                {
                    if (plan.KindAt(f, x, z) != CellKind.Outside || plan.KindAt(f - 1, x, z) is not (CellKind.Room or CellKind.Pocket or CellKind.Void)) return false;
                    var c = HousePlan.CellCenter(x, z);
                    foreach (var h in holes) if (h.Contains(c)) return false; // (a lift's shaft goes on up: never roofed under its cab)
                    return true;
                }
                foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => Under(x, z) && plan.IsTerrace(f, x, z)))
                    SlabPiece("Terrace", Art.FloorSlab, r, y, thick, f, false);
                foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => Under(x, z) && !plan.IsTerrace(f, x, z)))
                    SlabPiece("Roof", Art.Roof, r, y, thick, f, false);
            }
            if (net != null) DuctPieces(Art.FloorSlab, net, (x, z) => Solid(x, z) && Duct(x, z), f, LevelLayout.FloorY(f));
            SlopePieces(Art.FloorSlab, boardOnly, deckOnly, f, LevelLayout.FloorY(f));
        }

        /// <summary>
        /// The duct cells of storey <paramref name="v"/>'s void a slope between storeys runs through (<see cref="PlanRiser"/>,
        /// the open ones): where it leaves the void for the storey above (the room's ceiling board stays, nothing over it)
        /// and where it comes up from the storey below (the deck of the floor above stays, nothing under it).
        /// </summary>
        (HashSet<Vector2Int> boardOnly, HashSet<Vector2Int> deckOnly) Slopes(int v)
        {
            var board = new HashSet<Vector2Int>();
            var deck = new HashSet<Vector2Int>();
            for (int i = 0; v >= 0 && i < Plan.Risers.Count; i++)
            {
                var s = Plan.Risers[i];
                if (!VentPlan.Open(Layout, i)) continue;
                if (s.Floor == v) for (int k = 0; k < PlanRiser.Run; k++) board.Add(s.Slope(k));
                else if (s.Floor + 1 == v) for (int k = 0; k < PlanRiser.Run; k++) deck.Add(s.Slope(k));
            }
            return (board, deck);
        }

        /// <summary>Over a slope's cells: the ceiling board of the room under the lower void, the deck over the upper one.</summary>
        void SlopePieces(GameObject prefab, HashSet<Vector2Int> boardOnly, HashSet<Vector2Int> deckOnly, int floor, float top)
        {
            var plan = Plan;
            if (deckOnly.Count > 0)
                foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => deckOnly.Contains(new Vector2Int(x / 2, z / 2))))
                {
                    SlabPiece("Deck", prefab, r, top - LevelMetrics.DeckThickness / 2f, LevelMetrics.DeckThickness, floor, floor < Layout.Floors);
                    // (the slope comes up through the ceiling of the storey under it: no ceiling finish there — it closed the
                    // slope's top, user 2026-12-15)
                    Shell.CeilingHoles.Add(new CeilingHole { Floor = floor - 1, Area = new Rect(r.xMin * HousePlan.Res, r.yMin * HousePlan.Res, r.width * HousePlan.Res, r.height * HousePlan.Res) });
                }
            if (boardOnly.Count > 0)
                foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => boardOnly.Contains(new Vector2Int(x / 2, z / 2))))
                {
                    SlabPiece("CeilingBoard", Art.FloorSlab, r, top - LevelMetrics.SlabThickness + LevelMetrics.CeilingBoard / 2f, LevelMetrics.CeilingBoard, floor, false);
                    // (no floor over it, so no floor's ceiling finish under it: the room under the slope's foot showed bare board)
                    Shell.Boards.Add(new FloorRect { Min = new Vector2(r.xMin, r.yMin) * HousePlan.Res, Max = new Vector2(r.xMax, r.yMax) * HousePlan.Res, Y = top, Floor = floor });
                }
        }

        /// <summary>The sloped ducts between storeys (the open ones, <see cref="VentPlan.Open"/>).</summary>
        internal void BuildRisers()
        {
            if (Art.DuctRiser == null) return;
            for (int i = 0; i < Plan.Risers.Count; i++)
            {
                if (!VentPlan.Open(Layout, i)) continue;
                var s = Plan.Risers[i];
                Place(Art.DuctRiser, $"DuctRiser_{i}", s.Foot, Quaternion.LookRotation(new Vector3(s.Dir.x, 0f, s.Dir.y)));
            }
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
            var plan = Plan;
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, cell))
                SlabPiece("Deck", prefab, r, top - LevelMetrics.DeckThickness / 2f, LevelMetrics.DeckThickness, floor, floor < Layout.Floors);
            float ceiling = top - LevelMetrics.SlabThickness;
            bool Board(int x, int z) => cell(x, z) && !net.IsGrate(new Vector2Int(x / 2, z / 2));
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, Board))
                SlabPiece("CeilingBoard", Art.FloorSlab, r, ceiling + LevelMetrics.CeilingBoard / 2f, LevelMetrics.CeilingBoard, floor, false);
            foreach (var g in net.Grates)
                Shell.CeilingHoles.Add(new CeilingHole { Floor = floor - 1, Area = new Rect(g.Cell.x * VentPlan.Res, g.Cell.y * VentPlan.Res, VentPlan.Res, VentPlan.Res) });
        }

        /// <summary>The grates in the ceilings (the way into the ducts), every storey's.</summary>
        internal void BuildGrates()
        {
            if (Art.VentGrate == null) return;
            int index = 0;
            foreach (var net in Layout.Vents)
                foreach (var g in net.Grates)
                {
                    var go = Place(Art.VentGrate, $"VentGrate_{index}", g.Position, Quaternion.Euler(0f, VentPlan.LidYaw(g.Position, Layout.Doorways), 0f));
                    if (go.TryGetComponent<VentGrate>(out var grate)) grate.Setup(index, g.Room, g.Closed);
                    index++;
                }
        }

        /// <summary>The roof over the top floor (over its rooms, pockets and the top of atriums).</summary>
        internal void BuildRoof()
        {
            int top = Layout.Floors - 1;
            float y = LevelLayout.FloorY(top + 1) - LevelMetrics.SlabThickness / 2f;
            var net = top < Layout.Vents.Count ? Layout.Vents[top] : null;
            bool In(int x, int z) => x >= 0 && z >= 0 && x < Plan.NX && z < Plan.NZ && Plan.KindAt(top, x, z) != CellKind.Outside;
            bool Duct(int x, int z) => net != null && net.Hollow.Contains(new Vector2Int(x, z));
            var (boardOnly, deckOnly) = Slopes(top);
            bool Slope(int x, int z) => deckOnly.Contains(new Vector2Int(x / 2, z / 2)) || boardOnly.Contains(new Vector2Int(x / 2, z / 2));
            foreach (var r in LevelGeometry.Rectangles(Plan.NX, Plan.NZ, (x, z) => In(x, z) && !Duct(x, z) && !Slope(x, z)))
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
                Block(Art.Roof, "Roof", new Vector3((x0 + x1) / 2f, y, (z0 + z1) / 2f), new Vector3(x1 - x0, LevelMetrics.SlabThickness, z1 - z0));
            }
            if (net != null) DuctPieces(Art.Roof, net, (x, z) => In(x, z) && Duct(x, z), Layout.Floors, LevelLayout.FloorY(top + 1));
            SlopePieces(Art.Roof, boardOnly, deckOnly, Layout.Floors, LevelLayout.FloorY(top + 1));
        }

        /// <summary>Ground under the building (holes where the shafts go down) and the invisible fence round the yard.</summary>
        internal void BuildYard()
        {
            var l = Layout;
            float W = l.SizeX, H = l.SizeZ;
            float yard = CityPlan.Yard, far = 2f * CityPlan.Reach;
            // the ground outside is the street's level (a kerb under the house's floor); the pavements stand on it (BuildCity)
            // (with holes where the shafts go down — to the basement and from the exit hatch: pieces round them)
            // (over the apartment block's basement the street is a floor up, and the house's own footprint is cut out of it)
            float lift = l.GroundY, gy = CityPlan.RoadTop - 0.06f + lift;
            var ground = Rect.MinMaxRect(W / 2 - (W + far) / 2, H / 2 - (H + far) / 2, W / 2 + (W + far) / 2, H / 2 + (H + far) / 2);
            var holes = l.ShaftHoles;
            if (l.Ground > 0) holes.Add(new Rect(0f, 0f, W, H));
            foreach (var (a, b) in DecorGeometry.CutHoles(ground.min, ground.max, holes))
                Block(Art.OutsideGround, "OutsideGround", new Vector3((a.x + b.x) / 2f, gy, (a.y + b.y) / 2f), new Vector3(b.x - a.x, 0.1f, b.y - a.y));
            // the invisible wall round the yard; the street and the city beyond it are scenery (BuildCity)
            Block(Art.Fence, "Fence", new Vector3(W / 2, 4f + lift, -yard - 0.5f), new Vector3(W + 2f * yard + 2f, 8f, 1f));
            Block(Art.Fence, "Fence", new Vector3(W / 2, 4f + lift, H + yard + 0.5f), new Vector3(W + 2f * yard + 2f, 8f, 1f));
            Block(Art.Fence, "Fence", new Vector3(-yard - 0.5f, 4f + lift, H / 2), new Vector3(1f, 8f, H + 2f * yard + 2f));
            Block(Art.Fence, "Fence", new Vector3(W + yard + 0.5f, 4f + lift, H / 2), new Vector3(1f, 8f, H + 2f * yard + 2f));
        }
    }
}
