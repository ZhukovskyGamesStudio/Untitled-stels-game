using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The team's bunker in the camp's hall (<see cref="CampPlan"/>, Docs/BunkerCamp.md): an old building of nine rooms on
    /// the hall's cells — each with its floor and ceiling, outer walls round them, its front over the blast gates, the hall's
    /// sewer tiles only in the car's bay — partitions on the cell lines with wide openings, only the washroom behind a door;
    /// the class and the start item picked in one room beside the airlock; every station in its room, used at its front with
    /// its notice on a wall, every player's bed in the bunkroom, every part and piece of every level and stage on its room's
    /// floor, clear of the walls, the beds, the stands and each other.
    /// </summary>
    public class BunkerLayoutTests
    {
        static readonly CampPlan Plan = CampPlan.Make(0f);
        const float Slack = 0.025f, StandRadius = 0.5f;
        /// <summary>A notice's half width along its wall and how far it reaches into the room (CampStand's prefab: 1.12 m wide).</summary>
        const float NoticeHalf = 0.56f, NoticeDepth = 0.3f;

        static readonly Dictionary<CampBuilding, CampRoom> RoomOf = new()
        {
            [CampBuilding.Hr] = CampRoom.Outfitting, [CampBuilding.Storehouse] = CampRoom.Outfitting,
            [CampBuilding.Barracks] = CampRoom.Quarters, [CampBuilding.Reactor] = CampRoom.Generator,
            [CampBuilding.Radio] = CampRoom.Outfitting,
        };

        static Vector2 G(Vector3 at) => new(at.x, at.z);

        static bool Overlap(Rect a, Rect b, float slack = Slack) =>
            a.xMin < b.xMax - slack && b.xMin < a.xMax - slack && a.yMin < b.yMax - slack && b.yMin < a.yMax - slack;

        static bool Within(Rect inner, Rect outer, float slack = Slack) =>
            inner.xMin >= outer.xMin - slack && inner.xMax <= outer.xMax + slack && inner.yMin >= outer.yMin - slack && inner.yMax <= outer.yMax + slack;

        static float Distance(Vector2 c, Rect r)
        {
            float dx = Mathf.Max(r.xMin - c.x, 0f, c.x - r.xMax), dy = Mathf.Max(r.yMin - c.y, 0f, c.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>A station's parts at a level on the hall's ground: (kind, footprint).</summary>
        static IEnumerable<(CampPieceKind kind, Rect ground)> Station(CampBuilding b, int level)
        {
            var (_, at, yaw) = Plan.Buildings.Single(x => x.building == b);
            var q = Quaternion.Euler(0f, yaw, 0f);
            foreach (var part in CampPlan.StationParts(b, level))
            {
                var fp = CampPlan.Footprint(part.Kind);
                if (fp.width <= 0f) continue;
                yield return (part.Kind, CampPlan.Ground(fp, at + q * part.At, yaw + part.Yaw));
            }
        }

        static readonly HashSet<CampPieceKind> Bays = new() { CampPieceKind.RigBare, CampPieceKind.RigBench, CampPieceKind.RigKeyboard, CampPieceKind.RigDock };

        static int Max(CampBuilding b) => MetaRules.MaxLevel(b);

        static IEnumerable<CampPiece> Shown(int stage) => Plan.Pieces.Where(x => x.Shown(stage));

        /// <summary>The partition (if any) on the line between two neighbouring rooms, at a stage.</summary>
        static CampPiece? WallBetween(CampRoom a, CampRoom b, int stage)
        {
            var ca = SewerHall.CellCentre(CampPlan.Cell(a));
            var cb = SewerHall.CellCentre(CampPlan.Cell(b));
            var mid = new Vector2((ca.x + cb.x) / 2f, (ca.z + cb.z) / 2f);
            foreach (var x in Shown(stage))
                if (CampPlan.IsWall(x.Kind) && Vector2.Distance(G(x.At), mid) < 0.01f) return x;
            return null;
        }

        static bool Neighbours(CampRoom a, CampRoom b)
        {
            var d = CampPlan.Cell(a) - CampPlan.Cell(b);
            return Mathf.Abs(d.x) + Mathf.Abs(d.y) == 1;
        }

        [Test]
        public void EveryLineBetweenTwoRoomsHasOnePartitionAndItsOpeningFacesAcrossIt()
        {
            var rooms = System.Enum.GetValues(typeof(CampRoom)).Cast<CampRoom>().ToList();
            for (int stage = 0; stage < CampPlan.Stages; stage++)
            {
                var walls = Shown(stage).Where(x => CampPlan.IsWall(x.Kind)).ToList();
                int lines = 0;
                foreach (var a in rooms)
                    foreach (var b in rooms.Where(b => b > a && Neighbours(a, b)))
                    {
                        lines++;
                        var w = WallBetween(a, b, stage);
                        Assert.IsTrue(w.HasValue, $"stage {stage}: a partition between {a} and {b}");
                        var along = Quaternion.Euler(0f, w.Value.Yaw, 0f) * Vector3.right;
                        var across = SewerHall.CellCentre(CampPlan.Cell(b)) - SewerHall.CellCentre(CampPlan.Cell(a));
                        Assert.Less(Mathf.Abs(Vector3.Dot(along, across.normalized)), 0.01f, $"{a} | {b}: it runs along the line, its opening across");
                    }
                Assert.AreEqual(lines, walls.Count, $"stage {stage}: one partition a line, no more");
                Assert.AreEqual(12, lines);
            }
        }

        [Test]
        public void EveryRoomIsReachedFromTheAirlockAndTheWashroomOnlyThroughItsDoorOnceItIsOpen()
        {
            var rooms = System.Enum.GetValues(typeof(CampRoom)).Cast<CampRoom>().ToList();
            for (int stage = 0; stage < CampPlan.Stages; stage++)
            {
                var reached = new HashSet<CampRoom> { CampRoom.Airlock };
                var open = new Queue<CampRoom>(reached);
                while (open.Count > 0)
                {
                    var a = open.Dequeue();
                    foreach (var b in rooms.Where(b => Neighbours(a, b) && !reached.Contains(b)))
                        if (CampPlan.Passage(WallBetween(a, b, stage).Value.Kind) > 0f) { reached.Add(b); open.Enqueue(b); }
                }
                foreach (var r in rooms.Where(r => r != CampRoom.Washroom)) Assert.IsTrue(reached.Contains(r), $"stage {stage}: {r} reached");
                Assert.AreEqual(stage >= CampPlan.WashroomFrom, reached.Contains(CampRoom.Washroom), $"stage {stage}: the washroom opens at its stage");
            }
            foreach (var b in rooms.Where(b => Neighbours(CampRoom.Washroom, b)))
            {
                var w = WallBetween(CampRoom.Washroom, b, CampPlan.Stages - 1).Value;
                if (b == CampRoom.Generator) Assert.AreEqual(CampPieceKind.WallWashroomOpen, w.Kind, "its one door, from the generator room");
                else Assert.AreEqual(0f, CampPlan.Passage(w.Kind), $"no way into the washroom from {b}");
            }
            Assert.Less(CampPlan.DoorWidth, CampPlan.OpeningWidth);
            Assert.That(CampPlan.OpeningWidth, Is.GreaterThanOrEqualTo(3f), "the wide doorways the user asked for");
        }

        /// <summary>A notice's ground: along its wall, <see cref="NoticeDepth"/> out from it into the room.</summary>
        static Rect NoticeGround(Pose notice)
        {
            var face = notice.rotation * Vector3.forward;
            return CampPlan.Ground(Rect.MinMaxRect(-NoticeHalf, 0f, NoticeHalf, NoticeDepth), notice.position, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg);
        }

        [Test]
        public void EveryStationIsInItsRoomUsedAtItsFrontWithItsNoticeOnAWallBesideIt()
        {
            Assert.AreEqual(MetaProgress.BuildingCount, Plan.Buildings.Count);
            Assert.AreEqual(MetaProgress.BuildingCount, Plan.Stands.Count);
            foreach (var (b, at, _) in Plan.Buildings)
            {
                var floor = CampPlan.Floor(RoomOf[b]);
                Assert.AreEqual(RoomOf[b], CampPlan.RoomAt(G(at)), $"{b}: its plot in its room");
                var stand = Plan.Stands.Single(s => s.Building == b);
                var use = G(stand.At);
                Assert.IsTrue(floor.Contains(use), $"{b}: used from its room's floor");
                // the notice: on a wall (just behind it no floor, before it the room), its paper clear of the station
                var face = stand.Notice.rotation * Vector3.forward;
                Assert.AreEqual(RoomOf[b], CampPlan.RoomAt(G(stand.Notice.position + face * 0.5f)), $"{b}: its notice faces into its room");
                Assert.IsTrue(floor.Contains(G(stand.Notice.position + face * 0.5f)), $"{b}: its notice faces the floor");
                Assert.IsFalse(floor.Contains(G(stand.Notice.position - face * 0.1f)), $"{b}: its notice on a wall");
                Assert.That(stand.Notice.position.y, Is.InRange(1.3f, 1.8f), $"{b}: its notice at eye height");
                var paper = NoticeGround(stand.Notice);
                Assert.IsTrue(Within(paper, floor, 0.12f), $"{b}: its notice within its room's wall");
                float nearest = float.MaxValue;
                for (int level = 0; level <= Max(b); level++)
                    foreach (var (kind, ground) in Station(b, level))
                    {
                        string where = $"{b} {level}: {kind}@{ground}";
                        Assert.IsTrue(Within(ground, floor), where + ": on its room's floor");
                        Assert.IsFalse(Overlap(ground, paper), where + ": its notice clear of it");
                        if (level > 0) Assert.IsFalse(ground.Contains(use), where + ": its use point not inside it"); // (a station is used once built)
                        if (level == Max(b)) nearest = Mathf.Min(nearest, Distance(use, ground));
                    }
                if (MetaRules.HasSheet(b)) Assert.Less(nearest, 0.5f, $"{b}: used right at its station");
            }
        }

        [Test]
        public void TheClassAndTheStartItemArePickedInOneRoomBesideTheAirlock()
        {
            var pickers = Plan.Buildings.Where(x => MetaRules.PickCount(x.building) > 0).ToList();
            Assert.AreEqual(3, pickers.Count, "the crew rig, the dispenser and the radio station");
            foreach (var (b, at, _) in pickers) Assert.AreEqual(CampRoom.Outfitting, CampPlan.RoomAt(G(at)), $"{b}: in the outfitting room");
            Assert.IsTrue(Neighbours(CampRoom.Outfitting, CampRoom.Airlock), "beside the airlock");
            for (int stage = 0; stage < CampPlan.Stages; stage++)
                Assert.Greater(CampPlan.Passage(WallBetween(CampRoom.Outfitting, CampRoom.Airlock, stage).Value.Kind), 0f, $"stage {stage}: open onto it");
            var gate = Plan.Pieces.Single(x => x.Kind == CampPieceKind.BlastGate);
            Assert.AreEqual(CampRoom.Airlock, CampPlan.RoomAt(G(gate.At) - Vector2.right * 0.5f), "the gates out of the airlock");
            // the stations' parts never in each other, at any levels
            foreach (var (one, _, _) in pickers)
                foreach (var (other, _, _) in pickers.Where(x => x.building > one))
                    for (int i = 0; i <= Max(one); i++)
                        for (int j = 0; j <= Max(other); j++)
                            foreach (var a in Station(one, i))
                                foreach (var c in Station(other, j))
                                    Assert.IsFalse(Overlap(a.ground, c.ground), $"{one} {i} {a.kind} in {other} {j} {c.kind}");
        }

        /// <summary>One lamp a room, burning at every stage, clear of the walls and with some of its light left.</summary>
        [Test]
        public void EveryRoomHasItsOwnLamp()
        {
            var lamps = Plan.Pieces.Where(x => x.Kind == CampPieceKind.Lamp).ToList();
            Assert.AreEqual(9, lamps.Count);
            foreach (CampRoom room in System.Enum.GetValues(typeof(CampRoom)))
            {
                var area = CampPlan.CellArea(room);
                var lamp = lamps.Single(l => area.Contains(G(l.At)));
                Assert.IsTrue(Within(new Rect(G(lamp.At) - Vector2.one, 2f * Vector2.one), area), $"{room}: a metre off its walls");
                Assert.That(lamp.Dim, Is.InRange(0f, 0.6f), $"{room}");
                for (int stage = 0; stage < CampPlan.Stages; stage++) Assert.IsTrue(lamp.Shown(stage), $"{room} at stage {stage}");
            }
        }

        [Test]
        public void TheBuildingHasAFloorAndACeilingInEveryRoomOuterWallsRoundItAndItsFrontOverTheGates()
        {
            var rooms = System.Enum.GetValues(typeof(CampRoom)).Cast<CampRoom>().ToList();
            foreach (var r in rooms)
            {
                var m = G(SewerHall.CellCentre(CampPlan.Cell(r)));
                foreach (var kind in new[] { CampPieceKind.Floor, CampPieceKind.Ceiling })
                {
                    var here = Plan.Pieces.Where(x => x.Kind == kind && Vector2.Distance(G(x.At), m) < 0.01f).ToList();
                    Assert.AreEqual(1, here.Count, $"{r}: one {kind}");
                    Assert.IsTrue(here[0].From == 0 && here[0].Until == CampPlan.Stages, $"{r}: its {kind} always");
                }
            }
            // the outer walls: on every side of the building but the gates', each facing into its room
            var walls = Plan.Pieces.Where(x => x.Kind == CampPieceKind.OuterWall).ToList();
            int sides = 2 * (SewerHall.CampLength + SewerHall.CampWidth) - 1;
            Assert.AreEqual(sides, walls.Count, "every outer side but the gates'");
            var inside = CampPlan.Inside;
            foreach (var w in walls)
            {
                var at = G(w.At);
                bool onEdge = Mathf.Abs(at.x - inside.xMin) < 0.01f || Mathf.Abs(at.x - inside.xMax) < 0.01f
                    || Mathf.Abs(at.y - inside.yMin) < 0.01f || Mathf.Abs(at.y - inside.yMax) < 0.01f;
                Assert.IsTrue(onEdge, $"{at}: on the building's edge");
                var face = Quaternion.Euler(0f, w.Yaw, 0f) * Vector3.forward;
                Assert.IsTrue(inside.Contains(at + G(face) * 0.5f), $"{at}: its face into the building");
                Assert.IsFalse(inside.Contains(at - G(face) * 0.1f), $"{at}: its concrete outside");
                Assert.IsTrue(w.From == 0 && w.Until == CampPlan.Stages);
            }
            Assert.AreEqual(walls.Count, walls.Select(w => G(w.At)).Distinct().Count(), "one wall a side");
            var gate = Plan.Pieces.Single(x => x.Kind == CampPieceKind.BlastGate);
            var front = Plan.Pieces.Single(x => x.Kind == CampPieceKind.Front);
            Assert.AreEqual(G(gate.At), G(front.At), "the front over the gates");
            Assert.AreEqual(gate.Yaw, front.Yaw, 1e-3f);
            Assert.IsFalse(walls.Any(w => Vector2.Distance(G(w.At), G(gate.At)) < 1f), "no wall where the gates are");
            Assert.AreEqual(inside.xMax + CampPlan.WallHalf * 2f, gate.At.x, 1e-3f, "the gates in the middle of the outer wall's 0.4 m");
        }

        [Test]
        public void TheHallsSewerTilesStandOnlyInTheCarsBay()
        {
            var hall = SewerHall.MakeCamp(new System.Random(5));
            int bay = 0;
            foreach (var c in hall.Ordered)
            {
                bool inBuilding = c.x < SewerHall.CampLength;
                Assert.AreEqual(!inBuilding, CampPlan.SewerCell(c), $"{c}");
                if (!inBuilding) bay++;
            }
            Assert.AreEqual(SewerHall.CampBay, bay, "the bay's cells keep their tiles");
            foreach (var v in hall.Columns)
            {
                bool touchesBay = new[] { v, v - Vector2Int.right, v - Vector2Int.up, v - Vector2Int.one }.Any(c => hall.Cells.Contains(c) && CampPlan.SewerCell(c));
                bool atFront = v.x == SewerHall.CampLength;
                Assert.AreEqual(touchesBay && !atFront, CampPlan.SewerCorner(v), $"column {v}: only round the bay past the front");
                if (CampPlan.SewerCorner(v)) Assert.Greater(SewerHall.Corner(v).x - SewerHall.ShaftHalf, CampPlan.Inside.xMax + 2f * CampPlan.WallHalf, $"column {v}: clear of the building");
            }
            Assert.GreaterOrEqual(hall.Lamps.Count(l => CampPlan.InSewer(l.position)), 2, "the bay keeps its lamps");
            foreach (var l in hall.Lamps.Where(l => !CampPlan.InSewer(l.position)))
                Assert.IsTrue(CampPlan.Inside.Contains(G(l.position)), $"{l.position}: a lamp dropped is the building's (it has its ceiling lamps)");
            foreach (var a in hall.Arches.Where(a => Mathf.Abs(a.position.x - CampPlan.Inside.xMax) < 0.05f))
                Assert.IsFalse(CampPlan.InSewer(a.position), "the arch in the front's place is dropped (the front fills the bay's end)");
        }

        [Test]
        public void AStationsPartsAtALevelDoNotStandInEachOther()
        {
            // the add-ons that fit onto another part share its place (the dispenser's, the reactor's, a bunk's curtain)
            var onto = new HashSet<CampPieceKind> { CampPieceKind.DispenserCoffee, CampPieceKind.DispenserTester, CampPieceKind.DispenserPress,
                CampPieceKind.SupplyShelf, CampPieceKind.ReactorCooling, CampPieceKind.ReactorHood, CampPieceKind.ReactorPart, CampPieceKind.BunkCurtain };
            foreach (var b in RoomOf.Keys)
                for (int level = 0; level <= Max(b); level++)
                {
                    var parts = Station(b, level).Where(x => !onto.Contains(x.kind)).ToList();
                    for (int i = 0; i < parts.Count; i++)
                        for (int j = 0; j < i; j++)
                            if (!(Bays.Contains(parts[i].kind) && Bays.Contains(parts[j].kind))) // (neighbouring bays share their uprights)
                                Assert.IsFalse(Overlap(parts[i].ground, parts[j].ground), $"{b} {level}: {parts[i].kind} in {parts[j].kind}");
                }
            Assert.IsTrue(CampPlan.StationParts(CampBuilding.Barracks, 3).Count(x => x.Kind == CampPieceKind.Bunk) > CampPlan.StationParts(CampBuilding.Barracks, 1).Count(x => x.Kind == CampPieceKind.Bunk), "more bunks");
            for (int level = 1; level <= Max(CampBuilding.Hr); level++)
                Assert.AreEqual(level, CampPlan.StationParts(CampBuilding.Hr, level).Count(x => x.Kind != CampPieceKind.RigSeat), $"a bay a class at level {level}");
        }

        [Test]
        public void ThePiecesOfEveryStageStandOnTheirRoomsFloorClearOfTheStationsTheBedsTheStandsAndEachOther()
        {
            var beds = Enumerable.Range(0, CampPlan.Seats).Select(Bed).ToList();
            var stands = Plan.Stands.Select(s => G(s.At)).ToList();
            for (int stage = 0; stage < CampPlan.Stages; stage++)
                for (int level = 0; level <= 4; level++)
                {
                    var floorPieces = Shown(stage).Where(x => CampPlan.Footprint(x.Kind).width > 0f)
                        .Select(x => (x.Kind, ground: CampPlan.Ground(CampPlan.Footprint(x.Kind), x.At, x.Yaw))).ToList();
                    Assert.Greater(floorPieces.Count, 6);
                    var parts = RoomOf.Keys.SelectMany(b => Station(b, Mathf.Min(level, Max(b)))).ToList();
                    for (int i = 0; i < floorPieces.Count; i++)
                    {
                        var (kind, ground) = floorPieces[i];
                        string where = $"stage {stage}, level {level}: {kind}@{ground}";
                        var room = CampPlan.RoomAt(ground.center);
                        Assert.IsTrue(room.HasValue && Within(ground, CampPlan.Floor(room.Value)), where + ": on one room's floor");
                        foreach (var s in stands) Assert.GreaterOrEqual(Distance(s, ground), StandRadius - Slack, where + ": clear of a stand");
                        foreach (var b in beds) Assert.IsFalse(Overlap(ground, b), where + ": clear of a bed");
                        foreach (var p in parts) Assert.IsFalse(Overlap(ground, p.ground), $"{where}: clear of the station's {p.kind}");
                        for (int j = 0; j < i; j++) Assert.IsFalse(Overlap(ground, floorPieces[j].ground), $"{where}: clear of {floorPieces[j].Kind}");
                    }
                }
            for (int stage = 1; stage < CampPlan.Stages; stage++)
                Assert.Greater(Shown(stage).Count(), Shown(stage - 1).Count() - 1, $"stage {stage}: the bunker fills up");
        }

        /// <summary>
        /// What of a room's traces is solid stands on its floor at every stage and level: not in the way through an opening,
        /// not in a bed, a stand, a station or a piece.
        /// </summary>
        [Test]
        public void TheTracesOfPeopleStandInNobodysWay()
        {
            var beds = Enumerable.Range(0, CampPlan.Seats).Select(Bed).ToList();
            int solids = 0;
            foreach (CampRoom room in System.Enum.GetValues(typeof(CampRoom)))
            {
                var m = SewerHall.CellCentre(CampPlan.Cell(room));
                var piece = Plan.Pieces.Single(x => x.Kind == (CampPieceKind)((int)CampPieceKind.TracesOperations + (int)room));
                Assert.AreEqual(room, CampPlan.RoomAt(G(piece.At)), $"{room}: its own set");
                Assert.IsTrue(piece.From == 0 && piece.Until == CampPlan.Stages && piece.Yaw == 0f, $"{room}: always, as it was modelled");
                foreach (var (local, height) in CampPlan.TraceSolids(room))
                {
                    solids++;
                    var ground = CampPlan.Ground(local, new Vector3(m.x, 0f, m.z), 0f);
                    string where = $"{room}: {local}";
                    Assert.IsTrue(Within(ground, CampPlan.Floor(room)), where + ": on its floor");
                    Assert.That(height, Is.InRange(0.2f, 1f), where);
                    // the ways through the partitions' middles, a metre deep
                    const float way = CampPlan.OpeningWidth / 2f;
                    foreach (var door in new[] { Rect.MinMaxRect(-4f, -way, -3f, way), Rect.MinMaxRect(3f, -way, 4f, way), Rect.MinMaxRect(-way, -4f, way, -3f), Rect.MinMaxRect(-way, 3f, way, 4f) })
                    {
                        var c = door.center.normalized;
                        var beyond = CampPlan.RoomAt(new Vector2(m.x + c.x * 5f, m.z + c.y * 5f));
                        if (beyond.HasValue && CampPlan.Passage(WallBetween(room, beyond.Value, CampPlan.Stages - 1).Value.Kind) > 0f)
                            Assert.IsFalse(Overlap(local, door), where + $": the way to {beyond}");
                    }
                    foreach (var s in Plan.Stands) Assert.GreaterOrEqual(Distance(G(s.At), ground), StandRadius - Slack, where + $": clear of {s.Building}'s stand");
                    foreach (var b in beds) Assert.IsFalse(Overlap(ground, b), where + ": clear of a bed");
                    for (int stage = 0; stage < CampPlan.Stages; stage++)
                        foreach (var p in Shown(stage).Where(x => CampPlan.Footprint(x.Kind).width > 0f))
                            Assert.IsFalse(Overlap(ground, CampPlan.Ground(CampPlan.Footprint(p.Kind), p.At, p.Yaw)), $"{where}: clear of {p.Kind} at stage {stage}");
                    for (int level = 0; level <= 4; level++)
                        foreach (var b in RoomOf.Keys)
                            foreach (var (kind, part) in Station(b, Mathf.Min(level, Max(b))))
                                Assert.IsFalse(Overlap(ground, part), $"{where}: clear of {b}'s {kind}");
                }
            }
            Assert.Greater(solids, 6);
        }

        static Rect Bed(int i) => CampPlan.Ground(CampPlan.BedFootprint, Plan.Beds[i].at, Plan.Beds[i].yaw);

        [Test]
        public void EveryPlayerHasABedInTheBunkroomTheirBackToAWallAndRoomBeforeIt()
        {
            var floor = CampPlan.Floor(CampRoom.Bunkroom);
            Assert.AreEqual(CampPlan.Seats, Plan.Beds.Count, "a bed a player");
            for (int i = 0; i < CampPlan.Seats; i++)
            {
                var bed = Bed(i);
                Assert.IsTrue(Within(bed, floor), $"bed {i} on the bunkroom's floor");
                for (int o = 0; o < i; o++) Assert.IsFalse(Overlap(bed, Bed(o)), $"bed {i} clear of bed {o}");
                var front = G(Plan.BedFront(i));
                var back = G(Plan.Beds[i].at) - front * 0.62f;
                Assert.IsFalse(floor.Contains(back), $"bed {i}: its back to a wall");
                var (sit, sitYaw) = Plan.Seat(i);
                Assert.IsTrue(bed.Contains(G(sit)), $"bed {i}: one sits on it");
                Assert.AreEqual(Plan.Beds[i].yaw, sitYaw, 1e-3f, $"bed {i}: sitting facing out");
                var (up, upYaw) = Plan.StandBy(i);
                Assert.IsTrue(floor.Contains(G(up)), $"bed {i}: one comes in and gets up in the room");
                Assert.AreEqual(Plan.Beds[i].yaw, upYaw, 1e-3f);
                for (int o = 0; o < CampPlan.Seats; o++)
                    Assert.Greater(Distance(G(up), Bed(o)), 0.3f, $"bed {i}: one stands clear of bed {o}");
                for (int o = 0; o < i; o++)
                    Assert.Greater(Vector2.Distance(G(up), G(Plan.StandBy(o).at)), 0.9f, $"bed {i}: room from bed {o}'s player as both come in");
                // the start screen's camera, out in the room before the sitter: on the floor, no bed in its way
                var (cam, _) = PickingRules.Camera(sit, Plan.BedFront(i));
                Assert.IsTrue(floor.Contains(G(cam)), $"bed {i}: the camera in the room");
                for (int o = 0; o < CampPlan.Seats; o++)
                    if (o != i) Assert.IsFalse(Bed(o).Contains(G(cam)), $"bed {i}: the camera not over bed {o}");
            }
            Assert.IsFalse(Plan.Pieces.Any(x => CampPlan.Footprint(x.Kind).width > 0f && CampPlan.RoomAt(G(x.At)) == CampRoom.Bunkroom),
                "the bunkroom holds only the beds");
        }

        [Test]
        public void TheCommonRoomKeepsTheStoveTheRugAndOldSeatsClearOfItsOpenings()
        {
            var floor = CampPlan.Floor(CampRoom.Common);
            var stove = Plan.Pieces.Single(x => x.Kind == CampPieceKind.Stove);
            Assert.AreEqual(0, stove.From, "the stove from the start");
            Assert.AreEqual(CampRoom.Common, CampPlan.RoomAt(G(stove.At)));
            Assert.AreEqual(1, Plan.Pieces.Count(x => x.Kind == CampPieceKind.Rug && CampPlan.RoomAt(G(x.At)) == CampRoom.Common && x.From == 0), "the rug from the start");
            foreach (var kind in new[] { CampPieceKind.SeatSofa, CampPieceKind.SeatCar, CampPieceKind.SeatTyres })
            {
                var seat = Plan.Pieces.Single(x => x.Kind == kind);
                var ground = CampPlan.Ground(CampPlan.Footprint(kind), seat.At, seat.Yaw);
                Assert.IsTrue(Within(ground, floor), $"{kind} in the common room");
                // an opening is 3.2 m wide in the middle of a partition: a seat keeps 1 m of floor before it clear
                var m = G(SewerHall.CellCentre(CampPlan.Cell(CampRoom.Common)));
                foreach (var side in new[] { Vector2.right, Vector2.left, Vector2.down })
                {
                    var gap = side.x != 0f
                        ? Rect.MinMaxRect(Mathf.Min(m.x + side.x * 4f, m.x + side.x * 3f), m.y - 1.6f, Mathf.Max(m.x + side.x * 4f, m.x + side.x * 3f), m.y + 1.6f)
                        : Rect.MinMaxRect(m.x - 1.6f, m.y - 4f, m.x + 1.6f, m.y - 3f);
                    Assert.IsFalse(Overlap(ground, gap), $"{kind} before the opening {side}");
                }
            }
        }

        [Test]
        public void TheAiTerminalAndTheBoardAreInTheOperationsRoomWithRoomInFront()
        {
            var floor = CampPlan.Floor(CampRoom.Operations);
            var chief = G(Plan.Chief.position);
            Assert.AreEqual(CampRoom.Operations, CampPlan.RoomAt(chief));
            var front = Plan.Chief.rotation * Vector3.forward;
            Assert.IsFalse(floor.Contains(G(Plan.Chief.position - front * 0.6f)), "its back against a wall");
            // a player's place before the console: 1.2 m of free floor
            var before = CampPlan.Ground(Rect.MinMaxRect(-0.6f, 1.0f, 0.6f, 2.2f), Plan.Chief.position, Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg);
            Assert.IsTrue(Within(before, floor), "the floor before it in the room");
            for (int stage = 0; stage < CampPlan.Stages; stage++)
                foreach (var x in Shown(stage).Where(x => CampPlan.Footprint(x.Kind).width > 0f))
                    Assert.IsFalse(Overlap(before, CampPlan.Ground(CampPlan.Footprint(x.Kind), x.At, x.Yaw)), $"stage {stage}: {x.Kind} before the terminal");
            Assert.AreEqual(CampRoom.Operations, CampPlan.RoomAt(G(Plan.Board.position)));
            var face = Plan.Board.rotation * Vector3.forward;
            Assert.IsTrue(floor.Contains(G(Plan.Board.position + face * 1.5f)), "its face into the room");
            Assert.IsFalse(floor.Contains(G(Plan.Board.position - face * 0.1f)), "on a wall");
        }

        [Test]
        public void TheRescuedComeWithTheBarracksLevelAndStandInTheQuarters()
        {
            var floor = CampPlan.Floor(CampRoom.Quarters);
            Assert.GreaterOrEqual(Plan.Residents.Count, 2);
            for (int level = 0; level <= Max(CampBuilding.Barracks); level++)
            {
                var shown = Plan.Residents.Where(r => r.Shown(_ => level)).ToList();
                Assert.AreEqual(level == 0 ? 0 : Plan.Residents.Count(r => r.Level <= level), shown.Count);
                foreach (var r in shown)
                {
                    var at = G(r.Pose.position);
                    Assert.IsTrue(floor.Contains(at), "in the quarters");
                    foreach (var (kind, ground) in Station(CampBuilding.Barracks, level)) Assert.GreaterOrEqual(Distance(at, ground), 0.35f, $"level {level}: clear of the {kind}");
                    foreach (var s in Plan.Stands) Assert.GreaterOrEqual(Vector2.Distance(at, G(s.At)), StandRadius + 0.35f, "clear of the stand");
                }
            }
        }
    }
}
