using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The worker's truck in the game (Tools/Blender/workers, WorkerBuilder): its parts are where the rules have them and move as the rules say.</summary>
    public class WorkerTruckTests
    {
        const float Step = 1f / 60f;

        static GameObject Shell => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Robots/RobotWorker.prefab");

        sealed class Truck : System.IDisposable
        {
            readonly AssembledRobot m_Robot = new(Shell);
            public readonly RobotAnimator Anim;
            public readonly RobotController Robot;
            public readonly RobotBody Body;
            public readonly TruckBody Wheels;
            public Transform At => m_Robot.Go.transform;

            public Truck()
            {
                At.position = new Vector3(500f, 0f, 500f); // (away from anything another test left behind)
                Anim = At.GetComponent<RobotAnimator>();
                Robot = At.GetComponent<RobotController>();
                Anim.Setup();
                Body = At.GetComponent<RobotParts>().Body;
                Wheels = Body.GetComponent<TruckBody>();
            }

            public void For(float seconds, float speed = 0f, float turn = 0f, System.Action each = null)
            {
                for (float t = 0f; t < seconds; t += Step)
                {
                    At.Rotate(0f, turn * Step, 0f);
                    At.position += At.forward * (speed * Step);
                    Anim.Tick(Step);
                    each?.Invoke();
                }
            }

            public Vector3 Local(Vector3 world) => At.InverseTransformPoint(world);
            public void Dispose() => m_Robot.Dispose();
        }

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            Assert.IsEmpty(Shell.GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Worker, Shell.GetComponent<Detector>().Kind);
            var definition = Shell.GetComponent<RobotParts>().Definition;
            foreach (var r in definition.Body.GetComponentsInChildren<Renderer>(true).Except(definition.Body.Lens))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
            Assert.AreEqual(1, definition.Body.Lens.Length);
            Assert.IsNotNull(definition.Sounds.Motor, "its wheels are heard");
            Assert.Greater(definition.Sounds.MotorFullSpeed, 0f, "only as it goes");
            Assert.AreEqual(AudioRules.VoicePitch(RobotKind.Worker), definition.Sounds.VoicePitch, 1e-5f);
        }

        [Test]
        public void ItSeesFromItsLeftHeadlampAndStandsOnFourWheels()
        {
            using var truck = new Truck();
            var lens = truck.Local(truck.Body.Lens[0].bounds.center);
            Assert.Greater(lens.z, 0.5f, "ahead");
            Assert.AreEqual(0.405f, lens.y, 0.02f);
            Assert.Less(lens.x, -0.1f, "on its left");
            Assert.Less(Vector3.Distance(lens, truck.Local(truck.Robot.Eye.position)), 0.02f, "it looks from its lens");
            var wheels = truck.Wheels.Wheels;
            for (int i = 0; i < 4; i++)
            {
                var hub = truck.Local(wheels[i].position);
                Assert.AreEqual(i < 2, hub.z > 0f, $"wheel {i}: the front pair first");
                Assert.AreEqual(i % 2 == 0, hub.x < 0f, $"wheel {i}: left, right");
                Assert.AreEqual(TruckRide.HalfTrack, Mathf.Abs(hub.x), 0.02f);
                Assert.AreEqual(0f, truck.Local(wheels[i].GetComponentInChildren<Renderer>().bounds.min).y, 0.012f, $"wheel {i} on the floor");
            }
            Assert.AreEqual(TruckRide.Wheelbase, truck.Local(wheels[0].position).z - truck.Local(wheels[2].position).z, 0.01f);
        }

        [TestCase(1.6f)]
        [TestCase(-1f)]
        public void ItsWheelsRollAsFarAsItGoesAndStayOnTheFloor(float speed)
        {
            using var truck = new Truck();
            truck.For(2f, speed);
            var wheel = truck.Wheels.Wheels[2];
            var last = wheel.localRotation;
            float rolled = 0f;
            truck.For(1f, speed, 0f, () =>
            {
                rolled += Mathf.Asin(Mathf.Clamp((Quaternion.Inverse(last) * wheel.localRotation * Vector3.up).z, -1f, 1f)); // (its top goes forward)
                last = wheel.localRotation;
                Assert.AreEqual(TruckRide.WheelRadius, truck.Local(wheel.position).y, 1e-3f);
            });
            Assert.AreEqual(speed, rolled * TruckRide.WheelRadius, Mathf.Abs(speed) * 0.05f);
        }

        [Test]
        public void TurningItSteersAndTheBodyLeansOverItsWheels()
        {
            using var truck = new Truck();
            truck.For(1.5f, 1.6f, 80f);
            Assert.Greater(Vector3.SignedAngle(truck.At.forward, Vector3.ProjectOnPlane(Vector3.Cross(truck.Wheels.Wheels[0].right, Vector3.up), Vector3.up), Vector3.up), 5f, "the front wheels turn right");
            Assert.Greater(Mathf.DeltaAngle(0f, truck.Body.Model.localEulerAngles.z), 0.5f, "it leans out of the turn");
        }

        [Test]
        public void TheGripperComesDownOnTheThingThoughTheBodyBows([Values(SwingKind.Pickup, SwingKind.PutDown, SwingKind.Lift)] SwingKind kind)
        {
            using var truck = new Truck();
            const float seconds = 1.8f;
            float surface = kind == SwingKind.Lift ? 0.45f : 0f;
            var target = CargoMotion.Over(CargoMotion.Target(kind, surface));
            truck.For(0.2f);
            truck.Anim.HandleCargo(kind, seconds, surface);
            truck.For(seconds * CargoMotion.TouchAt);
            var wrist = truck.Local(truck.Body.ArmHand.position);
            Assert.Less(Vector3.Distance(target, wrist), 0.03f, $"{wrist}");
            Assert.Greater(Mathf.DeltaAngle(0f, truck.Body.Model.localEulerAngles.x), 1f, "bowed under the reach");
        }

        [Test]
        public void TheLinksMeetAtTheElbowAndTheWrist()
        {
            using var truck = new Truck();
            truck.For(0.2f);
            truck.Anim.HandleCargo(SwingKind.Pickup, 1.8f);
            truck.For(1.8f, 0f, 0f, () =>
            {
                Vector3 End(Transform link, float length) => link.TransformPoint(Vector3.up * length);
                Assert.Less(Vector3.Distance(End(truck.Body.ArmUpper, CargoMotion.UpperLength), truck.Body.ArmFore.position), 2e-3f);
                Assert.Less(Vector3.Distance(End(truck.Body.ArmFore, CargoMotion.ForeLength), truck.Body.ArmHand.position), 2e-3f);
            });
            // the model's links are as long as the rule's: each mesh runs from its joint to the next
            foreach (var (link, length) in new[] { (truck.Body.ArmUpper, CargoMotion.UpperLength), (truck.Body.ArmFore, CargoMotion.ForeLength) })
            {
                var mesh = link.GetChild(0).GetComponent<MeshFilter>();
                var top = link.InverseTransformPoint(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.max));
                var bottom = link.InverseTransformPoint(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.min));
                Assert.AreEqual(length, Mathf.Max(top.y, bottom.y), 0.07f, link.name);
                Assert.AreEqual(0f, Mathf.Min(top.y, bottom.y), 0.07f, link.name);
            }
        }
    }
}
