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
    /// the stair halls), the lifts', the court's into a room beside it, the street doors where the building has them, then the ways between
    /// neighbouring rooms (<see cref="FloorDoorways.Passages"/>: second doors, breaches, holes, windows without glass, vents, slots).
    /// The top floor's terraces (<see cref="PlanTerrace"/>): the roof of the floor below, outside, a door onto each from the
    /// top floor's corridor beside it, a wing's far stairs rising onto it in a stair house (their hall on the top floor, its
    /// door onto it), and a fire ladder up to it from the street (<see cref="PlanFireLadder"/>).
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
            var c = new PlanContext { Seed = seed, Floors = floors, B = b, RiserRuns = true };
            int nx = bp.NX + bp.NX % 2, nz = bp.NZ + bp.NZ % 2; // (whole metres: the ducts' grid is a metre a cell)
            var plan = c.Plan = new HousePlan(floors, nx, nz) { Ground = 0, FromBrief = true };
            c.Footprint = new bool[nx, nz];
            var o = new PlanGenerator.Output { Plan = plan, Mass = bp.Mass, Scheme = "wings", Lobby = -1 };
            foreach (var w in bp.Wings)
            {
                var r = w.Bounds;
                o.Wings.Add(new RectInt(r.x / 2, r.y / 2, r.width / 2, r.height / 2));
                c.Wings.Add(r);
                foreach (var p in r.allPositionsWithin) c.Footprint[p.x, p.y] = true;
            }
            foreach (var p in bp.Bridge.allPositionsWithin) c.Footprint[p.x, p.y] = true;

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
                            plan.Terraces.Add(new PlanTerrace { Floor = f, Cells = s.Rect }); // (the roof of the floor below: outside the top floor)
                            break;
                        case WingSpaceKind.Lift:
                            Seal(plan, f, s.Rect);
                            if (f == 0)
                            {
                                var lift = Lift(bp, s);
                                plan.Lifts.Add(lift);
                                c.LiftCores.Add(new LiftCore { Landing = lift.Well, Shafts = s.Rect, Out = lift.Out, Beds = lift.Beds }); // (the risers keep off it)
                            }
                            break;
                        case WingSpaceKind.Stairs: // (a wing's far stairs under its terrace: their hall on the top floor a stair house on it)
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
                            court = Add(plan, f, s.Rect, RoomType.Lounge, RoomShape.Rect, s.Department.Unit, Landmark.Court, floors, s);
                            c.CourtRooms.Add(court);
                            break;
                        default: // a room of the brief or a filler
                            Add(plan, f, s.Rect, s.Room.Type, RoomShape.Rect, s.Department.Unit, s.Room.Landmark, 1, s);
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
                if (r.Id == court)
                {
                    foreach (int beside in Beside(plan, r)) if (Doorway(plan, r.Id, beside, EdgeType.Door, stairZones)) break;
                    continue;
                }
                int corridor = corridors[r.Floor];
                if (r.Type == RoomType.Hall) { HallWays(plan, r.Id, corridor); continue; }
                bool open = r.Type is RoomType.Lobby or RoomType.NurseStation || r.Landmark is Landmark.Cafe or Landmark.WaitingHall;
                Doorway(plan, r.Id, corridor, open ? EdgeType.Open : EdgeType.Door, stairZones);
            }
            LiftPlanner.Doorways(c);
            foreach (var d in bp.Doors) StreetDoorway(plan, d, stairZones);
            for (int f = 0; f < floors; f++) new FloorDoorways(c, o, f, stairZones).Passages(); // (the ways from room to room)
            foreach (var t in plan.Terraces)
            {
                // onto the terrace: from the corridors and the stair halls beside it (a stair house's, the top floor's corridor)
                foreach (var r in plan.Rooms)
                    if (r.Floor == t.Floor && r.Type is RoomType.Corridor or RoomType.Hall) TerraceDoorway(plan, r.Id, t, stairZones);
                FireLadder(plan, t);
            }

            OpeningPlanner.Depths(plan, o);
            o.Unreached = OpeningPlanner.Unreached(plan, o).Count;
            return o;
        }

        /// <summary>A new room of these cells (several storeys high: the floors above have a void over it), with its department and what the brief names it for.</summary>
        static int Add(HousePlan plan, int f, RectInt rect, RoomType type, RoomShape shape, HospitalUnit unit, Landmark landmark, int levels = 1, WingSpace of = null)
        {
            var room = new PlanRoom { Id = plan.Rooms.Count, Floor = f, Type = type, Shape = shape, Unit = unit, Landmark = landmark, Levels = levels,
                Department = of?.Department, Claim = of?.Room?.Claim ?? BriefClaim.None, BriefDead = of?.Room is { Dead: true } };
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
            int v = s.Side == 0 ? w.FrontDepth - WellDeep : w.SideFrom(1);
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

        /// <summary>The rooms the court's way in may be from, the best first: the ground-floor ones beside it, its department's before the rest, those with the most wall with it first; one a second door spoils (a scanner, a bedroom) only where there is no other, one the brief names never.</summary>
        static List<int> Beside(HousePlan plan, PlanRoom court)
        {
            var rooms = new List<(int room, float score)>();
            foreach (var w in plan.Walls)
            {
                if (w.Floor != court.Floor || !(w.RoomA == court.Id || w.RoomB == court.Id)) continue;
                int other = w.RoomA == court.Id ? w.RoomB : w.RoomA;
                if (other < 0 || plan.Rooms[other].Type is RoomType.Corridor or RoomType.Hall) continue;
                if (plan.Rooms[other].Claim is not (BriefClaim.None or BriefClaim.Landmark)) continue;
                float s = w.Length + (plan.Rooms[other].Unit == court.Unit ? 100f : 0f) - (RoomTraits.OneDoor(plan.Rooms[other].Type) ? 1000f : 0f);
                int known = rooms.FindIndex(r => r.room == other);
                if (known < 0) rooms.Add((other, s));
                else if (s > rooms[known].score) rooms[known] = (other, s);
            }
            rooms.Sort((a, b) => a.score != b.score ? b.score.CompareTo(a.score) : a.room.CompareTo(b.room));
            return rooms.ConvertAll(r => r.room);
        }

        /// <summary>A doorway between two rooms in the longest wall between them (an open one across all of it), clear of the stairs; false: none fits.</summary>
        static bool Doorway(HousePlan plan, int a, int b, EdgeType kind, List<(int floor, Rect area)> stairZones)
        {
            if (a < 0 || b < 0) return false;
            var walls = new List<int>();
            for (int i = 0; i < plan.Walls.Count; i++)
                if (plan.Walls[i].Separates(a, b) && !plan.Walls[i].Shaped) walls.Add(i);
            return Door(plan, walls, kind, stairZones);
        }

        /// <summary>A stair hall open to every corridor that ends at it (a loop wing's two: it closes them into one round).</summary>
        static void HallWays(HousePlan plan, int hall, int corridor)
        {
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Separates(hall, corridor) && !w.Shaped) Open(plan, i);
            }
        }

        /// <summary>
        /// An open passage takes its whole wall: none of it is built, so none of it may be left for the furnishing to hang things
        /// on (play of 2026-12-21: a sanitizer in the air where a passage 6 m wide stood in a wall of 23). False: too short a wall.
        /// </summary>
        static bool Open(HousePlan plan, int wall)
        {
            float length = plan.Walls[wall].Length;
            if (length < DoorWidth + 0.4f) return false;
            plan.Openings.Add(new PlanOpening { Wall = wall, Kind = EdgeType.Open, At = length / 2f, Width = length });
            return true;
        }

        /// <summary>
        /// A doorway in the longest of these walls it fits in (an open one across all of it), clear of the stairs; a narrow door
        /// where no wall has room for the wide one. False: none fits.
        /// </summary>
        static bool Door(HousePlan plan, List<int> walls, EdgeType kind, List<(int floor, Rect area)> stairZones)
        {
            walls.Sort((x, y) => plan.Walls[y].Length.CompareTo(plan.Walls[x].Length));
            foreach (int i in walls)
            {
                var w = plan.Walls[i];
                if (kind == EdgeType.Open)
                {
                    if (!Open(plan, i)) continue;
                    return true;
                }
                if (w.Length < DoorWidth + 2f * PlanGenerator.DoorMargin)
                {
                    // a narrow room (its wall onto the corridor under 3.6 m): a narrow door in the middle of it
                    if (w.Length < NarrowDoorWidth + 0.8f || !plan.FreeOn(i, w.Length / 2f, NarrowDoorWidth, 0.4f)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = w.Length / 2f, Width = NarrowDoorWidth });
                    return true;
                }
                if (Along(i, 1f, DoorWidth, PlanGenerator.DoorMargin)) return true;
            }
            if (kind == EdgeType.Open) return false;
            foreach (int i in walls) if (Along(i, 0.5f, NarrowDoorWidth, 0.4f)) return true; // (a stair beside it takes the wide door's places)
            // (a room beside a stair hall: the stair stands behind the wall between them, its approach is not on this wall)
            foreach (int i in walls)
                if (!IsHall(plan, plan.Walls[i].RoomA) && !IsHall(plan, plan.Walls[i].RoomB) && Along(i, 0.5f, NarrowDoorWidth, 0.4f, true)) return true;
            return false;

            // the middle, then along the wall a step at a time either way
            bool Along(int i, float step, float width, float margin, bool pastStair = false)
            {
                var w = plan.Walls[i];
                float mid = Mathf.Round(w.Length) / 2f, clear = width / 2f + 0.3f;
                for (int k = 0; k < 2 * (int)(w.Length / step); k++)
                {
                    float at = mid + (k % 2 == 0 ? step : -step) * ((k + 1) / 2);
                    if (at < width / 2f + margin || at > w.Length - width / 2f - margin) continue;
                    if (!plan.FreeOn(i, at, width, margin) || !pastStair && StairHoles.NearStair(stairZones, w.Floor, w, at - clear, at + clear)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = at, Width = width });
                    return true;
                }
                return false;
            }
        }

        static bool IsHall(HousePlan plan, int room) => room >= 0 && plan.Rooms[room].Type == RoomType.Hall;

        /// <summary>A door from a room onto a terrace beside it, in the longest wall between them (narrow in a corridor's end), clear of the stairs.</summary>
        static void TerraceDoorway(HousePlan plan, int room, PlanTerrace t, List<(int floor, Rect area)> stairZones)
        {
            var walls = new List<int>();
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Floor != t.Floor || !w.Exterior || w.Shaped || Mathf.Max(w.RoomA, w.RoomB) != room) continue;
                var mid = w.At(w.Length / 2f);
                var n = new Vector2(-w.Dir.y, w.Dir.x) * (HousePlan.Res / 2f);
                if (t.Cells.Contains(HousePlan.CellOf(mid + n)) || t.Cells.Contains(HousePlan.CellOf(mid - n))) walls.Add(i);
            }
            Door(plan, walls, EdgeType.Door, stairZones);
        }

        /// <summary>
        /// A terrace's fire ladder: on one of its open sides over a facade that runs down to the street (not over the court,
        /// another wing or a street door), its middle first, then along it half a metre at a time; where a short terrace has no
        /// such place, beside a plain street door (it has no canopy).
        /// </summary>
        static void FireLadder(HousePlan plan, PlanTerrace t)
        {
            var r = t.Cells;
            foreach (bool nearPlain in new[] { false, true })
            foreach (var o in new[] { new Vector2Int(0, -1), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(1, 0) })
            {
                // the side's line (world) and its length
                bool alongX = o.x == 0;
                float line = (alongX ? (o.y < 0 ? r.yMin : r.yMax) : (o.x < 0 ? r.xMin : r.xMax)) * HousePlan.Res;
                float lo = (alongX ? r.xMin : r.yMin) * HousePlan.Res, hi = (alongX ? r.xMax : r.yMax) * HousePlan.Res;
                float mid = Mathf.Round(lo + hi) / 2f;
                for (int k = 0; k <= 2 * (int)(hi - lo); k++)
                {
                    float a = mid + (k % 2 == 0 ? 0.5f : -0.5f) * ((k + 1) / 2);
                    if (a - PlanFireLadder.Gap / 2f < lo + 0.5f || a + PlanFireLadder.Gap / 2f > hi - 0.5f) continue;
                    var ladder = new PlanFireLadder { Floor = t.Floor, At = alongX ? new Vector2(a, line) : new Vector2(line, a), Out = o };
                    if (!ClearBelow(plan, ladder, nearPlain)) continue;
                    plan.FireLadders.Add(ladder);
                    return;
                }
            }
        }

        /// <summary>
        /// The air in front of a fire ladder is open down to the street (2 m out, a metre either way of it, every floor up to
        /// the terrace's), the terrace's edge behind it, and no street door within 4 m of it (its canopy; <paramref name="nearPlain"/>:
        /// a plain door only out of the ladder's own way).
        /// </summary>
        static bool ClearBelow(HousePlan plan, PlanFireLadder l, bool nearPlain)
        {
            var o = (Vector2)l.Out;
            for (float s = -1f; s <= 1f; s += HousePlan.Res)
            {
                var edge = l.At + l.Along * s;
                if (!plan.IsTerrace(l.Floor, HousePlan.CellOf(edge - o * 0.25f).x, HousePlan.CellOf(edge - o * 0.25f).y)) return false;
                for (float d = 0.25f; d < 2f; d += HousePlan.Res)
                {
                    var c = HousePlan.CellOf(edge + o * d);
                    for (int f = 0; f <= l.Floor; f++) if (plan.KindAt(f, c.x, c.y) != CellKind.Outside || plan.IsTerrace(f, c.x, c.y)) return false;
                }
            }
            foreach (var op in plan.Openings)
            {
                var w = plan.Walls[op.Wall];
                // (4 m: an entrance's canopy reaches 3.3 m either side of its door: EntrancePorch)
                if (w.Floor == 0 && w.Exterior && op.Kind == EdgeType.Door && (w.At(op.At) - l.At).magnitude < (nearPlain && op.Street == StreetDoor.Plain ? 1.2f : 4f) + op.Width / 2f) return false;
            }
            return true;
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
                    if (!plan.FreeOn(i, at, width, margin) || IsHall(plan, room) && StairHoles.NearStair(stairZones, 0, w, at - 1.2f, at + 1.2f)) continue; // (only a stair of its own: one behind the next wall is not in its way)
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = at, Width = width, Street = d.Kind });
                    return;
                }
                return;
            }
        }
    }
}
