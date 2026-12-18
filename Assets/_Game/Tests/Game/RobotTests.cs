using Stealth.Items;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    public class RobotTests
    {
        [Test]
        public void EveryMobileRobotPrefabSensesWithItsOwnBody()
        {
            foreach (var path in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Robots" }))
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(path));
                if (prefab.GetComponent<RobotController>() == null) continue;
                using var robot = new AssembledRobot(prefab); // (a robot made of parts: as put together from them)
                var go = robot.Go;
                var rc = go.GetComponent<RobotController>();
                // nothing is stuck on a robot: no sensor mounts (the old attach_eye / attach_seismic) under its model
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    Assert.IsFalse(t.name.StartsWith("Sensor"), $"{go.name}: {t.name} is a stuck-on sensor");
                // a robot that sees has a lens modelled into its body (the part named "Eye"), and that is what glows blue
                // (a sense changed in the config: rebuild the prefab — REBUILD=<name> Tools/dev.sh assets)
                if (rc.Senses.HasEyes)
                {
                    Assert.IsNotEmpty(rc.Status.Renderers, $"{go.name} sees: its model needs a lens (a part named Eye)");
                    foreach (var r in rc.Status.Renderers) Assert.AreEqual("Eye", r.name, $"{go.name}: only the lens glows as the eye");
                }
                else Assert.IsEmpty(rc.Status.Renderers, $"{go.name} is blind: nothing of it glows blue");
                Assert.IsEmpty(rc.Status.Dark, $"{go.name}: no dark sensor parts");
                foreach (var r in rc.Status.Ears) CollectionAssert.DoesNotContain(rc.Status.Renderers, r, $"{go.name}: {r.name} glows as one sense only");
            }
        }

        [Test]
        public void RosterUnlocksNewRobotsDeeper()
        {
            HashSet<RobotKind> Kinds(int level)
            {
                var set = new HashSet<RobotKind>();
                var rng = new System.Random(1);
                for (int i = 0; i < 3000; i++) { set.Add(RobotRoster.PickRobot(level, rng)); set.Add(RobotRoster.PickDevice(level, rng)); }
                return set;
            }
            var first = Kinds(0);
            var deep = Kinds(6);
            Assert.IsTrue(first.Contains(RobotKind.Guard) && first.Contains(RobotKind.Listener));
            Assert.Greater(deep.Count, first.Count);
            foreach (RobotKind k in System.Enum.GetValues(typeof(RobotKind)))
                if (k != RobotKind.Camera) Assert.IsTrue(deep.Contains(k), $"{k} appears on deep levels");
        }

        [Test]
        public void StairsRulesMatchTheBody()
        {
            Assert.IsTrue(RobotRoster.CanUseStairs(RobotKind.Guard));
            Assert.IsTrue(RobotRoster.CanUseStairs(RobotKind.Drone));
            Assert.IsFalse(RobotRoster.CanUseStairs(RobotKind.Listener), "wheels");
            Assert.IsFalse(RobotRoster.CanUseStairs(RobotKind.Thumper), "tracks");
            Assert.IsFalse(RobotRoster.CanUseStairs(RobotKind.Spider), "stays on its walls");
            Assert.IsFalse(RobotRoster.CanUseStairs(RobotKind.Turret));
        }

        [Test]
        public void LevelsPlaceRobotsAndDevicesOfKnownKinds()
        {
            var l = TestHouses.Get(99991, 4);
            int devices = 0, robots = 0;
            foreach (var r in l.RobotSpawns)
            {
                Assert.IsTrue(RobotRoster.IsUnlocked(r.Kind, l.LevelIndex), r.Kind.ToString());
                if (RobotRoster.IsDevice(r.Kind)) devices++; else robots++;
            }
            Assert.Greater(robots, 4);
            Assert.Greater(devices, 1);
        }

        [Test]
        public void ConeChecks()
        {
            Assert.IsTrue(Perception.InCone(Vector3.zero, Vector3.forward, new Vector3(0, 0, 5), 10, 60));
            Assert.IsFalse(Perception.InCone(Vector3.zero, Vector3.forward, new Vector3(5, 0, 1), 10, 60));
            Assert.IsFalse(Perception.InCone(Vector3.zero, Vector3.forward, new Vector3(0, 0, 11), 10, 60));
            Assert.IsTrue(Perception.InFlatCone(Vector3.zero, Vector3.forward, new Vector3(0, 5, 3), 10, 60), "flat ignores height");
            Assert.IsFalse(Perception.InCone(Vector3.zero, Vector3.forward, new Vector3(0, 5, 3), 10, 60));
        }

        /// <summary>Half a fan 2.9 m over the floor reaching 3 m, its rays stopped by the floor and by a wall at <paramref name="wall"/> m.</summary>
        static Vector2[] Half(float wall = float.MaxValue)
        {
            var half = new Vector2[ScanLine.FanRays];
            for (int i = 0; i < half.Length; i++)
            {
                var r = ScanLine.FanRay(i, half.Length, 3f, 2.9f, out float length);
                float stop = r.x > 1e-4f ? Mathf.Min(length, wall / r.x) : length;
                half[i] = r * stop;
            }
            return half;
        }

        [Test]
        public void TheCeilingFanCannotBeJumpedAndStopsAtWalls()
        {
            var apex = new Vector3(0f, 2.9f, 0f);
            var dir = Vector3.forward;
            var open = Half();
            // standing in the sheet, 2 m out: caught; jumping there: still caught (the body is in the light)
            Assert.IsTrue(ScanLine.FanTouches(apex, dir, open, open, new Vector3(0.1f, 0f, 2f), 1.8f));
            Assert.IsTrue(ScanLine.FanTouches(apex, dir, open, open, new Vector3(0.1f, 0.8f, 2f), 1.8f), "in the air");
            Assert.IsTrue(ScanLine.FanTouches(apex, dir, open, open, new Vector3(0f, 0f, -2.5f), 1.1f), "both halves");
            Assert.IsTrue(ScanLine.FanTouches(apex, dir, open, open, new Vector3(0f, 0f, 0f), 1.8f), "right under the lens");
            Assert.IsFalse(ScanLine.FanTouches(apex, dir, open, open, new Vector3(0.6f, 0f, 2f), 1.8f), "beside the sheet");
            Assert.IsFalse(ScanLine.FanTouches(apex, dir, open, open, new Vector3(0f, 0f, 3.6f), 1.8f), "beyond its foot");
            // the fan narrows upwards: high up (on a shelf) the edge is closer
            Assert.IsFalse(ScanLine.FanTouches(apex, dir, open, open, new Vector3(0f, 2f, 2.5f), 0.8f), "above its slope");
            // a wall 1 m out: nothing behind it is lit, the part in front of it all is (the old cut shrank the whole fan)
            var cut = Half(1f);
            Assert.IsFalse(ScanLine.FanTouches(apex, dir, cut, open, new Vector3(0f, 0f, 1.6f), 1.8f), "behind the wall");
            Assert.IsTrue(ScanLine.FanTouches(apex, dir, cut, open, new Vector3(0f, 0f, 0.5f), 1.8f), "in front of it, low");
            Assert.IsTrue(ScanLine.FanTouches(apex, dir, cut, open, new Vector3(0f, 0f, -2.5f), 1.1f), "the other half is whole");
        }

        [Test]
        public void ScanLineCrossing()
        {
            var c = Vector3.zero;
            var dir = ScanLine.Direction(0f, 90f); // +Z at t = 0
            Assert.AreEqual(1f, dir.z, 1e-4f);
            Assert.IsTrue(ScanLine.Crosses(c, dir, 3f, true, new Vector3(0.2f, 0, 2f)));
            Assert.IsTrue(ScanLine.Crosses(c, dir, 3f, true, new Vector3(0f, 0, -2f)), "two-sided");
            Assert.IsFalse(ScanLine.Crosses(c, dir, 3f, false, new Vector3(0f, 0, -2f)), "one-sided");
            Assert.IsFalse(ScanLine.Crosses(c, dir, 3f, true, new Vector3(1f, 0, 2f)), "beside the line");
            Assert.IsFalse(ScanLine.Crosses(c, dir, 3f, true, new Vector3(0f, 0, 4f)), "beyond its end");
            Assert.AreEqual(1f, ScanLine.Direction(1f, 90f).x, 1e-4f, "a quarter turn per second");
            Assert.IsTrue(ScanLine.Above(0.6f, 0.4f));
            Assert.IsFalse(ScanLine.Above(0.0f, 0.4f));
        }

        [Test]
        public void MotionSensorAndPressurePlateRules()
        {
            Assert.IsTrue(MotionSensor.Triggers(3.6f, 2.2f), "walking");
            Assert.IsFalse(MotionSensor.Triggers(1.8f, 2.2f), "crouch-walking");
            var plate = new Vector3(5, 0, 5);
            Assert.IsTrue(PressurePlate.Steps(plate, 0.45f, new Vector3(5.3f, 0.02f, 4.8f)));
            Assert.IsFalse(PressurePlate.Steps(plate, 0.45f, new Vector3(6f, 0.02f, 5f)), "beside the plate");
            Assert.IsFalse(PressurePlate.Steps(plate, 0.45f, new Vector3(5f, 0.6f, 5f)), "jumping over");
            Assert.IsFalse(PressurePlate.Steps(plate, 0.45f, new Vector3(5f, 3.5f, 5f)), "a floor above");
        }

        [Test]
        public void MovingLaserSweepsBetweenJumpAndCrouchHeights()
        {
            float min = 10f, max = 0f;
            for (float t = 0; t < LaserGate.DefaultMovePeriod; t += 0.01f)
            {
                float h = LaserGate.MovingHeight(t);
                min = Mathf.Min(min, h);
                max = Mathf.Max(max, h);
            }
            Assert.Less(min, 0.3f, "low enough to jump over (jump ~0.9 m)");
            Assert.Greater(max, 1.5f, "high enough to crouch under (crouched 1.1 m)");
            Assert.AreEqual(LaserGate.MovingHeight(0.3f), LaserGate.MovingHeight(0.3f + LaserGate.DefaultMovePeriod), 1e-4f);
        }

        [Test]
        public void RadioReachesNearbyRobotsOnTheSameFloor()
        {
            var sender = new Vector3(0, 0, 0);
            var robots = new[]
            {
                sender,                       // itself
                new Vector3(8, 0, 0),         // near
                new Vector3(20, 0, 0),        // too far
                new Vector3(4, 3.5f, 0),      // floor above
                new Vector3(5, 2.1f, 5),      // a drone hovering on this floor
            };
            CollectionAssert.AreEquivalent(new[] { 1, 4 }, RobotRadio.Recipients(sender, robots));
        }

        [Test]
        public void HackingRules()
        {
            var robot = Vector3.zero;
            Assert.IsTrue(Hacking.CanHackRobot(robot, Vector3.forward, new Vector3(0, 0, -1.2f), false), "from behind");
            Assert.IsTrue(Hacking.CanHackRobot(robot, Vector3.forward, new Vector3(0, 0, 1.2f), false), "from the front too: any side");
            Assert.IsFalse(Hacking.CanHackRobot(robot, Vector3.forward, new Vector3(0, 0, -1.2f), true), "not while it chases you");
            Assert.IsFalse(Hacking.CanHackRobot(robot, Vector3.forward, new Vector3(0, 0, -3f), false), "too far");
            Assert.IsTrue(Hacking.CanHackDevice(new Vector3(0, 2.2f, 0), new Vector3(1f, 0, 0)), "wall device from below");
            Assert.IsFalse(Hacking.CanHackDevice(new Vector3(0, 0, 0), new Vector3(3f, 0, 0)));
            Assert.IsTrue(Hacking.CanHackRobot(robot, Vector3.forward, new Vector3(-1.2f, 0, -0.2f), false), "from the side, a little behind");
        }

        [Test]
        public void HackProgressIsKeptWhenYouWalkAway()
        {
            var held = new HoldProgress<string>();
            string camera = "camera", guard = "guard";
            Assert.IsFalse(held.Hold(camera, 1f, 1.75f));
            Assert.IsFalse(held.Hold(guard, 0.5f, 1.75f), "another target has its own progress");
            Assert.AreEqual(1f, held.Of(camera), 1e-5f, "walking off to the guard kept the camera's progress");
            Assert.IsTrue(held.Hold(camera, 0.8f, 1.75f), "coming back finishes it");
            Assert.AreEqual(0f, held.Of(camera), "a finished target starts from zero next time");
            Assert.AreEqual(0.5f, held.Of(guard), 1e-5f);
        }

        [Test]
        public void ASeismicWaveFeelsWhoeverMovesWhenItPasses()
        {
            Assert.AreEqual(4.5f, SeismicSense.WaveRadius(0.5f, 9f), 1e-4f);
            Assert.IsTrue(SeismicSense.WaveTouches(4.6f, 4.5f, 9f, 0.016f), "the front is at the player");
            Assert.IsFalse(SeismicSense.WaveTouches(8f, 4.5f, 9f, 0.016f), "not there yet");
            float walk = SeismicSense.WaveSuspicion(0.45f, 3.6f, false, 5f, 10f);
            Assert.Greater(walk, 0.1f, "walking: felt");
            Assert.AreEqual(0f, SeismicSense.WaveSuspicion(0.45f, 0f, false, 5f, 10f), "standing still: the wave passes by");
            Assert.Less(SeismicSense.WaveSuspicion(0.45f, 1.8f, true, 5f, 10f), walk * 0.3f, "crouching: barely");
            Assert.Greater(SeismicSense.WaveSuspicion(0.45f, 6.5f, false, 5f, 10f), walk, "running: more");
            Assert.Greater(walk, SeismicSense.WaveSuspicion(0.45f, 3.6f, false, 9.5f, 10f), "weaker far out");
            Assert.AreEqual(0f, SeismicSense.WaveSuspicion(0.45f, 3.6f, false, 11f, 10f), "out of range");
        }

        [Test]
        public void TheFloorLidarSeesFeetOnTheFloorNotOnAChair()
        {
            var robot = Vector3.zero;
            var dir = Vector3.forward;
            var start = robot + Vector3.up * 0.22f;
            Assert.IsTrue(ScanLine.Crosses(start, dir, 6f, false, new Vector3(0.1f, 0f, 3f)) && !ScanLine.Above(0f, start.y), "standing on the floor in the line");
            Assert.IsTrue(ScanLine.Above(0.48f, start.y), "on a chair: above the line");
            Assert.IsTrue(ScanLine.Above(0.77f, start.y), "on a desk: above the line");
            Assert.IsFalse(ScanLine.Crosses(start, dir, 2.5f, false, new Vector3(0f, 0f, 3f)), "the line stops at the desk in between");
        }

        [Test]
        public void NewKindsAppearInTheHouseThatIntroducesThem()
        {
            var roster = new RosterSettings();
            Assert.IsEmpty(RobotRoster.Newcomers(roster.Robots, 0), "the first house has no showcase");
            var second = RobotRoster.Newcomers(roster.Robots, 1);
            CollectionAssert.Contains(second, RobotKind.Spider);
            Assert.IsTrue(RobotRoster.IsUnlocked(RobotKind.Sweeper, 0, roster), "sweepers patrol from the first house");
            // the shared second house
            {
                var l = TestHouses.Get(7, 1);
                int seed = l.Seed;
                foreach (var kind in second)
                    Assert.IsTrue(l.RobotSpawns.Exists(r => r.Kind == kind), $"seed {seed}: no {kind} in the house that introduces it");
            }
        }

        [Test]
        public void OnlyWhatARobotSensesWithGlows()
        {
            var calm = SecurityPalette.Calm;
            var (eye, ear, light, lit) = SecurityPalette.Glow(calm, true, true, true);
            Assert.AreEqual(calm, eye, "the eye: blue");
            Assert.AreEqual(SecurityPalette.Hearing, ear, "the ears: yellow");
            Assert.AreEqual(calm, light);
            Assert.IsTrue(lit);
            (eye, ear, light, lit) = SecurityPalette.Glow(calm, true, false, true);
            Assert.AreEqual(SecurityPalette.Off, eye, "blind: no blue anywhere");
            Assert.AreEqual(SecurityPalette.Hearing, light, "its light is the ears' yellow");
            (eye, ear, light, lit) = SecurityPalette.Glow(calm, true, false, false);
            Assert.AreEqual(SecurityPalette.Off, eye);
            Assert.AreEqual(SecurityPalette.Off, ear);
            Assert.IsFalse(lit, "no sensors (a lidar): nothing glows, no light");
            (eye, ear, _, _) = SecurityPalette.Glow(SecurityPalette.Alarm, false, true, true);
            Assert.AreEqual(SecurityPalette.Alarm, eye, "the alarm shows on what it has");
            Assert.AreEqual(SecurityPalette.Alarm, ear);
        }

        /// <summary>A corner camera sees nothing behind the walls it hangs by (SecurityCamera.MountWalls).</summary>
        [Test]
        public void ACameraSeesNothingBehindItsOwnWalls()
        {
            // a corner at the origin: walls 5 m long along x = 0 and z = 0, the room at +x, +z, the camera in the corner
            var walls = new List<MountWall>
            {
                new(new Plane(Vector3.right, Vector3.zero), new Bounds(new Vector3(-0.15f, 1.5f, 2.5f), new Vector3(0.3f, 3f, 5f))),
                new(new Plane(Vector3.forward, Vector3.zero), new Bounds(new Vector3(2.5f, 1.5f, -0.15f), new Vector3(5f, 3f, 0.3f))),
            };
            var eye = new Vector3(0.3f, 2.5f, 0.3f);
            Assert.IsFalse(SensorMath.BehindAny(eye, new Vector3(3f, 1f, 2f), walls), "in the room");
            Assert.IsTrue(SensorMath.BehindAny(eye, new Vector3(-1f, 1f, 2f), walls), "behind one wall");
            Assert.IsTrue(SensorMath.BehindAny(eye, new Vector3(2f, 1f, -0.5f), walls), "behind the other");
            Assert.IsFalse(SensorMath.BehindAny(eye, new Vector3(-0.2f, 1f, 20f), walls), "past the wall's end (a doorway on the same line): seen");
            Assert.IsFalse(SensorMath.BehindAny(eye, new Vector3(-1f, 1f, 2f), null), "no walls found: nothing hidden");
        }

        [Test]
        public void MotionSensorsHangUnderTheCeilingClearOfTheLamps()
        {
            int seen = 0;
            foreach (var (seed, level) in new[] { (7, 1), (42, 3), (3, 5), (11, 4) })
            {
                var l = TestHouses.Get(seed, level);
                foreach (var r in l.RobotSpawns)
                {
                    if (r.Kind != RobotKind.MotionSensor) continue;
                    int top = LevelLayout.FloorOf(r.Position.y - 0.5f);
                    int id = l.Plan.SpaceAt(top, new Vector2(r.Position.x, r.Position.z)); // (a room storeys high: its top floor's cells are void)
                    var room = l.Rooms.FirstOrDefault(x => x.Id == id);
                    Assert.IsNotNull(room, $"seed {seed}: a sensor out of any room");
                    float ceiling = LevelLayout.FloorY(room.Floor + room.Levels - 1) + LevelMetrics.WallHeight;
                    Assert.AreEqual(ceiling, r.Position.y, 0.01f, $"seed {seed}: the sensor at {r.Position} does not hang from its room's ceiling");
                    float clear = VentPlan.LampHalfOf(l, room) + MotionSensorSpot.Radius;
                    foreach (var lamp in LevelGeometry.LightSpots(l, room))
                        Assert.IsFalse(Mathf.Abs(lamp.x - r.Position.x) < clear && Mathf.Abs(lamp.y - r.Position.z) < clear,
                            $"seed {seed}: the sensor at {r.Position} hangs into the lamp at {lamp}");
                    seen++;
                }
                var sensors = l.RobotSpawns.Where(r => r.Kind == RobotKind.MotionSensor).Select(r => r.Position).ToList();
                for (int i = 0; i < sensors.Count; i++)
                    for (int j = i + 1; j < sensors.Count; j++)
                        Assert.Greater(Vector3.Distance(sensors[i], sensors[j]), 2f * MotionSensorSpot.Radius, $"seed {seed}: two sensors on one spot {sensors[i]}");
            }
            Assert.Greater(seen, 0, "some sensor in these houses");
        }

        [Test]
        public void AMotionSensorHangsNearTheMiddleOfItsRoom()
        {
            // a guarded room: the spot is the middle, or the nearest spot to it that clears the lamps
            var l = TestHouses.Get(42, 3);
            int tried = 0;
            foreach (var room in l.Rooms)
            {
                if (room.Area < 20f || MotionSensorSpot.In(l, room) is not Vector3 spot) continue;
                var lamps = LevelGeometry.LightSpots(l, room);
                var middle = new Vector2(room.Center.x, room.Center.z);
                bool middleClear = MotionSensorSpot.Clear(l, room, room.Floor + room.Levels - 1, middle, lamps, MotionSensorSpot.GratesOf(l, room));
                float off = Vector2.Distance(middle, new Vector2(spot.x, spot.z));
                if (middleClear) Assert.Less(off, 0.01f, $"room {room.Id}: its middle is clear, the sensor hangs {off:0.00} m off it");
                else Assert.Less(off, Mathf.Max(room.Bounds.width, room.Bounds.height) / 2f, $"room {room.Id}: off the middle by {off:0.00} m");
                tried++;
            }
            Assert.Greater(tried, 0, "some room to hang one in");
        }

        [Test]
        public void CargoPacksShapeAndColour()
        {
            for (byte shape = 0; shape < 8; shape++)
                for (byte color = 0; color < 6; color++)
                    Assert.AreEqual((shape, color), Detector.DecodeCargo(Detector.EncodeCargo(shape, color)));
        }
    
        [Test]
        public void ReinforcementsAreNeverHarmlessOnes()
        {
            var table = RobotRoster.DefaultRobots();
            for (int i = 0; i < 200; i++)
            {
                var k = RobotRoster.PickReinforcement(table, 5, new System.Random(i));
                Assert.AreNotEqual(RobotKind.Worker, k, "never a harmless one");
                Assert.IsFalse(RobotRoster.IsDevice(k));
            }
        }

        [Test]
        public void AHackedSpidersWebFeelsNothingForAnySpiderOfItsRoom()
        {
            var room = new Rect(0f, 0f, 6f, 5f);
            var next = new Rect(6f, 0f, 4f, 5f);
            Assert.IsTrue(SpiderBot.WebLive(room, new[] { (room, false), (next, true) }), "a hacked spider next door changes nothing here");
            // two spiders of one room string the very same wires: hacking either silences the web for both
            Assert.IsFalse(SpiderBot.WebLive(room, new[] { (room, false), (room, true) }));
            Assert.IsFalse(SpiderBot.WebLive(room, new[] { (room, true) }));
        }

        [Test]
        public void TheSpidersWebIsAMazeOfSheetsAwayFromTheDoors()
        {
            var room = new Rect(0f, 0f, 10f, 5f);
            var none = new List<Vector3>();
            var web = SpiderWebs.Plan(room, 0f, none, new System.Random(3));
            Assert.Greater(web.Count, 2, "a few wires across the room");
            Assert.LessOrEqual(web.Count, 6, "not a mess");
            for (int i = 0; i < web.Count; i++)
            {
                var w = web[i];
                Assert.AreEqual(w.A.x, w.B.x, 1e-4f, "across the shorter side");
                Assert.Less(w.A.y, 0.1f, "from the floor…");
                Assert.Greater(w.Top, LevelMetrics.WallHeight, "…up into the ceiling: a whole sheet, anchored in it");
                // its wall end a little into the wall (the face is half a wall in from the rect), its gap end free
                float wallFace = LevelMetrics.WallThickness / 2f;
                float wallEnd = i % 2 == 0 ? w.A.z - room.yMin : room.yMax - w.B.z;
                Assert.That(wallEnd, Is.InRange(wallFace - 0.08f, wallFace - 0.01f), $"wire {i}: spun from inside the wall");
                // a gap at alternating ends: the way through zig-zags
                bool gapAtFar = w.B.z < room.yMax - 0.5f;
                Assert.AreEqual(i % 2 == 0, gapAtFar, $"wire {i}");
            }
            // a door in a long wall: no wire runs past it
            var door = new List<Vector3> { new(web[1].A.x, 0f, 0f) };
            foreach (var w in SpiderWebs.Plan(room, 0f, door, new System.Random(3)))
                Assert.Greater(Mathf.Abs(w.A.x - door[0].x), 1f);

            var s = web[0];
            var onIt = new Vector3(s.A.x, 0f, (s.A.z + s.B.z) / 2f);
            Assert.IsTrue(SpiderWebs.Touches(s, onIt, 1.8f), "walking into it");
            Assert.IsFalse(SpiderWebs.Touches(s, onIt + Vector3.right * 0.6f, 1.8f), "beside it");
            Assert.IsTrue(SpiderWebs.Touches(s, onIt + Vector3.up * 1.2f, 1.8f), "no jumping over it");
            Assert.IsTrue(SpiderWebs.Touches(s, onIt, 0.9f), "no crawling under it");
            Assert.IsFalse(SpiderWebs.Touches(s, new Vector3(s.A.x, 0f, s.B.z + 0.6f), 1.8f), "through the gap at its end");
        }

        [Test]
        public void TheSpidersSheetsLeanAFewDegreesAndSomeHangOnTheWallsAndTheCeiling()
        {
            var room = new Rect(0f, 0f, 10f, 5f);
            var none = new List<Vector3>();
            var plain = SpiderWebs.Plan(room, 0f, none, new System.Random(3));
            var leant = SpiderWebs.Plan(room, 0f, none, new System.Random(3), look: new System.Random(5));
            Assert.AreEqual(plain.Count, leant.Count, "the lean draws from its own stream: the maze stays");
            bool both = false;
            for (int i = 0; i < leant.Count; i++)
            {
                Assert.AreEqual(plain[i].A, leant[i].A);
                float lean = Mathf.Abs(leant[i].Lean);
                Assert.That(lean, Is.InRange(SpiderWebs.LeanMin, SpiderWebs.LeanMax), $"sheet {i}: about 5°");
                var (_, turn, size) = SpiderWebs.Pose(leant[i]);
                var up = turn * Vector3.up;
                Assert.AreEqual(lean, Vector3.Angle(up, Vector3.up), 0.01f, "the model leans as much");
                Assert.AreEqual(leant[i].Height, (up * size.y).y, 1e-3f, "and still reaches the ceiling");
            }
            for (int seed = 0; seed < 8; seed++)
                foreach (var w in SpiderWebs.Plan(room, 0f, none, new System.Random(3), look: new System.Random(seed)))
                    both |= w.Lean < 0f != leant[0].Lean < 0f;
            Assert.IsTrue(both, "either way");
            // a leaning sheet is touched where the body's middle meets it, not at its foot line
            var s = leant[0];
            var (_, t0, _) = SpiderWebs.Pose(s);
            var tilt = t0 * Vector3.up;
            var mid = new Vector3(tilt.x, 0f, tilt.z) * (0.9f / tilt.y);
            var onIt = new Vector3(s.A.x, 0f, (s.A.z + s.B.z) / 2f) + mid;
            Assert.IsTrue(SpiderWebs.Touches(s, onIt, 1.8f));

            int walls = 0, ceilings = 0;
            for (int seed = 0; seed < 20; seed++)
                foreach (var w in SpiderWebs.Dressing(room, 0f, none, new System.Random(seed)))
                {
                    var (at, turn, size) = SpiderWebs.Pose(w);
                    var up = turn * Vector3.up * size.y;
                    var far = at + up;                                     // the sheet's far edge
                    Assert.That(far.x, Is.InRange(room.xMin, room.xMax), "inside the room");
                    Assert.That(far.z, Is.InRange(room.yMin, room.yMax));
                    if (w.Kind == SpiderWebs.Place.Wall)
                    {
                        walls++;
                        Assert.Greater(w.A.y, 1.2f, "high on the wall: walking under it");
                        Assert.Greater(w.Top, LevelMetrics.WallHeight, "into the ceiling");
                        // its top on the wall's face: the nearest wall of the room's rect, half a wall in
                        float toWall = Mathf.Min(far.x - room.xMin, room.xMax - far.x, far.z - room.yMin, room.yMax - far.z);
                        Assert.AreEqual(LevelMetrics.WallThickness / 2f + SpiderWebs.OffWall, toWall, 0.02f, "leaning onto the wall");
                        Assert.IsFalse(SpiderWebs.Touches(w, new Vector3(5f, 0f, 2.5f), 1.8f), "not in the middle of the room");
                    }
                    else
                    {
                        Assert.AreEqual(SpiderWebs.Place.Ceiling, w.Kind);
                        ceilings++;
                        Assert.That(at.y, Is.GreaterThanOrEqualTo(LevelMetrics.WallHeight), "its edge in the ceiling");
                        Assert.That(far.y, Is.InRange(LevelMetrics.WallHeight - 0.2f, LevelMetrics.WallHeight), "drooping a little under it");
                        Assert.IsFalse(SpiderWebs.Touches(w, new Vector3(at.x, 0f, at.z), 1.8f), "out of reach");
                    }
                }
            Assert.Greater(walls, 10);
            Assert.Greater(ceilings, 10);
        }

        [Test]
        public void APressurePlateShowsThatItIsArmed()
        {
            var plate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Sensors/SensorPlate.prefab").GetComponent<PressurePlate>();
            Assert.IsFalse(plate.GlowEyes, "it does not see");
            Assert.That(plate.StateLine, Is.InRange(1f, 2f), "its line really glows: armed and dead must not look alike");
            Assert.IsNotEmpty(plate.Status.Renderers, "nothing to show its state on");
            foreach (var path in new[] { "Sensors/SensorLidar", "Robots/RobotVacuum", "Robots/RobotSpider" }) // the others with no eye and no ear
            {
                var d = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{path}.prefab").GetComponent<Detector>();
                Assert.IsFalse(d.GlowEyes || d.GlowEars, path);
                Assert.That(d.StateLine, Is.InRange(0.8f, 2f), $"{path}: armed and hacked must not look alike");
                Assert.IsNotEmpty(d.Status.Renderers, $"{path}: nothing to show its state on");
            }
        }
    }
}
