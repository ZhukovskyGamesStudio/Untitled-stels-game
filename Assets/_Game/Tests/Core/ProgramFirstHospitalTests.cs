using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Hospitals laid out program first (<see cref="BuildingSettings.ProgramFirstHospitals"/>: the brief, the building,
    /// <see cref="BuildingLevel"/>; Docs/ProgramFirstGenerator.md, stage 4) go through the whole level generator: every room
    /// reached, the floors joined by stairs in their halls, the lifts onto corridors, the street doors, the rooms of the brief,
    /// the roof terraces, the hatches, the zones and the special rooms where the brief names them.
    /// </summary>
    public class ProgramFirstHospitalTests
    {
        const int Count = 12;

        static BuildingSettings Settings => new() { ProgramFirstHospitals = true };

        static List<(TestHouses.Spec spec, LevelLayout l)> s_Houses;

        static List<(TestHouses.Spec spec, LevelLayout l)> Houses()
        {
            if (s_Houses != null) return s_Houses;
            var specs = TestHouses.FirstKeys(HouseKind.Hospital, Count, seed => 2 + seed % 4)
                .Select(k => new TestHouses.Spec(k.Seed, k.Level, Settings)).ToList();
            var houses = TestHouses.Many(specs);
            s_Houses = specs.Zip(houses, (s, l) => (s, l)).ToList();
            return s_Houses;
        }

        /// <summary>
        /// The plans alone of many hospitals (the whole levels below are few): no two spaces of a building on one cell, every room reached from
        /// the lobby, every street door the building has in the plan.
        /// </summary>
        [Test]
        public void EveryRoomOfManyPlansIsReachedAndEveryStreetDoorBuilt()
        {
            var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
            System.Threading.Tasks.Parallel.For(1, 401, seed =>
            {
                var brief = HospitalBrief.Of(seed);
                var bp = HospitalBuilding.Plan(brief);
                for (int f = 0; f < brief.Floors; f++)
                {
                    var taken = new HashSet<Vector2Int>();
                    foreach (var s in bp.Floor(f))
                        foreach (var c in s.Rect.allPositionsWithin)
                            if (!taken.Add(c)) { wrong.Add($"hospital {seed} floor {f}: {s} over another space at {c}"); break; }
                }
                var o = BuildingLevel.Generate(seed, brief, Settings);
                if (o.Unreached > 0) wrong.Add($"hospital {seed}: {o.Unreached} rooms not reached");
                var doors = o.Plan.Openings.Where(x => x.Kind == EdgeType.Door && o.Plan.Walls[x.Wall] is { Exterior: true, Floor: 0 }).Select(x => x.Street).ToList();
                foreach (var kind in new[] { StreetDoor.Main, StreetDoor.Emergency, StreetDoor.Plain })
                {
                    if (kind == StreetDoor.Emergency && !brief.Departments.Any(d => d.Unit == HospitalUnit.Emergency)) continue;
                    if (!doors.Contains(kind)) wrong.Add($"hospital {seed}: no {kind} door");
                }
                // (none of an open wall is built: a narrower passage left things hung in the air on the rest of it)
                foreach (var x in o.Plan.Openings)
                    if (x.Kind == EdgeType.Open && x.Width < o.Plan.Walls[x.Wall].Length - 0.01f) wrong.Add($"hospital {seed}: a passage {x.Width} m wide in an open wall of {o.Plan.Walls[x.Wall].Length}");
                foreach (var t in o.Plan.Terraces)
                    if (!o.Plan.FireLadders.Any(l => l.Floor == t.Floor && t.Cells.Contains(HousePlan.CellOf(l.At - (Vector2)l.Out * 0.25f)))) wrong.Add($"hospital {seed}: no fire ladder to {t.Cells}");
            });
            Assert.IsEmpty(wrong, string.Join("\n", wrong.OrderBy(x => x)));
        }

        /// <summary>A stairwell shows its floor's number, on a wall that is built (its whole side to the corridor is open: the plates once hung in the air there).</summary>
        [Test]
        public void AStairwellShowsItsFloorNumberOnABuiltWall()
        {
            int halls = 0, plates = 0;
            foreach (var (spec, l) in Houses())
            {
                halls += l.Rooms.Count(r => r.Type == RoomType.Hall && r.Floor >= l.Plan.Ground);
                foreach (var p in Wayfinding.Of(l).Plates)
                {
                    plates++;
                    var at = new Vector2(p.Position.x, p.Position.z) - new Vector2(p.Facing.x, p.Facing.z) * (LevelMetrics.WallThickness / 2f);
                    bool built = Enumerable.Range(0, l.Plan.Walls.Count).Any(i =>
                    {
                        var w = l.Plan.Walls[i];
                        float t = Vector2.Dot(at - w.A, w.Dir);
                        return w.Floor == p.Floor && t > 0f && t < w.Length && (at - w.At(t)).magnitude < 0.05f && !l.Plan.OpeningsOf(i).Exists(o => o.Kind == EdgeType.Open);
                    });
                    Assert.IsTrue(built, $"{spec.Seed}/{spec.Level}: the plate at {p.Position} on floor {p.Floor} hangs on no wall");
                }
            }
            Assert.GreaterOrEqual(plates, halls * 0.75f, $"{plates} plates in {halls} stairwells");
        }

        /// <summary>In every kind of house an open passage is its whole wall (<see cref="EdgeType.Open"/>: no wall is built there at all).</summary>
        [Test]
        public void AnOpenPassageIsItsWholeWallInEveryHouse()
        {
            int open = 0;
            foreach (var l in TestHouses.Corpus(12).Concat(TestHouses.Kinds(1, 4).Select(k => k.layout)).Concat(Houses().Select(h => h.l)))
                foreach (var o in l.Plan.Openings.Where(o => o.Kind == EdgeType.Open))
                {
                    open++;
                    Assert.AreEqual(l.Plan.Walls[o.Wall].Length, o.Width, 0.01f, $"{l.Kind} {l.Seed}/{l.LevelIndex}: a passage in a wall on floor {l.Plan.Walls[o.Wall].Floor}");
                }
            Assert.Greater(open, 0);
        }

        /// <summary>
        /// The rooms open into one another (user, 2026-12-21: "no holes and paths between rooms"): three openings to
        /// ten rooms or more, of every kind over the houses, two rooms in three with a second way in; a room the brief names keeps
        /// its one way in (illusion walls apart).
        /// </summary>
        [Test]
        public void TheRoomsOpenIntoOneAnother()
        {
            var kinds = new HashSet<EdgeType>();
            int between = 0, rooms = 0, twoWays = 0;
            foreach (var (spec, l) in Houses())
            {
                var plan = l.Plan;
                var ways = new int[plan.Rooms.Count];
                foreach (var o in plan.Openings)
                {
                    var w = plan.Walls[o.Wall];
                    if (w.RoomA < 0 || w.RoomB < 0 || o.Kind is EdgeType.Lift or EdgeType.Illusion) continue;
                    ways[w.RoomA]++;
                    ways[w.RoomB]++;
                    if (RoomTraits.Circulation(plan.Rooms[w.RoomA].Type) || RoomTraits.Circulation(plan.Rooms[w.RoomB].Type)) continue;
                    foreach (int r in new[] { w.RoomA, w.RoomB })
                        Assert.IsTrue(plan.Rooms[r].Claim is BriefClaim.None or BriefClaim.Landmark, $"hospital {spec.Seed}: a {o.Kind} into the {plan.Rooms[r].Claim} room");
                    if (plan.Rooms[w.RoomA].Landmark == Landmark.Court || plan.Rooms[w.RoomB].Landmark == Landmark.Court) continue; // (its door from a room is its own)
                    between++;
                    kinds.Add(o.Kind);
                }
                foreach (var r in plan.Rooms)
                {
                    if (RoomTraits.Circulation(r.Type)) continue;
                    rooms++;
                    if (ways[r.Id] > 1) twoWays++;
                }
            }
            foreach (var k in new[] { EdgeType.Door, EdgeType.Breach, EdgeType.Hole, EdgeType.InnerWindow, EdgeType.Vent, EdgeType.Squeeze })
                Assert.IsTrue(kinds.Contains(k), $"no {k} between two rooms in {Count} hospitals");
            Assert.Greater(between, 0.3f * rooms, "openings between rooms");
            Assert.Greater(twoWays, 0.65f * rooms, "rooms with a second way in");
        }

        /// <summary>
        /// Few rooms are bare (user, 2026-12-21: "too many empty rooms"): the standing furniture takes under a tenth of the floor
        /// in one room of twenty at most, and a department's rooms are not mostly stores.
        /// </summary>
        [Test]
        public void FewRoomsAreBareOrStores()
        {
            int rooms = 0, stores = 0;
            var bare = new List<string>();
            foreach (var (spec, l) in Houses())
            {
                var covered = new float[l.Plan.Rooms.Count];
                foreach (var p in l.Props)
                {
                    var room = l.RoomAt(p.Position + Vector3.up * 0.3f);
                    if (room == null || PropFootprints.OnWall.Contains(p.Kind)) continue;
                    var foot = PropFootprints.FootprintOf(p.Kind);
                    covered[room.Id] += foot.width * foot.height;
                }
                foreach (var r in l.Rooms)
                {
                    if (RoomTraits.Circulation(r.Type)) continue;
                    rooms++;
                    if (r.Type == RoomType.Storage) stores++;
                    if (covered[r.Id] < 0.1f * r.Area) bare.Add($"{spec.Seed}: {r.Type} {r.Bounds.width:0.0} x {r.Bounds.height:0.0}, {covered[r.Id] / r.Area:P0}");
                }
            }
            Assert.LessOrEqual(bare.Count, 0.05f * rooms, $"{bare.Count} bare rooms of {rooms}:\n" + string.Join("\n", bare));
            Assert.LessOrEqual(stores, 0.08f * rooms, "stores");
        }

        /// <summary>No key door is walked round through the street: nothing behind one has a street door of its own.</summary>
        [Test]
        public void NoKeyDoorIsWalkedRoundThroughTheStreet()
        {
            foreach (var (spec, l) in Houses())
                foreach (var k in l.KeyDoors)
                    foreach (var o in l.Plan.Openings)
                    {
                        var w = l.Plan.Walls[o.Wall];
                        if (!w.Exterior || w.Floor != 0 || o.Kind != EdgeType.Door) continue;
                        Assert.IsFalse(k.Rooms.Contains(w.RoomA) || k.Rooms.Contains(w.RoomB), $"hospital {spec.Seed}: a street door behind a key door");
                    }
        }

        static IEnumerable<int> Neighbours(LevelLayout l, int room) => l.Neighbours(room);

        /// <summary>
        /// A roof terrace (the top floor past its rooms) is walked onto and climbed to: the roof of the floor below under it,
        /// outside on its floor (the street's gas) while the room beside it is inside, a door onto it from the top floor's
        /// corridor and one from the stair house its wing's far stairs rise into, a railing along its open edges but over its
        /// fire ladder, whose foot stands in the street with the air above it open up to the terrace.
        /// </summary>
        [Test]
        public void TheTerracesAreWalkedOntoFromInsideAndClimbedToFromTheStreet()
        {
            int terraces = 0;
            foreach (var (spec, l) in Houses())
            {
                var plan = l.Plan;
                foreach (var t in plan.Terraces)
                {
                    terraces++;
                    string at = $"hospital {spec.Seed}: terrace {t.Cells}";
                    Assert.AreEqual(l.Floors - 1, t.Floor, at);
                    foreach (var c in t.Cells.allPositionsWithin)
                    {
                        Assert.AreEqual(CellKind.Outside, plan.KindAt(t.Floor, c.x, c.y), at);
                        Assert.AreNotEqual(CellKind.Outside, plan.KindAt(t.Floor - 1, c.x, c.y), $"{at}: the roof of the floor below");
                    }
                    var mid = HousePlan.CellCenter(t.Cells.x + t.Cells.width / 2, t.Cells.y + t.Cells.height / 2);
                    Assert.IsFalse(l.IsInside(new Vector3(mid.x, LevelLayout.FloorY(t.Floor) + 1f, mid.y)), $"{at}: the gas out there");
                    Assert.IsTrue(l.IsInside(new Vector3(mid.x, LevelLayout.FloorY(t.Floor - 1) + 1f, mid.y)), $"{at}: inside under it");
                    // the doors onto it: a corridor's and a stair house's (a hall a stair rises into)
                    var onto = new List<PlanRoom>();
                    foreach (var o in plan.Openings)
                    {
                        var w = plan.Walls[o.Wall];
                        if (w.Floor != t.Floor || !w.Exterior || o.Kind != EdgeType.Door) continue;
                        var m = w.At(o.At);
                        var n = new Vector2(-w.Dir.y, w.Dir.x) * (HousePlan.Res / 2f);
                        if (t.Cells.Contains(HousePlan.CellOf(m + n)) || t.Cells.Contains(HousePlan.CellOf(m - n))) onto.Add(plan.Rooms[Mathf.Max(w.RoomA, w.RoomB)]);
                    }
                    Assert.IsTrue(onto.Any(r => r.Type == RoomType.Corridor), $"{at}: a door from the corridor");
                    Assert.IsTrue(onto.Any(r => r.Type == RoomType.Hall && l.Stairs.Any(s => s.RoomAbove == r.Id)), $"{at}: a door from its stair house");
                    // its fire ladder: its foot in the street, the air in front of it open from the street to the terrace
                    var ladders = plan.FireLadders.Where(f => f.Floor == t.Floor && t.Cells.Contains(HousePlan.CellOf(f.At - (Vector2)f.Out * 0.25f))).ToList();
                    Assert.AreEqual(1, ladders.Count, $"{at}: a fire ladder");
                    var path = ladders[0].Path();
                    Assert.IsFalse(l.IsInside(path[0]), $"{at}: the ladder's foot in the street");
                    Assert.AreEqual(LevelLayout.FloorY(t.Floor), path[2].y, 1e-3f, $"{at}: up to the terrace");
                    Assert.IsTrue(t.Cells.Contains(HousePlan.CellOf(new Vector2(path[3].x, path[3].z))), $"{at}: off onto the terrace");
                    for (int f = 0; f <= t.Floor; f++)
                    {
                        var c = HousePlan.CellOf(new Vector2(path[1].x, path[1].z));
                        Assert.AreEqual(CellKind.Outside, plan.KindAt(f, c.x, c.y), $"{at}: the ladder's column in the open on floor {f}");
                    }
                    // the railing: along its open sides, none over the ladder
                    var rails = TerraceRails.Of(plan).Where(r => r.floor == t.Floor).ToList();
                    Assert.IsNotEmpty(rails, $"{at}: a railing");
                    foreach (var (_, a, b) in rails)
                    {
                        float d = SegmentDistance(ladders[0].At, a, b);
                        Assert.Greater(d, PlanFireLadder.Gap / 2f - 0.01f, $"{at}: no railing over the ladder");
                    }
                }
            }
            Assert.Greater(terraces, 0, "some hospitals have terraces");
        }

        /// <summary>
        /// A terrace is a roof with the building's plant on it: something stands on every one, on its own floor, clear of the
        /// doors and the fire ladder's head, nothing through anything else, and every way onto it leads to the others.
        /// </summary>
        [Test]
        public void TheTerracesHavePlantToHideBehindAndAWayRoundIt()
        {
            int terraces = 0, kinds = 0;
            foreach (var (spec, l) in Houses())
            {
                var plan = l.Plan;
                var all = TerraceDressing.Of(plan, l.Seed);
                Assert.AreEqual(all.Count, TerraceDressing.Of(plan, l.Seed).Count, "the same on every peer");
                kinds |= all.Aggregate(0, (k, p) => k | 1 << (int)p.Prop.Kind % 31);
                foreach (var t in plan.Terraces)
                {
                    terraces++;
                    string at = $"hospital {spec.Seed}: terrace {t.Cells}";
                    var floor = TerraceDressing.Floor(t);
                    var ways = TerraceDressing.Ways(plan, t);
                    Assert.GreaterOrEqual(ways.Count, 3, $"{at}: two doors and the ladder");
                    var here = all.Where(p => floor.Contains(p.Foot.center) && Mathf.Abs(p.Solid.min.y - LevelLayout.FloorY(t.Floor)) < 0.01f).ToList();
                    Assert.GreaterOrEqual(here.Count, 1, $"{at}: bare");
                    foreach (var p in here)
                    {
                        Assert.IsTrue(p.Foot.xMin >= floor.xMin && p.Foot.xMax <= floor.xMax && p.Foot.yMin >= floor.yMin && p.Foot.yMax <= floor.yMax, $"{at}: {p.Prop.Kind} past its edge");
                        foreach (var w in ways) Assert.Greater((w - new Vector2(Mathf.Clamp(w.x, p.Foot.xMin, p.Foot.xMax), Mathf.Clamp(w.y, p.Foot.yMin, p.Foot.yMax))).magnitude, TerraceDressing.WayClear - 0.01f, $"{at}: {p.Prop.Kind} in a doorway");
                        foreach (var q in here) if (q.Foot != p.Foot) Assert.IsFalse(p.Foot.Overlaps(q.Foot), $"{at}: {p.Prop.Kind} in {q.Prop.Kind}");
                    }
                    Assert.IsTrue(TerraceDressing.Walkable(floor, ways, here), $"{at}: cut in two");
                }
            }
            Assert.Greater(terraces, 0);
            Assert.AreNotEqual(0, kinds & (kinds - 1), "more than one kind of thing");
        }

        /// <summary>
        /// Every storey's crawl void joins the next one's: a sloped duct up from every floor (the wings' rooms are narrow along
        /// the facade, so a slope's strip may run through a row of them: <see cref="PlanContext.RiserRuns"/>), each sealed off
        /// on the upper floor along a facade.
        /// </summary>
        [Test]
        public void EveryFloorsDuctsRiseToTheNext()
        {
            foreach (var (spec, l) in Houses())
                for (int f = 0; f + 1 < l.Floors; f++)
                {
                    var risers = l.Plan.Risers.Where(r => r.Floor == f).ToList();
                    Assert.IsNotEmpty(risers, $"hospital {spec.Seed}: a slope from floor {f}");
                    Assert.IsTrue(Enumerable.Range(0, l.Plan.Risers.Count).Any(i => l.Plan.Risers[i].Floor == f && VentPlan.Open(l, i)),
                        $"hospital {spec.Seed}: a slope from floor {f} joins both storeys' ducts");
                    foreach (var r in risers)
                        for (int k = 0; k < PlanRiser.Run; k++)
                        {
                            var d = r.Slope(k);
                            Assert.IsTrue(Enumerable.Range(r.AcrossFrom, r.AcrossTo - r.AcrossFrom + 1).Any(w =>
                            {
                                var p = r.Dir.x != 0 ? new Vector2Int(d.x * 2, d.y * 2 + w) : new Vector2Int(d.x * 2 + w, d.y * 2);
                                return l.Plan.KindAt(f + 1, p.x, p.y) == CellKind.Pocket;
                            }), $"hospital {spec.Seed}: the slope from floor {f} sealed off upstairs at {d}");
                        }
                }
        }

        /// <summary>
        /// Inside is the point's own floor's (a terrace is outside over a room): in every house of the corpus — every kind,
        /// the apartment block over its basement too — a room's floor is inside from its floor up to a standing camera's
        /// height, the street beside the house outside.
        /// </summary>
        [Test]
        public void InsideIsTheFloorsOwnInEveryKindOfHouse()
        {
            foreach (var l in TestHouses.Corpus(12))
            {
                foreach (var r in l.Rooms)
                {
                    var c = r.Center;
                    if (r.Rects.Count > 0)
                    {
                        var cell = r.Rects[0].center;
                        c = new Vector3(cell.x * HousePlan.Res, 0f, cell.y * HousePlan.Res);
                    }
                    foreach (float h in new[] { 0.1f, 1.7f, 2.4f })
                        Assert.IsTrue(l.IsInside(new Vector3(c.x, LevelLayout.FloorY(r.Floor) + h, c.z)), $"{l.Kind} {l.Seed}: {r.Type} on floor {r.Floor}, {h} m up");
                }
                Assert.IsFalse(l.IsInside(new Vector3(-5f, LevelLayout.FloorY(l.Plan.Ground) + 1f, -5f)), $"{l.Kind} {l.Seed}: the street");
            }
        }

        /// <summary>
        /// The level's steps take the rooms the brief names (<see cref="BriefClaim"/>): the entry hatch and the main job always,
        /// the exit but in the odd hospital the sewer's passage does not reach its room, the storage room and the hidden room where
        /// the house has them, a charging room in every core.
        /// </summary>
        [Test]
        public void TheLevelTakesTheRoomsTheBriefNames()
        {
            int exits = 0, hidden = 0, stores = 0;
            foreach (var (spec, l) in Houses())
            {
                string at = $"hospital {spec.Seed}";
                var rooms = l.Plan.Rooms;
                foreach (var claim in new[] { BriefClaim.EntryHatch, BriefClaim.Exit, BriefClaim.MainJob, BriefClaim.Storage, BriefClaim.ControlRoom, BriefClaim.HiddenRoom, BriefClaim.Prison })
                    Assert.AreEqual(1, rooms.Count(r => r.Claim == claim), $"{at}: rooms named {claim}");
                Assert.AreEqual(BriefClaim.EntryHatch, rooms[l.EntryRoom].Claim, $"{at}: the entry hatch in a {rooms[l.EntryRoom].Type}");
                Assert.AreEqual(0, rooms[l.ExitRoom].Floor, $"{at}: the exit's floor");
                if (rooms[l.ExitRoom].Claim == BriefClaim.Exit) exits++;
                var job = l.Objective == ObjectiveKind.Vault ? rooms[l.VaultRoom] : rooms.Find(r => l.HoldsCage(r.Id));
                Assert.AreEqual(BriefClaim.MainJob, job?.Claim, $"{at}: the {l.Objective} in a {job?.Type}");
                Assert.AreEqual(BriefClaim.Prison, rooms[l.PrisonRoom].Claim, $"{at}: the prison");
                if (l.StorageRoom >= 0) { stores++; Assert.AreEqual(BriefClaim.Storage, rooms[l.StorageRoom].Claim, $"{at}: the storage room"); }
                // the brief's stores stay stores, behind plain doors: steel is the locked storage room's (and a plant room's, the prison's)
                Assert.Greater(rooms.Count(r => r.Type == RoomType.Storage && r.Id != l.StorageRoom), 1, $"{at}: the departments' own stores");
                for (int i = 0; i < l.AutoDoors.Count; i++)
                {
                    if (l.DoorLooks[i].Kind != DoorKind.Steel) continue;
                    var way = l.DoorwayOf(i);
                    if (!way.Exterior && l.Rooms[way.RoomA].Type is not (RoomType.Utility or RoomType.Prison) && l.Rooms[way.RoomB].Type is not (RoomType.Utility or RoomType.Prison)) Assert.AreEqual(l.StorageDoor, i, $"{at}: a steel door inside that is not the storage room's, a plant room's or the prison's, between a {l.Rooms[way.RoomA].Type} and a {l.Rooms[way.RoomB].Type}");
                }
                foreach (var kind in new[] { TerminalKind.Hacking, TerminalKind.Cameras })
                    if (l.Terminals.Any(t => t.kind == kind))
                        Assert.IsTrue(l.Terminals.Any(t => t.kind == kind && l.RoomAt(l.Props[t.prop].Position + Vector3.up * 0.3f)?.Claim == BriefClaim.ControlRoom), $"{at}: no {kind} terminal in the control room");
                if (l.HiddenRoom >= 0)
                {
                    hidden++;
                    Assert.AreEqual(BriefClaim.HiddenRoom, rooms[l.HiddenRoom].Claim, $"{at}: the hidden room");
                    var ways = l.Plan.Openings.Where(o => l.Plan.Walls[o.Wall].RoomA == l.HiddenRoom || l.Plan.Walls[o.Wall].RoomB == l.HiddenRoom).ToList();
                    Assert.IsNotEmpty(ways, $"{at}: ways into the hidden room");
                    Assert.IsTrue(ways.All(o => o.Kind == EdgeType.Illusion), $"{at}: the hidden room's ways in are illusions");
                    foreach (var o in ways)
                    {
                        var p = l.Plan.Walls[o.Wall].At(o.At);
                        Assert.IsFalse(l.NearStair(l.Plan.Walls[o.Wall].Floor, new Vector3(p.x, 0f, p.y), 0.5f), $"{at}: an illusion onto a stair");
                    }
                    Assert.IsTrue(HouseFeatures.Reach(l.Plan, l.Stairs, l.LobbyRoom, true).Contains(l.HiddenRoom), $"{at}: the players' way into the hidden room");
                    Assert.IsFalse(LevelGeometry.WindowCuts(l).Any(w => l.Plan.Walls[w.wall].RoomA == l.HiddenRoom || l.Plan.Walls[w.wall].RoomB == l.HiddenRoom), $"{at}: a window into the hidden room");
                }
                foreach (var key in l.KeyDoors)
                    Assert.IsFalse(key.Rooms.Contains(l.EntryRoom), $"{at}: the team locked in where it comes up");
                foreach (var r in rooms.Where(r => r.Claim == BriefClaim.Charging))
                {
                    Assert.IsTrue(l.IsChargingRoom(r.Id), $"{at}: the robots' room {r.Id} not taken");
                    Assert.IsTrue(l.ChargingDocks.Any(d => l.RoomOfDock(d) == r.Id), $"{at}: no dock in room {r.Id}");
                }
                Assert.AreEqual(l.Floors - 1, l.ChargingRooms.Count(r => l.ZoneOf(r) == DangerZone.Red), $"{at}: a charging room in every core");
            }
            Assert.GreaterOrEqual(exits, Count - 2, "exits in the brief's room");
            Assert.Greater(hidden, 0, "hospitals with a hidden room");
            Assert.Greater(stores, 0, "hospitals with a storage room");
        }

        /// <summary>
        /// A room's zone is its department's: the lobby's department green, the workshop's yellow or dead, a core's red by its
        /// share with the rooms the level needs of it (its edge workshop), no corridor red, the way out past the red rooms.
        /// </summary>
        [Test]
        public void TheZonesAreTheDepartments()
        {
            int dead = 0;
            foreach (var (spec, l) in Houses())
            {
                string at = $"hospital {spec.Seed}";
                Assert.IsTrue(DangerZones.WayOutAvoidsRed(l), $"{at}: the way out");
                Assert.AreEqual(DangerZone.Green, l.ZoneOf(l.LobbyRoom), $"{at}: the lobby");
                foreach (var r in l.Rooms)
                {
                    var zone = l.ZoneOf(r.Id);
                    if (r.Department == null) { Assert.That(zone, Is.EqualTo(DangerZone.Green).Or.EqualTo(DangerZone.Yellow), $"{at}: {r.Type} on floor {r.Floor}"); continue; }
                    if (zone == DangerZone.Red) Assert.IsTrue(r.Department.Core, $"{at}: {r.Type} of {r.Department.Unit} red");
                    if (zone == DangerZone.Dead) { dead++; Assert.IsTrue(r.BriefDead, $"{at}: {r.Type} of {r.Department.Unit} dead"); }
                    if (r.Department.Danger == DangerZone.Green) Assert.AreEqual(DangerZone.Green, zone, $"{at}: {r.Type} of {r.Department.Unit}");
                    if (r.Claim is BriefClaim.MainJob or BriefClaim.Charging) Assert.AreEqual(DangerZone.Red, zone, $"{at}: {r.Claim}");
                    if (l.IsFlooded(r.Id)) Assert.IsTrue(zone == DangerZone.Dead && r.Floor == 0, $"{at}: {r.Type} flooded");
                }
                foreach (var core in l.Rooms.Where(r => r.Department is { Core: true }).GroupBy(r => r.Department))
                    Assert.That(core.Where(r => l.ZoneOf(r.Id) == DangerZone.Red).Sum(r => r.Area) / core.Sum(r => r.Area), Is.InRange(0.55f, 0.95f), $"{at}: the red share of {core.Key.Unit}");
            }
            Assert.Greater(dead, 0, "dead rooms");
        }

        /// <summary>
        /// Narrow rooms on the facade have the narrow window: most rooms whose need is a window and that have an outer wall as
        /// wide as one have one; the narrow only where the wide does not fit, and only in these hospitals.
        /// </summary>
        [Test]
        public void NarrowRoomsHaveNarrowWindows()
        {
            int narrow = 0, rooms = 0, lit = 0;
            foreach (var (spec, l) in Houses())
            {
                var plan = l.Plan;
                var cuts = LevelGeometry.WindowCuts(l);
                foreach (var c in cuts)
                {
                    var w = plan.Walls[c.wall];
                    Assert.GreaterOrEqual(Mathf.Min(c.at, w.Length - c.at), c.width / 2f + 0.55f, $"hospital {spec.Seed}: a window past the end of its wall at {c.pos}");
                    foreach (var f in plan.FireLadders.Where(f => f.Floor > w.Floor))
                        Assert.Greater((new Vector2(c.pos.x, c.pos.z) - f.At).magnitude, c.width / 2f + 0.5f, $"hospital {spec.Seed}: a fire ladder across the window at {c.pos}");
                    if (c.width >= LevelMetrics.WindowWidth) continue;
                    narrow++;
                    Assert.Less(w.Length, LevelMetrics.WindowWidth + 1.8f, $"hospital {spec.Seed}: a narrow window where the wide one fits, at {c.pos}");
                }
                foreach (var r in l.Rooms.Where(r => r.Type is RoomType.Ward or RoomType.Infirmary or RoomType.IntensiveCare or RoomType.Office && r.Claim == BriefClaim.None))
                {
                    var walls = Enumerable.Range(0, plan.Walls.Count).Where(i => plan.Walls[i].Exterior && !plan.Walls[i].Shaped && plan.Walls[i].Length >= 2.45f
                        && (plan.Walls[i].RoomA == r.Id || plan.Walls[i].RoomB == r.Id)).ToList();
                    if (walls.Count == 0) continue;
                    rooms++;
                    if (cuts.Any(c => walls.Contains(c.wall))) lit++;
                }
            }
            Assert.Greater(narrow, 0, "narrow windows");
            Assert.Greater(lit, rooms * 0.9f, $"rooms on the facade with a window: {lit} of {rooms}");
            foreach (var l in TestHouses.Corpus(8))
                Assert.IsTrue(LevelGeometry.WindowCuts(l).All(c => c.width == LevelMetrics.WindowWidth), $"{l.Kind} {l.Seed}: another house's window narrowed");
        }

        /// <summary>The main job's room is wide enough for the vault's door or the cage wherever it is laid (many hospitals: the plan alone).</summary>
        [Test]
        public void TheMainJobsRoomIsWideEnough()
        {
            for (int seed = 1; seed <= 150; seed++)
                foreach (var floor in HospitalBuilding.Plan(HospitalBrief.Of(seed)).Floors)
                    foreach (var s in floor.Where(s => s.Room?.Claim == BriefClaim.MainJob))
                        Assert.GreaterOrEqual(Mathf.Min(s.Rect.width, s.Rect.height) * HousePlan.Res, 3.5f, $"hospital {seed}: {s}");
        }

        /// <summary>With the zones off everything is workshop and the claims still hold; a house too early for red and dead rooms has none.</summary>
        [Test]
        public void AHospitalWithoutCoresOrZonesKeepsItsRooms()
        {
            var key = TestHouses.FirstKeys(HouseKind.Hospital, 1, seed => 2 + seed % 4).First();
            var off = LevelGenerator.Generate(key.Seed, key.Level, Settings, new SecuritySettings { Danger = new DangerSettings { Enabled = false } });
            Assert.IsTrue(off.Rooms.All(r => off.ZoneOf(r.Id) == DangerZone.Yellow), "zones off");
            var early = LevelGenerator.Generate(key.Seed, key.Level, Settings, new SecuritySettings { Danger = new DangerSettings { RedFromHouse = 99, DeadFromHouse = 99 } });
            Assert.IsFalse(early.Rooms.Any(r => early.ZoneOf(r.Id) is DangerZone.Red or DangerZone.Dead), "too early for a core and the dead");
            foreach (var l in new[] { off, early })
                Assert.IsTrue(l.Rooms.Where(r => r.Claim == BriefClaim.Charging).All(r => l.IsChargingRoom(r.Id)), "the robots still take their rooms");
        }

        /// <summary>The distance from a point to a segment.</summary>
        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        [Test]
        public void EveryRoomIsReachedFromTheLobby()
        {
            foreach (var (spec, l) in Houses())
            {
                var seen = new HashSet<int> { l.LobbyRoom };
                var queue = new Queue<int>();
                queue.Enqueue(l.LobbyRoom);
                while (queue.Count > 0)
                    foreach (int n in Neighbours(l, queue.Dequeue()))
                        if (seen.Add(n)) queue.Enqueue(n);
                var lost = l.Rooms.Where(r => r.Id != l.HiddenRoom && !seen.Contains(r.Id)).Select(r => $"{r.Type} {r.Area:0} m² floor {r.Floor}").ToList();
                Assert.IsEmpty(lost, $"hospital {spec.Seed}: rooms out of reach");
                Assert.AreEqual(HouseKind.Hospital, l.Kind, $"hospital {spec.Seed}");
                Assert.AreEqual(HospitalBrief.Of(spec.Seed, Settings).Floors, l.Floors, $"hospital {spec.Seed}: the brief's floors");
            }
        }

        [Test]
        public void TheFloorsAreJoinedByStairsInTheirHalls()
        {
            foreach (var (spec, l) in Houses())
            {
                for (int f = 0; f + 1 < l.Floors; f++)
                    Assert.GreaterOrEqual(l.Stairs.Count(s => s.Floor == f), 2, $"hospital {spec.Seed}: stairs up from floor {f}");
                foreach (var s in l.Stairs)
                {
                    Assert.AreEqual(RoomType.Hall, l.Plan.Rooms[s.Room].Type, $"hospital {spec.Seed}: a stair in a hall");
                    // its two ends on its halls' free floor (not against a wall, not on a stair), and no stair starting where
                    // the one below comes up through the slab
                    var (bottom, top) = LevelLayout.StairEnds(s);
                    Assert.AreEqual(s.Room, l.Plan.SpaceAt(s.Floor, new Vector2(bottom.x, bottom.z)), $"hospital {spec.Seed}: stair {s.Floor}'s foot off its hall");
                    Assert.AreEqual(s.RoomAbove, l.Plan.SpaceAt(s.Floor + 1, new Vector2(top.x, top.z)), $"hospital {spec.Seed}: stair {s.Floor}'s head off its hall");
                    foreach (var o in l.Stairs)
                    {
                        if (o.Floor == s.Floor + 1)
                            Assert.IsFalse(StairHoles.StairArea(o, -0.05f).Overlaps(StairHoles.HoleOf(s)), $"hospital {spec.Seed}: stair {o.Floor} over the hole of stair {s.Floor}");
                        if (o.Floor == s.Floor && !o.Equals(s))
                        {
                            Assert.IsFalse(StairHoles.StairArea(o, 0f).Contains(new Vector2(bottom.x, bottom.z)), $"hospital {spec.Seed}: stair {s.Floor}'s foot on another stair");
                        }
                        if (o.Floor == s.Floor + 1)
                            Assert.IsFalse(StairHoles.StairArea(o, 0f).Contains(new Vector2(top.x, top.z)), $"hospital {spec.Seed}: stair {s.Floor}'s head on the next stair");
                    }
                    var a = StairHoles.StairArea(s, -0.1f);
                    for (float x = a.xMin; x <= a.xMax; x += 0.5f)
                        for (float z = a.yMin; z <= a.yMax; z += 0.5f)
                        {
                            Assert.AreEqual(s.Room, l.Plan.SpaceAt(s.Floor, new Vector2(x, z)), $"hospital {spec.Seed}: stair {s.Floor} at {x},{z}");
                            Assert.AreEqual(s.RoomAbove, l.Plan.SpaceAt(s.Floor + 1, new Vector2(x, z)), $"hospital {spec.Seed}: arrival {s.Floor + 1} at {x},{z}");
                        }
                }
            }
        }

        [Test]
        public void TheLiftsOpenOntoCorridorsAndTheMainDoorsIntoTheLobby()
        {
            foreach (var (spec, l) in Houses())
            {
                var plan = l.Plan;
                Assert.GreaterOrEqual(plan.Lifts.Count, 1, $"hospital {spec.Seed}: lifts");
                Assert.IsTrue(LiftPlanner.LandingsOpen(plan), $"hospital {spec.Seed}: a lift opens into no corridor");
                for (int f = 0; f < l.Floors; f++)
                    Assert.AreEqual(plan.Lifts.Count, plan.Openings.Count(o => o.Kind == EdgeType.Lift && plan.Walls[o.Wall].Floor == f), $"hospital {spec.Seed} floor {f}: lift doors");
                var main = plan.Openings.Where(o => o.Street == StreetDoor.Main).ToList();
                Assert.IsNotEmpty(main, $"hospital {spec.Seed}: no main door");
                foreach (var o in main) Assert.AreEqual(l.LobbyRoom, Mathf.Max(plan.Walls[o.Wall].RoomA, plan.Walls[o.Wall].RoomB), $"hospital {spec.Seed}: the main door not the lobby's");
            }
        }

        [Test]
        public void TheRoomsAreTheBriefsInTheirDepartments()
        {
            foreach (var (spec, l) in Houses())
            {
                var brief = HospitalBrief.Of(spec.Seed, Settings);
                for (int f = 0; f < l.Floors; f++)
                {
                    var rooms = l.Rooms.Where(r => r.Floor == f && r.Type is not (RoomType.Corridor or RoomType.Hall or RoomType.Lobby)).ToList();
                    foreach (var unit in brief.Departments.Where(d => d.Floor == f).Select(d => d.Unit).Distinct())
                    {
                        int want = brief.Departments.Where(d => d.Floor == f && d.Unit == unit).Sum(d => d.Rooms.Count);
                        Assert.GreaterOrEqual(rooms.Count(r => r.Unit == unit), want, $"hospital {spec.Seed} floor {f}: {unit}'s rooms");
                    }
                    Assert.IsTrue(rooms.All(r => r.Unit != HospitalUnit.None), $"hospital {spec.Seed} floor {f}: a room of no department");
                    Assert.AreEqual(1, l.Rooms.Count(r => r.Floor == f && r.Type == RoomType.Corridor), $"hospital {spec.Seed} floor {f}: one corridor network");
                    foreach (var r in l.Rooms.Where(r => r.Floor == f))
                    {
                        Assert.Greater(r.Area, 5f, $"hospital {spec.Seed} floor {f}: {r.Type} too small");
                        Assert.AreEqual(r, l.Plan.RoomAt(r.Center), $"hospital {spec.Seed} floor {f}: {r.Type}'s centre outside it");
                    }
                }
                foreach (var o in l.Plan.Openings.Where(o => o.Kind != EdgeType.Open))
                {
                    var w = l.Plan.Walls[o.Wall];
                    Assert.IsTrue(o.At - o.Width / 2f >= 0.2f - 1e-3f && o.At + o.Width / 2f <= w.Length - 0.2f + 1e-3f, $"hospital {spec.Seed}: a {o.Kind} off its wall");
                }
            }
        }

        /// <summary>What the plate says is behind the door: a clinic's recovery room has its recliners (the core's machines took their places: pictures of 2026-12-29), a hospital's ward a bed.</summary>
        [Test]
        public void AWardHasItsBedsAndARecoveryRoomItsRecliners()
        {
            var bare = new List<string>();
            int wards = 0, recoveries = 0;
            foreach (var (spec, l) in Houses())
            {
                bool clinic = ClinicRooms.SpecialtyOf(l.Seed) != HospitalSpecialty.General;
                foreach (var r in l.Plan.Rooms.Where(r => r.Type == RoomType.Ward && r.Id != l.VaultRoom))
                {
                    if (clinic) recoveries++; else wards++;
                    if (l.Props.Any(p => p.Kind == (clinic ? PropKind.RecoveryRecliner : PropKind.HospitalBed) && l.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == r.Id)) continue;
                    var line = $"hospital {spec.Seed}: {r.Type} {r.Id} on floor {r.Floor}, {r.Bounds.width} x {r.Bounds.height} m, claim {r.Claim}, zone {l.ZoneOf(r.Id)}, doors {l.Doorways.Count(d => d.RoomA == r.Id || d.RoomB == r.Id)}";
                    if (clinic) Assert.Fail(line + ": no recliner");
                    bare.Add(line);
                }
            }
            Assert.Greater(recoveries, 0, "recovery rooms");
            TestContext.WriteLine($"{bare.Count} of {wards} wards without a bed\n" + string.Join("\n", bare));
            Assert.LessOrEqual(bare.Count, wards * 0.02f, $"of {wards} wards without a bed:\n" + string.Join("\n", bare));
        }

        /// <summary>User, 2026-12-29: a room's number and purpose are at its door. Every room behind a door off a corridor has them, one number a room, on a built wall.</summary>
        [Test]
        public void EveryRoomIsNumberedAndNamedAtItsDoor()
        {
            int all = 0, over = 0, staff = 0;
            foreach (var (spec, l) in Houses())
            {
                string name = $"hospital {spec.Seed}";
                var plates = RoomPlates.Of(l);
                for (int i = 0; i < l.AutoDoors.Count; i++)
                {
                    var d = l.DoorwayOf(i);
                    if (d.Exterior || d.RoomA < 0 || d.RoomB < 0 || i == l.StorageDoor || i == l.VaultDoor) continue;
                    var (a, b) = (l.Plan.Rooms[d.RoomA], l.Plan.Rooms[d.RoomB]);
                    if (RoomPlates.Public(a) == RoomPlates.Public(b)) continue;
                    var room = RoomPlates.Public(a) ? b : a;
                    if (room.Id != l.HiddenRoom) Assert.IsTrue(plates.Any(p => p.Room == room.Id && (p.Position - d.Position).magnitude < 3f), $"{name}: no plate by the {room.Type}'s door at {d.Position}");
                }
                Assert.IsFalse(plates.Any(p => p.Room == l.HiddenRoom), $"{name}: the hidden room is named");
                foreach (var r in plates.GroupBy(p => p.Room)) Assert.AreEqual(1, r.Select(p => p.Number).Distinct().Count(), $"{name}: room {r.Key} has two numbers");
                foreach (var f in plates.GroupBy(p => p.Floor))
                {
                    // from x01 on, none left out, a department's rooms one after another
                    var rooms = f.GroupBy(p => p.Number).OrderBy(g => g.Key).Select(g => g.First()).ToList();
                    int first = (f.Key - l.Plan.Ground + 1) * 100 + 1;
                    CollectionAssert.AreEqual(Enumerable.Range(first, rooms.Count), rooms.Select(p => p.Number), $"{name} floor {f.Key}: numbers");
                    int runs = 1 + Enumerable.Range(1, rooms.Count - 1).Count(i => rooms[i].Unit != rooms[i - 1].Unit);
                    Assert.AreEqual(rooms.Select(p => p.Unit).Distinct().Count(), runs, $"{name} floor {f.Key}: a department's numbers apart");
                }
                bool clinic = ClinicRooms.SpecialtyOf(l.Seed) != HospitalSpecialty.General;
                foreach (var p in plates)
                {
                    all++;
                    if (p.Over) over++;
                    if (p.Title == "staffonly") staff++;
                    CollectionAssert.Contains(RoomTitles.All, p.Title, name);
                    if (clinic) Assert.IsFalse(p.Title is "ward" or "icu" or "morgue" or "nurses", $"{name}: a clinic's {p.Title}");
                    var at = new Vector2(p.Position.x, p.Position.z) - new Vector2(p.Facing.x, p.Facing.z) * (LevelMetrics.WallThickness / 2f);
                    Assert.IsTrue(l.Plan.Walls.Any(w => w.Floor == p.Floor && Vector2.Dot(at - w.A, w.Dir) is var t && t > 0f && t < w.Length && (w.A + w.Dir * t - at).magnitude < 0.05f), $"{name}: plate {p.Number} off its wall");
                }
                foreach (var p in plates)
                    foreach (var q in plates)
                        if (p.Position != q.Position && Vector3.Dot(p.Facing, q.Facing) > 0.9f) Assert.Greater((p.Position - q.Position).magnitude, RoomPlates.HalfWidth * 1.9f, $"{name}: plates {p.Number} and {q.Number} overlap");
            }
            Assert.Greater(all, Count * 20, "plates");
            Assert.Less(over, all * 0.25f, $"{over} of {all} plates over their doors");
            Assert.Less(staff, all * 0.15f, $"{staff} of {all} rooms are only «staff only»");
        }
    }
}
