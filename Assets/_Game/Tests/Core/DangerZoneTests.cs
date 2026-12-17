using System.Linq;
using NUnit.Framework;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>The danger zones of a house (<see cref="DangerZones"/>): the way out, who stands where, where the traps are.</summary>
    public class DangerZoneTests
    {
        const int Houses = 24;

        [Test]
        public void TheWayOutNeverCrossesARedRoom()
        {
            foreach (var l in TestHouses.Corpus(Houses))
            {
                Assert.IsNotNull(l.Zones, $"seed {l.Seed}: zones");
                Assert.AreEqual(l.Plan.Rooms.Count, l.Zones.Length);
                Assert.AreEqual(DangerZone.Green, l.ZoneOf(l.EntryRoom), $"seed {l.Seed}: the team arrives in a green room");
                Assert.AreNotEqual(DangerZone.Red, l.ZoneOf(l.ExitRoom), $"seed {l.Seed}: the exit is not red");
                Assert.IsTrue(DangerZones.WayOutAvoidsRed(l), $"seed {l.Seed} house {l.LevelIndex}: the exit is reached without a red room");
            }
        }

        [Test]
        public void EveryKindOfHouseHasAWayOutPastTheRedRooms()
        {
            foreach (var (kind, level, l) in TestHouses.Kinds(3))
                Assert.IsTrue(DangerZones.WayOutAvoidsRed(l), $"{kind} at house {level}");
        }

        [Test]
        public void HousesHaveAllThreeZones()
        {
            int withRed = 0, withYellow = 0;
            var houses = TestHouses.Corpus(Houses);
            foreach (var l in houses)
            {
                if (l.Zones.Contains(DangerZone.Red)) withRed++;
                if (l.Zones.Contains(DangerZone.Yellow)) withYellow++;
                foreach (var r in l.Plan.Rooms)
                    if (RoomTraits.Circulation(r.Type)) Assert.AreNotEqual(DangerZone.Red, l.ZoneOf(r.Id), $"seed {l.Seed}: a corridor is never red");
            }
            Assert.GreaterOrEqual(withRed, houses.Count * 3 / 4, "most houses have red rooms");
            Assert.AreEqual(houses.Count, withYellow, "every house has yellow rooms");
        }

        [Test]
        public void TheMainJobIsNeverInAGreenRoom()
        {
            foreach (var l in TestHouses.Corpus(Houses))
                if (l.VaultRoom >= 0) Assert.AreNotEqual(DangerZone.Green, l.ZoneOf(l.VaultRoom), $"seed {l.Seed}");
        }

        [Test]
        public void ZonesAreTheSameForTheSameSeed()
        {
            var (seed, level, players) = TestHouses.CorpusKey(4);
            var a = TestHouses.Make(seed, level, players: players);
            var b = LevelGenerator.Generate(seed, level, players: players);
            CollectionAssert.AreEqual(a.Zones, b.Zones);
        }

        [Test]
        public void FightersDoNotStartInGreenRooms()
        {
            int staff = 0, fighters = 0;
            foreach (var l in TestHouses.Corpus(Houses))
                foreach (var r in l.RobotSpawns)
                {
                    if (RobotRoster.IsDevice(r.Kind) || r.Docked) continue; // (docked guards rest in the charging room, wherever it is)
                    if (RobotRoster.KeepsBay(r.Kind)) continue; // (the nurse keeps a room with beds: a green one only where no other has them)
                    var zone = l.ZoneAt(r.Position);
                    var own = RobotRoster.ZoneOf(r.Kind);
                    if (zone != DangerZone.Green) continue;
                    if (own == DangerZone.Green) staff++;
                    else fighters++;
                }
            Assert.Greater(staff, 0, "the green rooms have their staff");
            // (a kind a house introduces is shown even where no room is dangerous enough: next to none)
            Assert.LessOrEqual(fighters, staff / 10, $"robots of the yellow and red zones in green rooms: {fighters} against {staff} of the staff");
        }

        [Test]
        public void TheGreenRoomsAreBusyWithTheirStaff()
        {
            // a robot of the staff per so many m² of green floor (SecuritySettings.GreenPer1000): the living part looks worked in
            var s = new SecuritySettings();
            float area = 0f;
            int staff = 0;
            foreach (var l in TestHouses.Corpus(Houses))
            {
                foreach (var r in l.Rooms)
                    if (l.ZoneOf(r.Id) == DangerZone.Green) area += r.Area;
                foreach (var r in l.RobotSpawns)
                    if (!RobotRoster.IsDevice(r.Kind) && RobotRoster.ZoneOf(r.Kind) == DangerZone.Green) staff++;
            }
            float per1000 = staff / (area / 1000f);
            Assert.Greater(per1000, s.RobotsIn(DangerZone.Green, 1000f, 0, 1) * 0.6f, $"{staff} staff on {area:0} m² of green floor");
        }

        [Test]
        public void TrapsKeepOutOfGreenRooms()
        {
            int green = 0, other = 0;
            float greenArea = 0f, otherArea = 0f;
            foreach (var l in TestHouses.Corpus(Houses))
            {
                foreach (var r in l.Plan.Rooms)
                    if (l.ZoneOf(r.Id) == DangerZone.Green) greenArea += r.Area;
                    else otherArea += r.Area;
                foreach (var r in l.RobotSpawns)
                {
                    if (!RobotRoster.IsDevice(r.Kind)) continue;
                    if (l.ZoneAt(r.Position) == DangerZone.Green) green++;
                    else other++;
                }
                foreach (var c in l.CameraSpots)
                    if (l.ZoneAt(c.position - UnityEngine.Vector3.up * 2f) == DangerZone.Green) green++;
                    else other++;
            }
            Assert.Greater(other, 0);
            // per square metre a green room has well under half the devices of the rest of the house
            Assert.Less(green / greenArea, 0.5f * other / otherArea, $"devices: {green} on {greenArea:0} m² green, {other} on {otherArea:0} m² elsewhere");
        }

        [Test]
        public void PatrolsKeepToTheirZone()
        {
            Assert.IsTrue(DangerZones.Patrols(DangerZone.Green, DangerZone.Green));
            Assert.IsTrue(DangerZones.Patrols(DangerZone.Green, DangerZone.Red));
            Assert.IsFalse(DangerZones.Patrols(DangerZone.Yellow, DangerZone.Green));
            Assert.IsTrue(DangerZones.Patrols(DangerZone.Yellow, DangerZone.Red));
            Assert.IsFalse(DangerZones.Patrols(DangerZone.Red, DangerZone.Yellow));
            foreach (var own in new[] { DangerZone.Green, DangerZone.Yellow, DangerZone.Red })
            {
                Assert.IsFalse(DangerZones.Patrols(own, DangerZone.Dead), $"{own}: no servant goes into a dead room on its rounds");
                Assert.IsTrue(DangerZones.Patrols(own, DangerZone.Dead, hunting: true), $"{own}: on a hunt it searches there too");
            }
        }

        [Test]
        public void EachZoneHasItsLight()
        {
            var warm = new UnityEngine.Color(1f, 0.86f, 0.68f);
            float Luma(UnityEngine.Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            Assert.AreEqual((warm, 3f), RoomLighting.ByZone(DangerZone.Green, warm, 3f), "the living rooms keep the people's lamps");
            foreach (var z in new[] { DangerZone.Yellow, DangerZone.Red })
            {
                var (c, _) = RoomLighting.ByZone(z, warm, 3f);
                Assert.AreEqual(Luma(warm), Luma(c), 1e-3f, $"{z}: the robots see by the same brightness of colour");
                Assert.Greater(c.b / c.r, warm.b / warm.r, $"{z}: colder than the people's lamps");
            }
            Assert.Less(RoomLighting.ByZone(DangerZone.Red, warm, 3f).intensity, 3f, "the core is darker");
            Assert.AreEqual(0f, RoomLighting.ByZone(DangerZone.Dead, warm, 3f).intensity, "a dead room's lamps are out");
        }

        [Test]
        public void TheHospitalsCoreMendsRobots()
        {
            var repair = new[] { PropKind.RobotArm, PropKind.RobotTable, PropKind.ComponentShelf, PropKind.PartsCabinet, PropKind.Printer3d, PropKind.ChargingDock, PropKind.ScopeCart };
            int houses = 0, mending = 0;
            for (int level = 0; level < 4; level++)
            {
                var l = TestHouses.OfKind(HouseKind.Hospital, level);
                if (!l.Zones.Contains(DangerZone.Red)) continue;
                houses++;
                bool any = l.Props.Any(p => repair.Contains(p.Kind) && l.ZoneAt(p.Position) == DangerZone.Red);
                if (any) mending++;
                foreach (var p in l.Props.Where(p => p.Kind is PropKind.RobotArm or PropKind.Printer3d))
                    Assert.AreEqual(DangerZone.Red, l.ZoneAt(p.Position), $"level {level}: the hospital's robot arms stand in its core only");
            }
            Assert.Greater(houses, 0);
            Assert.AreEqual(houses, mending, "every hospital's core is a robot repair shop");
        }

        [Test]
        public void TheCoreLiesTogether()
        {
            int houses = 0, together = 0;
            foreach (var l in TestHouses.Corpus(Houses))
            {
                var red = Enumerable.Range(0, l.Zones.Length).Where(i => l.Zones[i] == DangerZone.Red).ToList();
                if (red.Count < 2) continue;
                houses++;
                var graph = new RoomGraph(l.Plan, l.Stairs, Passage.Robots);
                // every red room has another red one at most two rooms away (a corridor between them at most)
                bool ok = red.All(a => { var st = graph.Steps(a); return red.Any(b => b != a && st[b] >= 0 && st[b] <= 2); });
                if (ok) together++;
            }
            Assert.Greater(houses, 0);
            Assert.GreaterOrEqual(together, houses * 9 / 10, $"the core is one region in {together} houses of {houses}");
        }

        [Test]
        public void DeadRoomsAreOutOfTheWay()
        {
            int withDead = 0;
            var houses = TestHouses.Corpus(Houses);
            foreach (var l in houses)
            {
                bool any = false;
                foreach (var r in l.Plan.Rooms)
                {
                    if (l.ZoneOf(r.Id) != DangerZone.Dead) { Assert.IsFalse(l.IsFlooded(r.Id), $"seed {l.Seed}: only a dead room is flooded"); continue; }
                    any = true;
                    Assert.IsFalse(RoomTraits.Circulation(r.Type), $"seed {l.Seed}: a corridor is never dead");
                    Assert.IsTrue(r.Id != l.EntryRoom && r.Id != l.ExitRoom && r.Id != l.VaultRoom && r.Id != l.StorageRoom && !l.IsChargingRoom(r.Id),
                        $"seed {l.Seed}: room {r.Id} ({r.Type}) is needed, it cannot be dead");
                    if (l.IsFlooded(r.Id)) Assert.AreEqual(0, r.Floor, $"seed {l.Seed}: water stands on the ground floor");
                }
                if (any) withDead++;
                Assert.IsTrue(DangerZones.WayOutAvoidsRed(l));
            }
            Assert.GreaterOrEqual(withDead, houses.Count / 2, "most houses have dead parts");
        }

        [Test]
        public void ServantsLeaveTheDeadRoomsToTheRenegades()
        {
            int renegades = 0, inDead = 0;
            foreach (var l in TestHouses.Corpus(Houses))
            {
                bool hasDead = l.Zones.Contains(DangerZone.Dead);
                foreach (var r in l.RobotSpawns)
                {
                    bool dead = l.ZoneAt(r.Position) == DangerZone.Dead;
                    if (RobotRoster.FactionOf(r.Kind) == Faction.Servant)
                        Assert.IsFalse(dead, $"seed {l.Seed}: a {r.Kind} starts in a dead room");
                    else if (RobotRoster.KeepsBay(r.Kind)) continue; // (the nurse keeps a room with beds, wherever it is)
                    else if (hasDead) { renegades++; if (dead) inDead++; }
                }
                foreach (var c in l.CameraSpots)
                    Assert.AreNotEqual(DangerZone.Dead, l.ZoneAt(c.position - UnityEngine.Vector3.up * 2f), $"seed {l.Seed}: a camera watches a dead room");
                foreach (var laser in l.LaserSpots)
                {
                    foreach (var d in l.Doorways)
                        if ((d.Position - laser.Position).sqrMagnitude < 0.01f)
                            Assert.AreNotEqual(DangerZone.Dead, DangerZones.Of(l, d), $"seed {l.Seed}: a laser in a dead doorway");
                }
            }
            Assert.Greater(renegades, 0, "the corpus has renegades in houses with dead parts");
            Assert.AreEqual(renegades, inDead, "a renegade makes its lair in a dead room where the house has one");
        }

        [Test]
        public void AKindLivesOnlyInItsHouse()
        {
            var byHouse = new[] { new HouseRoster(RobotKind.Driller, HouseKind.Hospital, 3f, true) };
            Assert.AreEqual(3f, RobotRoster.HouseScale(RobotKind.Driller, HouseKind.Hospital, byHouse));
            Assert.AreEqual(0f, RobotRoster.HouseScale(RobotKind.Driller, HouseKind.Garage, byHouse));
            Assert.AreEqual(1f, RobotRoster.HouseScale(RobotKind.Guard, HouseKind.Garage, byHouse));
        }

        [Test]
        public void ARoomGetsRobotsOfItsZoneOrCalmer()
        {
            var table = RobotRoster.DefaultRobots();
            var rng = new System.Random(5);
            for (int i = 0; i < 300; i++)
            {
                Assert.AreEqual(DangerZone.Green, RobotRoster.ZoneOf(RobotRoster.PickRobot(table, 5, rng, DangerZone.Green, HouseKind.Office, null)));
                Assert.AreNotEqual(DangerZone.Red, RobotRoster.ZoneOf(RobotRoster.PickRobot(table, 5, rng, DangerZone.Yellow, HouseKind.Office, null)));
            }
        }
    }
}
