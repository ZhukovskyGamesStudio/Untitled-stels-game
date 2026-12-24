using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The roles and attacks of the danger zones' robots (<see cref="RoleRules"/>) and where each kind belongs (<see cref="RobotRoster"/>).</summary>
    public class RoleTests
    {
        [Test]
        public void AWardenLocksOnlyShutDoorsAndSpendsACharge()
        {
            // 2026-12-18 playtest: the warden must not shut an open door, only lock shut ones, three per charge
            Assert.AreEqual(DoorJob.None, RoleRules.Warden(open: true, hasLock: false, lockHacked: false, special: false, locksLeft: 3, hangDue: true), "an open door is left open");
            Assert.AreEqual(DoorJob.None, RoleRules.Warden(open: true, hasLock: true, lockHacked: true, special: false, locksLeft: 3), "open, even with a hacked lock");
            Assert.AreEqual(DoorJob.Relock, RoleRules.Warden(false, hasLock: true, lockHacked: true, false, 1));
            Assert.AreEqual(DoorJob.None, RoleRules.Warden(false, true, true, false, locksLeft: 0), "out of charges");
            Assert.AreEqual(DoorJob.None, RoleRules.Warden(false, true, lockHacked: false, false, 3), "still locked");
            Assert.AreEqual(DoorJob.HangLock, RoleRules.Warden(false, hasLock: false, false, false, 1, hangDue: true), "now and then a padlock on a shut door with none");
            Assert.AreEqual(DoorJob.None, RoleRules.Warden(false, hasLock: false, false, false, 0, hangDue: true), "a padlock costs a charge too");
            Assert.AreEqual(DoorJob.None, RoleRules.Warden(false, hasLock: false, false, false, 3, hangDue: false), "not yet");
            Assert.AreEqual(DoorJob.None, RoleRules.Warden(false, false, false, special: true, 3, hangDue: true), "never on the vault");
        }

        [Test]
        public void AWardenOutOfLocksGoesToRecharge()
        {
            Assert.IsFalse(RoleRules.WardenRecharges(2, 3));
            Assert.IsTrue(RoleRules.WardenRecharges(3, 3), "three charges spent");
            Assert.IsFalse(RoleRules.WardenRecharges(50, 0), "0: no limit");
        }

        [Test]
        public void TheNearestSpotOnTheFloorInReach()
        {
            var spots = new List<Vector3> { new(10f, 0f, 0f), new(3f, 0f, 0f), new(1f, 3.2f, 0f) };
            Assert.AreEqual(1, RoleRules.Nearest(Vector3.zero, spots, 8f), "the one upstairs does not count");
            Assert.AreEqual(-1, RoleRules.Nearest(Vector3.zero, spots, 2f));
        }

        [Test]
        public void AManiacTakesTheNextPlayerWhoIsUp()
        {
            Assert.AreEqual(2, RoleRules.NextPrey(new[] { true, false, true }, 1));
            Assert.AreEqual(0, RoleRules.NextPrey(new[] { true, false, false }, 1), "round to the first again");
            Assert.AreEqual(-1, RoleRules.NextPrey(new[] { false, false }, 0));
        }

        [Test]
        public void AttacksFromAfarStandAndSomeGoRoundCorners()
        {
            Assert.IsFalse(RoleRules.Ranged(AttackKind.Hit));
            Assert.IsFalse(RoleRules.Ranged(AttackKind.Sedate));
            Assert.IsTrue(RoleRules.Ranged(AttackKind.Shoot));
            Assert.IsTrue(RoleRules.Ranged(AttackKind.Net));
            Assert.IsTrue(RoleRules.NeedsLine(AttackKind.Shoot), "a shot does not pass a wall");
            Assert.IsFalse(RoleRules.NeedsLine(AttackKind.Shriek), "a shriek does");
            Assert.IsFalse(RoleRules.NeedsLine(AttackKind.Gas));
        }

        [Test]
        public void AShriekReachesItsFloorOnly()
        {
            Assert.IsTrue(RoleRules.Reaches(Vector3.zero, new Vector3(5f, 0.2f, 0f), 8f));
            Assert.IsFalse(RoleRules.Reaches(Vector3.zero, new Vector3(9f, 0f, 0f), 8f));
            Assert.IsFalse(RoleRules.Reaches(Vector3.zero, new Vector3(1f, 3.2f, 0f), 8f));
        }

        [Test]
        public void TheRoleWaitsItsPeriod()
        {
            Assert.IsFalse(RoleRules.Due(5f, 0f, 10f));
            Assert.IsTrue(RoleRules.Due(10f, 0f, 10f));
            Assert.IsFalse(RoleRules.Due(100f, 0f, 0f), "no period: never");
        }

        [Test]
        public void EveryKindHasItsZoneAndFaction()
        {
            foreach (var k in new[] { RobotKind.Worker, RobotKind.Warden, RobotKind.Repairman, RobotKind.Smoker, RobotKind.Polluter, RobotKind.Sweeper, RobotKind.Listener, RobotKind.Lidar })
                Assert.AreEqual(DangerZone.Green, RobotRoster.ZoneOf(k), k.ToString());
            foreach (var k in new[] { RobotKind.Guard, RobotKind.Drone, RobotKind.Relay, RobotKind.Nurse, RobotKind.Mimic, RobotKind.Spider, RobotKind.Salesman })
                Assert.AreEqual(DangerZone.Yellow, RobotRoster.ZoneOf(k), k.ToString());
            foreach (var k in new[] { RobotKind.Gunner, RobotKind.Driller, RobotKind.Exterminator, RobotKind.Banshee, RobotKind.Maniac })
                Assert.AreEqual(DangerZone.Red, RobotRoster.ZoneOf(k), k.ToString());
            foreach (var k in new[] { RobotKind.Mimic, RobotKind.Spider, RobotKind.Salesman, RobotKind.Banshee, RobotKind.Maniac, RobotKind.Nurse })
                Assert.AreEqual(Faction.Renegade, RobotRoster.FactionOf(k), k.ToString());
            foreach (var k in new[] { RobotKind.Guard, RobotKind.Gunner, RobotKind.Warden, RobotKind.Driller, RobotKind.Exterminator })
                Assert.AreEqual(Faction.Servant, RobotRoster.FactionOf(k), k.ToString());
        }

        [Test]
        public void NursesWorkInHospitalsOnly()
        {
            var roster = new RosterSettings();
            Assert.Greater(RobotRoster.HouseScale(RobotKind.Nurse, HouseKind.Hospital, roster.ByHouse), 0f);
            foreach (HouseKind h in System.Enum.GetValues(typeof(HouseKind)))
                if (h != HouseKind.Hospital) Assert.AreEqual(0f, RobotRoster.HouseScale(RobotKind.Nurse, h, roster.ByHouse), h.ToString());
            var rng = new System.Random(3);
            for (int i = 0; i < 400; i++)
                Assert.AreNotEqual(RobotKind.Nurse, RobotRoster.PickRobot(roster.Robots, 9, rng, DangerZone.Red, HouseKind.Office, roster));
            bool nurse = false;
            for (int i = 0; i < 400 && !nurse; i++) nurse = RobotRoster.PickRobot(roster.Robots, 9, rng, DangerZone.Yellow, HouseKind.Hospital, roster) == RobotKind.Nurse;
            Assert.IsTrue(nurse, "a hospital has its nurses");
        }

        [Test]
        public void TheArmedGuardComesOnlyByTheClock()
        {
            Assert.AreEqual(RobotKind.Gunner, RobotRoster.ArmedGuard);
            var table = RobotRoster.DefaultRobots();
            for (int i = 0; i < 300; i++)
                Assert.AreNotEqual(RobotKind.Gunner, RobotRoster.PickReinforcement(table, 9, new System.Random(i), DangerZone.Red));
        }

        [Test]
        public void CarriersTakeTheirBodiesToTheirOwnPlaces()
        {
            Assert.AreEqual(CaptiveKind.Prison, HaulRules.PlaceOf(RobotKind.Guard));
            Assert.AreEqual(CaptiveKind.Prison, HaulRules.PlaceOf(RobotKind.Gunner));
            Assert.AreEqual(CaptiveKind.Ward, HaulRules.PlaceOf(RobotKind.Nurse));
            Assert.AreEqual(CaptiveKind.Lair, HaulRules.PlaceOf(RobotKind.Maniac));
        }

        [Test]
        public void AHospitalHasBedsForTheNurse()
        {
            // (a dental or eye clinic too: its recovery recliners)
            foreach (var l in TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4))
                Assert.IsTrue(HaulRules.NearestBed(l, l.Lobby.Center).HasValue, $"{l.Seed}/{l.LevelIndex} {ClinicRooms.SpecialtyOf(l.Seed)}: a bed to put the sleeper in");
        }

        [Test]
        public void ANurseIsARenegadeWithABayOfHerOwn()
        {
            Assert.IsTrue(RobotRoster.KeepsBay(RobotKind.Nurse));
            Assert.IsFalse(RobotRoster.KeepsBay(RobotKind.Maniac), "the other renegades keep a lair");
            // on her own: the house never calls her in
            var table = RobotRoster.DefaultRobots();
            for (int i = 0; i < 300; i++)
                Assert.AreNotEqual(RobotKind.Nurse, RobotRoster.PickReinforcement(table, 9, new System.Random(i), DangerZone.Red, HouseKind.Hospital, RobotRoster.DefaultByHouse()));
            // every nurse of a hospital is put into a room with a hospital bed — her bay, not a lair in the dead rooms
            int nurses = 0;
            // (the first hospitals among the seeds, levels 1-6: OfKind gives one seed for every level, and its house has no nurse)
            foreach (var l in TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 6))
            {
                foreach (var spawn in l.RobotSpawns)
                {
                    if (spawn.Kind != RobotKind.Nurse) continue;
                    nurses++;
                    var room = l.RoomAt(spawn.Position + Vector3.up * 0.3f);
                    Assert.IsNotNull(room, $"seed {l.Seed}: the nurse stands in a room");
                    bool bed = l.Props.Any(p => HaulRules.IsBed(p.Kind) && l.RoomAt(p.Position + Vector3.up * 0.3f) == room);
                    // (a floor's own robot does not leave its floor: a nurse on a floor without beds has no bay)
                    bool bedsOnHerFloor = l.Props.Any(p => HaulRules.IsBed(p.Kind) && LevelLayout.FloorOf(p.Position.y) == room.Floor);
                    Assert.IsTrue(bed || !bedsOnHerFloor, $"seed {l.Seed}: the nurse's room {room.Type} has no bed, and her floor has one");
                }
            }
            Assert.Greater(nurses, 0, "the hospitals have nurses");
        }

        [Test]
        public void ARobotsLookFollowsTheHousesSeed()
        {
            Assert.AreEqual(0, RobotRoster.LookOf(7, 3, 1), "one look: its own prefab");
            Assert.AreEqual(0, RobotRoster.LookOf(7, 3, 0));
            int second = 0;
            for (int i = 0; i < 400; i++)
            {
                int look = RobotRoster.LookOf(1000 + i / 20, i % 20, 2);
                Assert.That(look, Is.InRange(0, 1));
                Assert.AreEqual(look, RobotRoster.LookOf(1000 + i / 20, i % 20, 2), "the same house, the same robot: the same look");
                second += look;
            }
            Assert.That(second, Is.InRange(140, 260), "both looks turn up about as often");
        }

        [Test]
        public void ANurseLetsAPlayerGoForAServantWithABody()
        {
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var traits = new RobotTraits { WarningTime = 1.5f };
            var brain = new RobotBrain(new RobotSenses(), traits, body, new System.Random(1));
            var player = new FakeIntruder { ClientId = 1, Position = new Vector3(0, 0, 3) };
            var guard = new FakeIntruder { ClientId = Detector.Nobody, Position = new Vector3(4, 0, 0) };

            brain.TurnOn(guard, 0.5f);
            Assert.AreEqual(RobotState.Patrol, brain.State, "calm: she notices it the ordinary way");

            brain.OnSensed(new Sighting { Target = player, Rate = 5f, ChasePoint = player.Position }, 1f, 0.5f);
            Assert.AreEqual(RobotState.Alerted, brain.State);
            for (float t = 1f; t < 3f; t += 0.1f) brain.Tick(t, 0.1f);
            Assert.AreEqual(RobotState.Chase, brain.State);
            Assert.AreSame(player, brain.Target);

            brain.TurnOn(guard, 3f);
            Assert.AreEqual(RobotState.Alerted, brain.State, "the chase is dropped: she warns the guard");
            Assert.AreSame(guard, brain.Suspect);
            Assert.IsNull(brain.Target);
            brain.TurnOn(guard, 3.5f);
            brain.Tick(4f, 0.1f);
            Assert.AreEqual(RobotState.Alerted, brain.State, "turning on the same one again does not restart the warning, nor end it early");
            for (float t = 4f; t < 5f; t += 0.1f) brain.Tick(t, 0.1f);
            Assert.AreEqual(RobotState.Chase, brain.State);
            Assert.AreSame(guard, brain.Target, "now after the guard");
        }

        [Test]
        public void ASecondPatientGetsAFreeBed()
        {
            var l = TestHouses.OfKind(HouseKind.Hospital, 3);
            var beds = l.Props.Where(p => p.Kind == PropKind.HospitalBed).ToList();
            Assume.That(beds.Count >= 2, "a hospital with two beds");
            var from = beds[0].Position;
            var first = HaulRules.NearestBed(l, from).Value;
            Assert.Less(Vector3.Distance(first, from + Vector3.up * HaulRules.BedHeight), 0.01f, "the nearest bed first");
            var second = HaulRules.NearestBed(l, from, new[] { first }).Value;
            Assert.Greater(Vector3.Distance(second, first), HaulRules.BedTaken, "a bed nobody lies on");
            var sleepers = beds.Select(b => b.Position + Vector3.up * HaulRules.BedHeight).ToArray();
            Assert.IsTrue(HaulRules.NearestBed(l, from, sleepers).HasValue, "every bed taken: she still puts the patient on one");
        }

        [Test]
        public void ARelayCallsWhenSomeoneIsNearButNotLooking()
        {
            Assert.IsTrue(LureRelay.Calls(nearest: 12f, earshot: 22f, tooClose: 5f));
            Assert.IsFalse(LureRelay.Calls(3f, 22f, 5f), "they would see who calls");
            Assert.IsFalse(LureRelay.Calls(40f, 22f, 5f), "nobody to hear it");
        }

        [Test]
        public void APatchGrowsInAndShrinksAway()
        {
            Assert.AreEqual(0f, HazardView.Share(0f, 10f));
            Assert.AreEqual(1f, HazardView.Share(5f, 5f));
            Assert.Less(HazardView.Share(9.8f, 0.2f), 0.5f);
        }

        /// <summary>
        /// A cloud's puffs take their light once each, at their middle (Stealth/Cloud): URP's lit particles asked every
        /// lamp's shadow at every pixel of every puff, and a cloud seen from inside cost 6 ms of a 1080p frame (scenario
        /// "faults"). The shader reads the middle from the particles' Center stream, right after the UV.
        /// </summary>
        [Test]
        public void ACloudsPuffsAreLitOnceEach()
        {
            var wanted = new[] { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Center };
            foreach (string prefab in new[] { "GasCloud", "SmokeCloud", "ElectricFire" })
            {
                var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/FX/{prefab}.prefab");
                Assert.IsNotNull(go, prefab);
                int clouds = 0;
                foreach (var r in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    if (r.sharedMaterial == null || r.sharedMaterial.shader.name != "Stealth/Cloud") continue;
                    clouds++;
                    var streams = new List<ParticleSystemVertexStream>();
                    r.GetActiveVertexStreams(streams);
                    CollectionAssert.AreEqual(wanted, streams, $"{prefab}/{r.name}: the shader would read a puff's middle from the wrong place");
                }
                Assert.Greater(clouds, 0, $"{prefab}: no cloud of puffs");
            }
            foreach (string name in new[] { "GasCloud", "SmokeCloud" })
            {
                var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/Materials/FX/{name}.mat");
                Assert.IsNotNull(mat, name);
                Assert.AreEqual("Stealth/Cloud", mat.shader.name, $"{name}: lit at every pixel again");
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, mat.renderQueue, name);
                Assert.IsNotNull(mat.GetTexture("_BaseMap"), $"{name}: no puff picture");
            }
        }
    }
}
