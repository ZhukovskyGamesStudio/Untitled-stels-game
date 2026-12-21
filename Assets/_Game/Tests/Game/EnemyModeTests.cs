using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The house's own robots: guards rest on
    /// the docks of the robots' charging room — a human tech room the robots took over — until an alarm, hunt, and go
    /// back; traps guard the valuable rooms.
    /// </summary>
    public class EnemyModeTests
    {
        // houses 2 … 5 of the shared set
        static IEnumerable<LevelLayout> Houses(int count = 18) =>
            TestHouses.Corpus(27).Where(l => l.LevelIndex >= 2).Take(count); // (the first 27 keys hold 18 such)

        [Test]
        public void NoSpiderWebsTheChargingRoom()
        {
            foreach (var l in TestHouses.Corpus(27))
                foreach (var r in l.RobotSpawns)
                    if (r.Kind == RobotKind.Spider)
                        Assert.IsFalse(l.IsChargingRoom(l.Plan.RoomAt(r.Position + Vector3.up * 0.3f)?.Id ?? -1), $"seed {l.Seed}: a spider in a charging room");
        }

        [Test]
        public void EveryHouseHasAChargingRoomTakenFromTheHumans()
        {
            foreach (var l in Houses())
            {
                Assert.Greater(l.ChargingRooms.Count, 0, $"seed {l.Seed}: no charging room");
                foreach (int id in l.ChargingRooms)
                {
                    var room = l.Plan.Rooms[id];
                    Assert.AreEqual(RoomType.ChargingStation, room.Type);
                    // (or one of the apartment block's basement plant rooms: ApartmentRules.ChargingPreference)
                    bool basement = room.Floor < l.Ground && l.ChargingFrom[id] == RoomType.Utility;
                    Assert.IsTrue(basement || ChargingRooms.Preference(l.ChargingFrom[id]) > 0f, $"seed {l.Seed}: taken from a {l.ChargingFrom[id]}");
                    var kinds = l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == room.Id).Select(p => p.Kind).ToList();
                    Assert.Contains(PropKind.ChargingDock, kinds, $"seed {l.Seed}: no dock in room {id}");
                }
                int guards = l.RobotSpawns.Count(r => r.Kind == RobotKind.Guard);
                Assert.GreaterOrEqual(l.ChargingDocks.Count, guards, $"seed {l.Seed}: a resting spot for every guard");
                // no two guards on one spot
                var spots = l.RobotSpawns.Where(r => r.Kind == RobotKind.Guard).Select(r => r.Position).ToList();
                for (int i = 0; i < spots.Count; i++)
                    for (int j = i + 1; j < spots.Count; j++)
                        Assert.Greater((spots[i] - spots[j]).magnitude, 0.9f, $"seed {l.Seed}: two guards on one dock");
            }
        }

        [Test]
        public void GuardsRestOnTheDocks()
        {
            foreach (var l in Houses())
            {
                var guards = l.RobotSpawns.Where(r => r.Kind == RobotKind.Guard).ToList();
                Assert.GreaterOrEqual(guards.Count, 2, $"seed {l.Seed}: sleeping guards");
                foreach (var g in guards)
                {
                    Assert.IsTrue(g.Docked, $"seed {l.Seed}: a guard on patrol");
                    Assert.IsTrue(l.IsChargingRoom(l.Plan.RoomAt(g.Position + Vector3.up * 0.3f)?.Id ?? -1), $"seed {l.Seed}: a guard rests outside the charging rooms");
                }
            }
        }

        static bool BigCore(LevelLayout l) => l.PlanKind is not (HouseKind.Garage or HouseKind.Apartments);

        [Test]
        public void ChargingRoomsAreBigOnesInTheWorkshopAndTheCore()
        {
            var s = new ChargingSettings();
            int both = 0, houses = 0;
            foreach (var l in Houses())
            {
                houses++;
                int yellow = 0, red = 0;
                foreach (int id in l.ChargingRooms)
                {
                    var zone = l.ZoneOf(id);
                    Assert.That(zone, Is.EqualTo(DangerZone.Yellow).Or.EqualTo(DangerZone.Red), $"seed {l.Seed}: charging room {id} in the {zone} zone");
                    if (zone == DangerZone.Red) red++; else yellow++;
                    var r = l.Plan.Rooms[id];
                    Assert.GreaterOrEqual(r.Area, s.MinArea, $"seed {l.Seed}: charging room {id} is too small for many docks");
                    Assert.AreNotEqual(l.PrisonRoom, id, $"seed {l.Seed}: the prison has its own room");
                }
                Assert.LessOrEqual(yellow, s.YellowRooms, $"seed {l.Seed}");
                Assert.LessOrEqual(red, Mathf.Max(s.RedRooms, l.Rooms.Count(r => r.Claim == BriefClaim.Charging)), $"seed {l.Seed}"); // (a hospital's brief: one a core)
                // (a garage's core is its paint booth, an apartment block's a flat or two: no room there for many docks)
                if (!BigCore(l)) { houses--; continue; }
                if (yellow > 0 && red > 0) both++;
            }
            Assert.GreaterOrEqual(both, houses * 0.6f, $"a charging room in both zones in {both} of {houses} houses");
        }

        [Test]
        public void TheCoresRobotsRestOnlyInTheCoresChargingRoom()
        {
            int sleepers = 0;
            foreach (var l in Houses())
                foreach (var r in l.RobotSpawns.Where(r => r.Docked))
                {
                    int room = l.Plan.RoomAt(r.Position + Vector3.up * 0.3f)?.Id ?? -1;
                    Assert.IsTrue(l.IsChargingRoom(room), $"seed {l.Seed}: a {r.Kind} rests outside the charging rooms");
                    Assert.IsTrue(ChargingRooms.MayCharge(RobotRoster.ZoneOf(r.Kind), l.ZoneOf(room)),
                        $"seed {l.Seed}: a core {r.Kind} rests in a {l.ZoneOf(room)} charging room");
                    if (r.Kind != RobotKind.Guard) sleepers++;
                }
            Assert.Greater(sleepers, 0, "some of the core's robots rest on its docks");
        }

        [Test]
        public void EveryChargingRoomHasItsOverloadTerminalInTheCore()
        {
            int rooms = 0, wired = 0;
            foreach (var l in Houses())
            {
                foreach (var (prop, kind) in l.Terminals.Where(t => t.kind == TerminalKind.Overload))
                {
                    Assert.IsTrue(l.OverloadRooms.TryGetValue(prop, out int room), $"seed {l.Seed}: overload terminal {prop} burns no room");
                    Assert.IsTrue(l.IsChargingRoom(room), $"seed {l.Seed}");
                    Assert.AreEqual(DangerZone.Red, l.ZoneAt(l.Props[prop].Position), $"seed {l.Seed}: an overload terminal outside the core");
                    Assert.AreEqual(PropKind.Terminal, l.Props[prop].Kind);
                }
                if (!BigCore(l)) continue; // (a garage's or an apartment block's core may hold no spot for a stand)
                rooms += l.ChargingRooms.Count;
                wired += l.ChargingRooms.Count(c => l.OverloadRooms.ContainsValue(c));
                Assert.AreEqual(l.OverloadRooms.Count, l.OverloadRooms.Values.Distinct().Count(), $"seed {l.Seed}: one terminal per room");
            }
            Assert.GreaterOrEqual(wired, rooms * 0.8f, $"{wired} of {rooms} charging rooms have an overload terminal");
        }

        [Test]
        public void TheCoresRobotsChargeOnlyInTheCore()
        {
            Assert.IsTrue(ChargingRooms.MayCharge(DangerZone.Yellow, DangerZone.Yellow));
            Assert.IsTrue(ChargingRooms.MayCharge(DangerZone.Yellow, DangerZone.Red));
            Assert.IsTrue(ChargingRooms.MayCharge(DangerZone.Red, DangerZone.Red));
            Assert.IsFalse(ChargingRooms.MayCharge(DangerZone.Red, DangerZone.Yellow));
        }

        [Test]
        public void TheOverloadBurnsOnlyRobotsRestingOnThatRoomsDocks()
        {
            var l = Houses().First(h => h.ChargingRooms.Count > 0 && h.ChargingDocks.Count > 0);
            var dock = l.ChargingDocks[0].position;
            int room = l.RoomOfDock(l.ChargingDocks[0]);
            Assert.IsTrue(l.IsChargingRoom(room));
            Assert.IsTrue(ChargingRooms.Burns(l, room, true, dock), "resting on its dock");
            Assert.IsFalse(ChargingRooms.Burns(l, room, false, dock), "awake (walking through, hunting)");
            int other = l.Plan.Rooms.First(r => r.Id != room).Id;
            Assert.IsFalse(ChargingRooms.Burns(l, other, true, dock), "another room's overload");
            Assert.IsFalse(ChargingRooms.Burns(l, -1, true, dock));
        }

        [Test]
        public void TheValuableRoomsAreGuardedByTraps()
        {
            foreach (var l in Houses())
            {
                // (the rooms by the team's way in get no ward: Wards.NearHatch)
                // (nor the living and the dead rooms: the traps are the workshop's and the core's)
                int candidates = Wards.Ranked(l).Count(r => (r.Floor != 0 || Vector3.Distance(r.Center, l.HatchPosition) >= Wards.NearHatch)
                    && (DangerZones.Rank(l.ZoneOf(r.Id)) > 0 || r.Id == l.VaultRoom));
                Assert.GreaterOrEqual(l.WardedRooms.Count, Mathf.Min(Wards.Count(new WardSettings(), l.LevelIndex), candidates), $"seed {l.Seed}");
                // (right by the lobby nothing hostile may start — DifficultyTests — so a vault there goes unguarded)
                bool ByHatch(PlanRoom r) => r.Floor == 0 && Vector3.Distance(r.Center, l.HatchPosition) < 12.5f;
                if (l.VaultRoom >= 0 && !ByHatch(l.Plan.Rooms[l.VaultRoom])) Assert.Contains(l.VaultRoom, l.WardedRooms, $"seed {l.Seed}: the vault is not guarded");
                foreach (var p in l.Props.Where(p => p.Kind == PropKind.Cage))
                {
                    var cage = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
                    if (!ByHatch(cage)) Assert.Contains(cage.Id, l.WardedRooms, $"seed {l.Seed}: the hostage's room is not guarded");
                }
                // every guarded room has something watching it or its way in
                foreach (int id in l.WardedRooms)
                {
                    var r = l.Plan.Rooms[id];
                    bool laser = l.LaserSpots.Any(s => l.Doorways.Any(d => (d.RoomA == id || d.RoomB == id) && (d.Position - s.Position).magnitude < 0.5f));
                    bool watched = laser || l.CameraSpots.Any(c => l.Plan.RoomAt(new Vector3(c.position.x, LevelLayout.FloorY(r.Floor) + 0.3f, c.position.z))?.Id == id)
                        || l.RobotSpawns.Any(s => s.Kind is RobotKind.MotionSensor or RobotKind.PressurePlate
                            && l.Plan.RoomAt(new Vector3(s.Position.x, LevelLayout.FloorY(r.Floor) + 0.3f, s.Position.z))?.Id == id);
                    Assert.IsTrue(watched, $"seed {l.Seed}: guarded room {r.Type} has no watcher");
                }
            }
        }

        // ------------------------------------------------------------------ the guard's shift

        [Test]
        public void ARestingGuardSleepsThroughEverythingButAnAlarm()
        {
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var traits = new RobotTraits { AlarmHuntTime = 60f };
            var brain = new RobotBrain(new RobotSenses { HearingMultiplier = 1f }, traits, body, new System.Random(1));
            brain.SetDock(Vector3.zero, Vector3.forward, 0f);
            var player = new FakeIntruder { ClientId = 1, Position = new Vector3(0, 0, 2) };

            brain.OnSensed(new Sighting { Target = player, Rate = 5f }, 1f, 0.5f);
            brain.OnNoise(player.Position, 1f, player, 1f);
            brain.Investigate(player.Position, false, 1f);
            brain.Tick(1f, 0.1f);
            Assert.IsTrue(brain.Resting, "seen, heard, radioed: still asleep");
            Assert.AreEqual(0f, brain.Suspicion);
            Assert.AreEqual(0, body.PatrolRequests, "no patrol while resting");

            var alarm = new Vector3(20f, 0f, 5f);
            brain.Alarm(alarm, 2f);
            Assert.AreEqual(GuardShift.Hunting, brain.Shift);
            Assert.AreEqual(RobotState.Investigate, brain.State, "runs to the alarm");
            Assert.AreEqual(alarm, body.Destination);
            Assert.AreEqual(traits.ChaseSpeed * 0.85f, body.Speed, 1e-4f);
        }

        [Test]
        public void AfterTheHuntItWalksBackToItsDockAndRests()
        {
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var traits = new RobotTraits { AlarmHuntTime = 60f, InvestigateLookTime = 3f };
            var brain = new RobotBrain(new RobotSenses(), traits, body, new System.Random(1));
            var dock = new Vector3(1f, 0f, 1f);
            brain.SetDock(dock, Vector3.forward, 0f);
            brain.Alarm(new Vector3(30f, 0f, 0f), 10f);
            body.Position = new Vector3(30f, 0f, 0f);
            // looks around at the alarm, then patrols the house
            for (float t = 10f; t < 15f; t += 0.1f) brain.Tick(t, 0.1f);
            Assert.AreEqual(RobotState.Patrol, brain.State);
            Assert.AreEqual(GuardShift.Hunting, brain.Shift, "still hunting");
            // a second alarm restarts the hour of the hunt
            brain.Alarm(new Vector3(32f, 0f, 0f), 50f);
            for (float t = 50f; t < 109f; t += 0.5f) brain.Tick(t, 0.5f);
            Assert.AreEqual(GuardShift.Hunting, brain.Shift, "60 s after the last alarm, not the first");
            for (float t = 109f; t < 112f; t += 0.5f) brain.Tick(t, 0.5f);
            Assert.AreEqual(GuardShift.Returning, brain.Shift);
            Assert.AreEqual(dock, body.Destination, "heads home");
            body.Position = dock;
            body.Arrived = true;
            brain.Tick(113f, 0.1f);
            Assert.IsTrue(brain.Resting, "back on its dock");
        }

        [Test]
        public void AnUndockedRobotTreatsAnAlarmAsAlways()
        {
            var body = new FakeBody { Position = Vector3.zero };
            var brain = new RobotBrain(new RobotSenses(), new RobotTraits(), body, new System.Random(1));
            brain.Alarm(new Vector3(5f, 0f, 0f), 1f);
            Assert.IsFalse(brain.Docked);
            Assert.AreEqual(RobotState.Investigate, brain.State);
        }
    }
}
