using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The bunker (<see cref="CampPlan"/>) as light sees it (pure, unit tested): its nine rooms on the half-metre cells the
    /// rooms' light is solved on, its partitions with their openings under lintels as they stand at a camp stage, and the
    /// car's bay past the blast gates as a tenth room — known only so that its lamps are shut out by the building's front.
    /// In the plan's own metres: x and z from the building's back right corner (<see cref="Corner"/>), y over its floor.
    /// </summary>
    public static class CampLightPlan
    {
        /// <summary>The bunker's rooms (<see cref="CampRoom"/>, by number); the bay's number comes after them.</summary>
        public const int Rooms = 9, Bay = Rooms;
        /// <summary>The blast gates' clear opening, and the washroom door's height (BunkerBuilder's colliders).</summary>
        public const float GateWidth = 3.45f, GateHeight = 3f, DoorHeight = 2.05f;
        /// <summary>
        /// Lights with no shadow map and a range up to this (metres) are shut in by the bunker's walls, a point light from
        /// <see cref="PointFrom"/> on (the glow at the player's eyes reaches 2.2 m and is not asked).
        /// </summary>
        public const float LampRange = 12f, PointFrom = 3f;

        /// <summary>The plan's corner in the hall's frame (hall-local, as <see cref="CampPlan.Inside"/>).</summary>
        public static Vector2 Corner => CampPlan.Inside.min;

        static int Cells(float metres) => Mathf.RoundToInt(metres / HousePlan.Res);

        /// <summary>The bunker's plan at a camp stage (the washroom's door is shut until its stage).</summary>
        public static HousePlan Make(CampPlan camp, int stage)
        {
            var inside = CampPlan.Inside;
            var bay = CampPlan.CarWays[0];
            var plan = new HousePlan(1, Cells(bay.xMax - inside.xMin), Cells(inside.height));
            void Fill(int id, Rect area)
            {
                for (int z = Cells(area.yMin - inside.yMin); z < Cells(area.yMax - inside.yMin); z++)
                    for (int x = Cells(area.xMin - inside.xMin); x < Cells(area.xMax - inside.xMin); x++) plan.Set(0, x, z, CellKind.Room, id);
                plan.Rooms.Add(new PlanRoom { Id = id, Area = area.width * area.height });
            }
            for (int r = 0; r < Rooms; r++) Fill(r, CampPlan.CellArea((CampRoom)r));
            Fill(Bay, bay);
            plan.DeriveWalls();
            foreach (var piece in camp.Pieces)
            {
                if (!piece.Shown(stage)) continue;
                bool gate = piece.Kind == CampPieceKind.BlastGate;
                float width = gate ? GateWidth : CampPlan.IsWall(piece.Kind) ? CampPlan.Passage(piece.Kind) : 0f;
                if (width <= 0f) continue;
                var at = InPlan(camp, piece.At);
                int wall = gate ? plan.Walls.FindIndex(w => w.Separates((int)CampRoom.Airlock, Bay)) : WallAt(plan, new Vector2(at.x, at.z));
                if (wall < 0) continue;
                var line = plan.Walls[wall];
                // (the gates are the one breach: Head)
                plan.Openings.Add(new PlanOpening
                {
                    Wall = wall, Kind = gate ? EdgeType.Breach : EdgeType.Open, Width = width + LevelMetrics.OpeningInset,
                    At = Vector2.Dot(new Vector2(at.x, at.z) - line.A, line.Dir),
                });
            }
            return plan;
        }

        /// <summary>That plan's cells for the solve and the shader: the bunker's height and lintels, no sky, no number of the house's rooms.</summary>
        public static LightGrid Grid(HousePlan plan) => new(plan, null, CampPlan.WallHeight, Head, buried: true);

        static float Head(PlanOpening o) =>
            o.Kind == EdgeType.Breach ? GateHeight : LevelMetrics.ClearWidth(o.Width) < CampPlan.OpeningWidth - 0.1f ? DoorHeight : CampPlan.OpeningHeight;

        /// <summary>A room's reflection probe in the plan's metres: its eye and the box its picture is laid on, the room's walls floor to ceiling (<see cref="RoomProbes.Past"/> over their lines).</summary>
        public static (Vector3 eye, Vector3 centre, Vector3 size) ProbeOf(CampRoom room)
        {
            var area = CampPlan.CellArea(room);
            var m = area.center - Corner;
            return (new Vector3(m.x, RoomProbes.EyeHeight, m.y), new Vector3(m.x, CampPlan.WallHeight / 2f, m.y),
                new Vector3(area.width + 2f * RoomProbes.Past, CampPlan.WallHeight, area.height + 2f * RoomProbes.Past));
        }

        /// <summary>A sewer-local point in the plan's metres.</summary>
        public static Vector3 InPlan(CampPlan camp, Vector3 sewerLocal) => sewerLocal - new Vector3(camp.HubX + Corner.x, 0f, Corner.y);

        /// <summary>The wall between two rooms a partition stands on (its middle at <paramref name="at"/>), −1 none.</summary>
        static int WallAt(HousePlan plan, Vector2 at) => plan.Walls.FindIndex(w =>
        {
            if (w.RoomA < 0 || w.RoomB < 0) return false;
            float along = Vector2.Dot(at - w.A, w.Dir);
            return along > 0f && along < w.Length && (w.At(along) - at).magnitude < HousePlan.Res * 0.5f;
        });

        /// <summary>The piece a patch of the bunker's walls belongs to (its place in <see cref="CampPlan.Pieces"/>; −1: none, or a hole): the partition or outer wall on whose line the point lies.</summary>
        public static int WallPiece(CampPlan camp, int stage, Vector3 inPlan)
        {
            for (int i = 0; i < camp.Pieces.Count; i++)
            {
                var piece = camp.Pieces[i];
                if (!(CampPlan.IsWall(piece.Kind) || piece.Kind is CampPieceKind.OuterWall or CampPieceKind.BlastGate) || !piece.Shown(stage)) continue;
                var local = Quaternion.Inverse(Quaternion.Euler(0f, piece.Yaw, 0f)) * (inPlan - InPlan(camp, piece.At));
                if (Mathf.Abs(local.z) < HousePlan.Res * 0.5f && Mathf.Abs(local.x) < SewerHall.Cell / 2f) return i;
            }
            return -1;
        }
    }
}
