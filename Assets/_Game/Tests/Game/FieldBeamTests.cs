using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The light a robot shines is the zone drawn for it (<see cref="FieldBeam"/>): the same lens, axis, opening and reach; a blind robot shines none.</summary>
    public class FieldBeamTests
    {
        /// <summary>The camera's lens was left out of its status parts: it stayed blue in an alarm and lit when hacked.</summary>
        [Test]
        public void TheCamerasLensShowsItsState()
        {
            var camera = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Sensors/SecurityCamera.prefab").GetComponent<SecurityCamera>();
            Assert.IsNotEmpty(camera.Status.Renderers);
            foreach (var r in camera.Status.Renderers) StringAssert.StartsWith("Eye", r.name);
        }

        /// <summary>A red light over a blue zone was a dirty mix: the zone wears the colour its light and eyes have.</summary>
        [Test]
        public void TheZoneIsTheColourOfItsDetectorsState()
        {
            Check<RobotController>("Robots/RobotGuard", (d, at) =>
            {
                d.SetMode((byte)RobotState.Patrol);
                at(SecurityPalette.Calm);
                d.SetMode((byte)RobotState.Chase);
                at(SecurityPalette.Alarm);
                Assert.AreEqual(SecurityPalette.Alarm, d.Status.Light.color, "and its light");
            });
            Check<RobotController>("Robots/RobotThumper", (d, at) =>
            {
                d.SetMode((byte)RobotState.Patrol);
                at(SecurityPalette.Hearing);
                d.SetMode((byte)RobotState.Chase);
                at(SecurityPalette.Alarm);
            });
            Check<SecurityCamera>("Sensors/SecurityCamera", (d, at) =>
            {
                at(SecurityPalette.Calm);
                d.SetMode(2);
                at(SecurityPalette.Alarm);
                Assert.AreEqual(SecurityPalette.Alarm, d.Spot.color, "and its light");
            });
            Check<MotionSensor>("Sensors/SensorMotion", (d, at) =>
            {
                foreach (var phase in new[] { MotionPhase.Idle, MotionPhase.Tracking, MotionPhase.Scanning, MotionPhase.Intruder })
                {
                    d.SetVariant((sbyte)phase);
                    at(SecurityPalette.ForMotion(phase));
                }
            });
        }

        static void Check<T>(string path, System.Action<T, System.Action<Color>> states) where T : Detector
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{path}.prefab"));
            try
            {
                MadeOfParts.Assemble(go);
                var detector = go.GetComponent<T>();
                detector.RefreshStatus();
                states(detector, colour =>
                {
                    Assert.IsTrue(detector.Field(out var zone), path);
                    Assert.AreEqual(colour, zone.Color, path);
                });
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>A device shows itself by its lamps: a light over the turret threw its ragged shadow round it, the motion sensor's lay on the floor as a small zone that was not there.</summary>
        [Test]
        public void ADeviceShinesNoLightOfItsOwn()
        {
            foreach (string path in new[] { "Robots/RobotTurret", "Robots/RobotVacuum", "Robots/RobotSpider", "Sensors/SensorMotion", "Sensors/SensorLidar", "Sensors/SensorPlate" })
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{path}.prefab"));
                try
                {
                    MadeOfParts.Assemble(go);
                    Assert.IsEmpty(go.GetComponentsInChildren<Light>(true), path);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        /// <summary>
        /// Every laser is red on the screen, in a dark room too: blended over the picture, not brightened by the eye's
        /// adaptation (Stealth/Beam), with next to no green and blue, and no brighter than the tonemapper shows as red.
        /// </summary>
        [Test]
        public void EveryLaserIsRedNotWhite()
        {
            foreach (string name in new[] { "Laser", "LaserCore", "LaserGlow", "GunLaser", "GunDot" })
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/Materials/FX/{name}.mat");
                Assert.AreEqual("Stealth/Beam", mat.shader.name, name);
                var c = mat.GetColor("_BaseColor");
                Assert.That(c.r, Is.InRange(0.2f, 0.6f), $"{name}: past about 1 on the screen (exposure is some 2.5 times) a red turns orange");
                Assert.Less(Mathf.Max(c.g, c.b), c.r * 0.05f, $"{name}: a deep red");
            }
        }

        [Test]
        public void EverySeeingRobotsLightIsItsZoneAndGoesOutWithIt()
        {
            int seeing = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab Robot", new[] { "Assets/_Game/Prefabs/Robots" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (!prefab.TryGetComponent<RobotController>(out _)) continue;
                var go = Object.Instantiate(prefab, new Vector3(3f, 1f, -2f), Quaternion.Euler(0f, 37f, 0f));
                try
                {
                    MadeOfParts.Assemble(go);
                    var robot = go.GetComponent<RobotController>();
                    if (!robot.Senses.HasEyes)
                    {
                        Assert.IsNull(robot.Status.Light, $"{prefab.name}: blind — nothing for it to light");
                        Assert.IsEmpty(go.GetComponentsInChildren<Light>(true), prefab.name);
                        continue;
                    }
                    Assert.IsNotNull(robot.Status.Light, prefab.name);
                    robot.RefreshStatus();
                    Assert.IsTrue(robot.Field(out var zone), prefab.name);
                    if (zone.Kind != FieldKind.Cone) continue;
                    seeing++;
                    var light = robot.Status.Light;
                    Assert.IsTrue(light.enabled, prefab.name);
                    Assert.Less(Vector3.Distance(zone.From, light.transform.position), 1e-3f, $"{prefab.name}: from the lens");
                    Assert.Less(Vector3.Angle(zone.Forward, light.transform.forward), 0.1f, $"{prefab.name}: along its axis");
                    Assert.AreEqual(zone.Angle, light.spotAngle, 1e-2f, $"{prefab.name}: as wide");
                    Assert.AreEqual(zone.Range, light.range, 1e-2f, $"{prefab.name}: as far");
                    Assert.LessOrEqual(LightBudget.Cost(light.type, light.range), LightBudget.SmallCost, $"{prefab.name}: a small light for the shadow budget");
                    Assert.LessOrEqual(light.spotAngle, LightBudget.WideSpot, $"{prefab.name}: not counted as a room lamp");

                    var off = DetectorSnapshot.Initial;
                    off.Hacked = true;
                    robot.ApplyReplicated(off);
                    Assert.IsFalse(light.enabled, $"{prefab.name}: hacked — no zone, no light");

                    // asleep on its dock from the start: out, yet already its beam's size for the shadow budget
                    light.range = 1f;
                    var asleep = DetectorSnapshot.Initial;
                    asleep.Mode |= 0x80;
                    robot.ApplyReplicated(asleep);
                    Assert.IsTrue(robot.RestingShown, prefab.name);
                    Assert.IsFalse(light.enabled, $"{prefab.name}: asleep — no light");
                    Assert.AreEqual(zone.Range, light.range, 1e-2f, $"{prefab.name}: shaped while out");
                }
                finally { Object.DestroyImmediate(go); }
            }
            Assert.Greater(seeing, 8, "the robots with eyes were looked at");
        }
    }
}
