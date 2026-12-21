using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's building (<see cref="BuildingPlan"/>, the program-first generator's stage 3) turned into the level's plan
    /// (Docs/ProgramFirstGenerator.md, stage 4): one plan cell for one, each floor's spaces as rooms (the corridors of a
    /// floor one room, the stair cores halls, a lift's place its sealed well, a niche sealed, the court a room open to the
    /// roof), the staircases in the halls from floor to floor (two places a core, used in turn: <see cref="Square"/>), the vent risers (<see cref="RiserPlanner"/>), the
    /// walls, then the doorways: every room one onto the corridor (open for the lobby, the landmarks, the nurse stations and
    /// the stair halls), the lifts', the court's into a room beside it, the street doors where the building has them.
    /// The top floor's terraces are open roof here (none of it is built yet: no parapet, the far stairs stop below it).
    /// </summary>
    internal static class BuildingLevel
    {
        /// <summary>The well a lift's cab rides in, plan cells deep from the corridor (the hospital's other lifts: <see cref="LiftPlanner"/>).</summary>
        const int WellDeep = 5;

        /// <summary>The plan of the hospital of this brief, its building laid out by <see cref="HospitalBuilding"/>.</summary>
        internal static PlanGenerator.Output Generate(int seed, HouseBrief brief, BuildingSettings b)
        {
            var bp = HospitalBuilding.Plan(brief);
            int floors = brief.Floors;
            var c = new PlanContext { Seed = seed, Floors = floors, B = b };
            int nx = bp.NX + bp.NX % 2, nz = bp.NZ + bp.NZ % 2; // (whole metres: the ducts' grid is a metre a cell)
            var plan = c.Plan = new HousePlan(floors, nx, nz) { Ground = 0 };
            c.Footprint = new bool[nx, nz];
            var o = new PlanGenerator.Output { Plan = plan, Mass = bp.Mass, Scheme = "wings", Lobby = -1 };
            foreach (var w in bp.Wings)
            {
                var r = w.Bounds;
                o.Wings.Add(new RectInt(r.x / 2, r.y / 2, r.width / 2, r.height / 2));
                c.Wings.Add(r);
                foreach (var p in r.allPositionsWithin) c.Footprint[p.x, p.y] = true;
            }

            // the rooms, floor by floor
            var corridors = new int[floors];
            var halls = new List<(int floor, RectInt rect, int room, WingSpace space)>(); // (in the plan's order: the same on every peer)
            int court = -1;
            for (int f = 0; f < floors; f++)
            {
                corridors[f] = -1;
                foreach (var s in bp.Floor(f))
                {
                    switch (s.Kind)
                    {
                        case WingSpaceKind.Spare:
                            Seal(plan, f, s.Rect);
                            break;
                        case WingSpaceKind.Terrace:
                            break; // (the roof of the floor below: outside the top floor)
                        case WingSpaceKind.Lift:
                            Seal(plan, f, s.Rect);
                            if (f == 0)
                            {
                                var lift = Lift(bp, s);
                                plan.Lifts.Add(lift);
                                c.LiftCores.Add(new LiftCore { Landing = lift.Well, Shafts = s.Rect, Out = lift.Out, Beds = lift.Beds }); // (the risers keep off it)
                            }
                            break;
                        case WingSpaceKind.Stairs:
                            if (f == floors - 1 && Roofed(bp, s) == false) break; // (a wing's far stairs under its terrace stop below it)
                            halls.Add((f, s.Rect, Add(plan, f, s.Rect, RoomType.Hall, RoomShape.Hall, HospitalUnit.None, Landmark.None), s));
                            break;
                        case WingSpaceKind.Corridor:
                            if (corridors[f] < 0) corridors[f] = Add(plan, f, s.Rect, RoomType.Corridor, RoomShape.Corridor, HospitalUnit.None, Landmark.None);
                            else Grow(plan, plan.Rooms[corridors[f]], s.Rect);
                            break;
                        case WingSpaceKind.Lobby:
                            o.Lobby = Add(plan, f, s.Rect, RoomType.Lobby, RoomShape.Rect, HospitalUnit.None, Landmark.None);
                            break;
                        case WingSpaceKind.Court:
                            court = Add(plan, f, s.Rect, RoomType.Lounge, RoomShape.Rect, s.Department.Unit, Landmark.Court, floors);
                            c.CourtRooms.Add(court);
                            break;
                        default: // a room of the brief or a filler
                            Add(plan, f, s.Rect, s.Room.Type, RoomShape.Rect, s.Department.Unit, s.Room.Landmark);
                            break;
                    }
                }
            }
            foreach (var r in plan.Rooms) RoomShaper.Summarize(plan, r);

            // the staircases: in every hall that has one over it, floor by floor in turn at its two places (Square)
            var stairZones = new List<(int floor, Rect area)>();
            foreach (var (f, rect, room, space) in halls)
            {
                int above = halls.FindIndex(h => h.floor == f + 1 && h.rect == rect);
                if (above < 0) continue;
                var (square, origin, corner, flip) = Square(bp, space, f);
                c.Halls.Add((f, square, corner));
                c.StairRooms.Add(room);
                c.StairRooms.Add(halls[above].room);
                var stair = new Stair { Floor = f, Origin = origin, Corner = corner, Flip = flip, Room = room, RoomAbove = halls[above].room };
                o.Stairs.Add(stair);
                stairZones.Add((f, StairHoles.StairArea(stair, 1.4f)));
                stairZones.Add((f + 1, StairHoles.StairArea(stair, 1.4f)));
            }
            o.Stairs.Sort((a, x) => a.Floor != x.Floor ? a.Floor.CompareTo(x.Floor) : a.Room.CompareTo(x.Room));
            foreach (var r in plan.Rooms)
                foreach (var (floor, zone) in stairZones)
                    if (floor == r.Floor && zone.Contains(new Vector2(r.Center.x, r.Center.z))) { RoomShaper.Summarize(plan, r, stairZones); break; }

            RiserPlanner.Reserve(c); // (the sloped ducts between storeys: their sealed strips before the walls)
            plan.DeriveWalls();

            // the doorways
            foreach (var r in plan.Rooms)
            {
                if (r.Type == RoomType.Corridor) continue;
                if (r.Id == court) { Doorway(plan, r.Id, Beside(plan, r, bp), EdgeType.Door, stairZones); continue; }
                int corridor = corridors[r.Floor];
                bool open = r.Type is RoomType.Lobby or RoomType.Hall or RoomType.NurseStation || r.Landmark is Landmark.Cafe or Landmark.WaitingHall;
                Doorway(plan, r.Id, corridor, open ? EdgeType.Open : EdgeType.Door, stairZones);
            }
            LiftPlanner.Doorways(c);
            foreach (var d in bp.Doors) StreetDoorway(plan, d, stairZones);

            OpeningPlanner.Depths(plan, o);
            o.Unreached = OpeningPlanner.Unreached(plan, o).Count;
            return o;
        }

        /// <summary>A new room of these cells (several storeys high: the floors above have a void over it).</summary>
        static int Add(HousePlan plan, int f, RectInt rect, RoomType type, RoomShape shape, HospitalUnit unit, Landmark landmark, int levels = 1)
        {
            var room = new PlanRoom { Id = plan.Rooms.Count, Floor = f, Type = type, Shape = shape, Unit = unit, Landmark = landmark, Levels = levels };
            plan.Rooms.Add(room);
            Grow(plan, room, rect);
            return room.Id;
        }

        static void Grow(HousePlan plan, PlanRoom room, RectInt rect)
        {
            room.Rects.Add(rect);
            for (int lv = 0; lv < room.Levels; lv++)
                foreach (var p in rect.allPositionsWithin) plan.Set(room.Floor + lv, p.x, p.y, lv == 0 ? CellKind.Room : CellKind.Void, room.Id);
        }

        /// <summary>Cells nobody enters (a niche, a lift's place): walls round them.</summary>
        static void Seal(HousePlan plan, int f, RectInt rect)
        {
            foreach (var p in rect.allPositionsWithin) plan.Set(f, p.x, p.y, CellKind.Pocket, -1);
        }

        /// <summary>Is a stair core under the top floor's roof (false: a wing's far stairs under its terrace; null: not a far stair)?</summary>
        static bool? Roofed(BuildingPlan bp, WingSpace s)
        {
            var w = bp.Wings[s.Wing];
            if (s.Rect != w.Rect(w.Length - w.EndStairs, 0, w.EndStairs, w.Width)) return null;
            return w.TopLength >= w.Length - w.EndStairs;
        }

        /// <summary>A lift's well: as wide as its place along the wing, <see cref="WellDeep"/> from the corridor, its door onto it.</summary>
        static PlanLift Lift(BuildingPlan bp, WingSpace s)
        {
            var w = bp.Wings[s.Wing];
            // the place's span along the wing (u) and which side it is on
            var a = s.Rect;
            int u0 = Along(w, a), du = Mathf.Abs(w.Along.x) * a.width + Mathf.Abs(w.Along.y) * a.height;
            int v = s.Side == 0 ? w.FrontDepth - WellDeep : w.FrontDepth + w.CorridorWidth;
            return new PlanLift { Well = w.Rect(u0, v, du, WellDeep), Out = s.Side == 0 ? w.Across : -w.Across, Beds = s.Wing > 0 };
        }

        /// <summary>Where a rectangle starts along a wing, cells from the wing's start.</summary>
        static int Along(BuildingWing w, RectInt r)
        {
            var o = w.Origin;
            if (w.Along.x > 0) return r.xMin - o.x;
            if (w.Along.x < 0) return o.x - r.xMax;
            if (w.Along.y > 0) return r.yMin - o.y;
            return o.y - r.yMax;
        }

        /// <summary>
        /// Where a hall's stair from floor <paramref name="f"/> stands: a core has two places for it, used floor by floor in turn
        /// (a stair never starts where the one below comes up through the slab) — a wing's far core at its front facade on
        /// even floors and its back facade on odd ones, the street wing's start core its first half then its second, both
        /// at the back facade. The square against the facade, its flights running in from it (both their ends face the hall).
        /// </summary>
        static (RectInt square, Vector2 origin, Vector2Int corner, bool flip) Square(BuildingPlan bp, WingSpace hall, int f)
        {
            var w = bp.Wings[hall.Wing];
            int s = w.EndStairs;
            bool odd = f % 2 == 1;
            RectInt square;
            Vector2Int facade;
            if (Roofed(bp, hall) != null) { square = w.Rect(w.Length - s, odd ? w.Width - s : 0, s, s); facade = odd ? w.Across : -w.Across; }
            else { square = w.Rect(odd ? s : 0, w.Width - s, s, s); facade = w.Across; }
            var corner = facade - w.Along; // (at the facade, at the square's start along the wing)
            var origin = new Vector2(corner.x > 0 ? square.xMax : square.xMin, corner.y > 0 ? square.yMax : square.yMin) * HousePlan.Res;
            return (square, origin, corner, w.Across.y != 0); // (flipped: the flights run along z, across the street wing)
        }

        /// <summary>The court's way in: the ground-floor room beside it of its department (else any), the one with the most wall with it.</summary>
        static int Beside(HousePlan plan, PlanRoom court, BuildingPlan bp)
        {
            int best = -1;
            float score = 0f;
            foreach (var w in plan.Walls)
            {
                if (w.Floor != court.Floor || !(w.RoomA == court.Id || w.RoomB == court.Id)) continue;
                int other = w.RoomA == court.Id ? w.RoomB : w.RoomA;
                if (other < 0 || plan.Rooms[other].Type is RoomType.Corridor or RoomType.Hall) continue;
                float s = w.Length + (plan.Rooms[other].Unit == court.Unit ? 100f : 0f);
                if (s > score) { score = s; best = other; }
            }
            return best;
        }

        /// <summary>A doorway between two rooms in the longest wall between them (an open one across most of it), clear of the stairs.</summary>
        static void Doorway(HousePlan plan, int a, int b, EdgeType kind, List<(int floor, Rect area)> stairZones)
        {
            if (a < 0 || b < 0) return;
            var walls = new List<int>();
            for (int i = 0; i < plan.Walls.Count; i++)
                if (plan.Walls[i].Separates(a, b) && !plan.Walls[i].Shaped) walls.Add(i);
            walls.Sort((x, y) => plan.Walls[y].Length.CompareTo(plan.Walls[x].Length));
            foreach (int i in walls)
            {
                var w = plan.Walls[i];
                if (kind == EdgeType.Open)
                {
                    float width = Mathf.Min(w.Length - 0.4f, 6f);
                    if (width < DoorWidth) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Open, At = w.Length / 2f, Width = width });
                    return;
                }
                if (w.Length < DoorWidth + 2f * PlanGenerator.DoorMargin)
                {
                    // a narrow room (its wall onto the corridor under 3.6 m): a narrow door in the middle of it
                    if (w.Length < NarrowDoorWidth + 0.8f || !plan.FreeOn(i, w.Length / 2f, NarrowDoorWidth, 0.4f)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = w.Length / 2f, Width = NarrowDoorWidth });
                    return;
                }
                // the middle, then along the wall a metre at a time either way
                float mid = Mathf.Round(w.Length) / 2f;
                for (int k = 0; k < 2 * (int)w.Length; k++)
                {
                    float at = mid + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2);
                    if (at < DoorWidth / 2f + PlanGenerator.DoorMargin || at > w.Length - DoorWidth / 2f - PlanGenerator.DoorMargin) continue;
                    if (!plan.FreeOn(i, at, DoorWidth, PlanGenerator.DoorMargin) || StairHoles.NearStair(stairZones, w.Floor, w, at - 1.2f, at + 1.2f)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = at, Width = DoorWidth });
                    return;
                }
            }
        }

        /// <summary>
        /// A door to the street in the outer wall at the building's door (its cell's edge the way out), or the nearest place on
        /// that wall it fits (a narrow door in a narrow room's wall).
        /// </summary>
        static void StreetDoorway(HousePlan plan, BuildingDoor d, List<(int floor, Rect area)> stairZones)
        {
            int room = plan.IdAt(0, d.Cell.x, d.Cell.y);
            var edge = (new Vector2(d.Cell.x + 0.5f, d.Cell.y + 0.5f) + (Vector2)d.Out * 0.5f) * HousePlan.Res;
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Floor != 0 || !w.Exterior || w.Shaped || Mathf.Max(w.RoomA, w.RoomB) != room) continue;
                float along = Vector2.Dot(edge - w.A, w.Dir);
                if ((w.At(along) - edge).magnitude > 0.01f || along < 0f || along > w.Length) continue;
                bool narrow = w.Length < DoorWidth + 2f * PlanGenerator.DoorMargin;
                float width = narrow ? NarrowDoorWidth : DoorWidth, margin = narrow ? 0.4f : PlanGenerator.DoorMargin;
                float lo = width / 2f + margin, hi = w.Length - lo;
                if (hi < lo) return;
                float near = Mathf.Clamp(Mathf.Round(along * 2f) / 2f, lo, hi);
                for (int k = 0; k <= 4 * (int)w.Length; k++)
                {
                    float at = near + (k % 2 == 0 ? 0.5f : -0.5f) * ((k + 1) / 2);
                    if (at < lo || at > hi) continue;
                    if (!plan.FreeOn(i, at, width, margin) || StairHoles.NearStair(stairZones, 0, w, at - 1.2f, at + 1.2f)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = at, Width = width, Street = d.Kind });
                    return;
                }
                return;
            }
        }
    }
}
