using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The drone in the game (Tools/Blender/drones, DroneBuilder): its parts are where the rules have them, it falls on its legs, its net is there while it has one.</summary>
    public class DroneTests
    {
        const float Step = 1f / 60f;

        static GameObject Shell => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Robots/RobotDrone.prefab");

        sealed class Flyer : System.IDisposable
        {
            readonly AssembledRobot m_Robot = new(Shell);
            public readonly RobotAnimator Anim;
            public readonly RobotController Robot;
            public readonly RobotBody Body;
            public readonly DroneBody Drone;
            public Transform At => m_Robot.Go.transform;
            public float Hover => Robot.Traits.HoverHeight;

            public Flyer()
            {
                Anim = At.GetComponent<RobotAnimator>();
                Robot = At.GetComponent<RobotController>();
                At.position = new Vector3(700f, Hover, 700f); // (away from anything another test left behind)
                Anim.Setup();
                Body = At.GetComponent<RobotParts>().Body;
                Drone = Body.GetComponent<DroneBody>();
            }

            public void For(float seconds, float speed = 0f, System.Action each = null)
            {
                for (float t = 0f; t < seconds; t += Step)
                {
                    At.position += At.forward * (speed * Step);
                    Anim.Tick(Step);
                    each?.Invoke();
                }
            }

            public void Switch(bool off)
            {
                var state = DetectorSnapshot.Initial;
                state.Hacked = off;
                Robot.ApplyReplicated(state);
            }

            public Vector3 Local(Vector3 world) => At.InverseTransformPoint(world);
            /// <summary>The lowest of its four feet (Tools/Blender/drones/drone.py legs), height over the floor.</summary>
            public float Lowest => new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }.Min(c => Body.Model.TransformPoint(new Vector3(0.178f * c.Item1, -DroneFlight.Feet, 0.16f * c.Item2)).y);
            public void Dispose() => m_Robot.Dispose();
        }

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            Assert.IsEmpty(Shell.GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Drone, Shell.GetComponent<Detector>().Kind);
            var definition = Shell.GetComponent<RobotParts>().Definition;
            foreach (var r in definition.Body.GetComponentsInChildren<Renderer>(true).Except(definition.Body.Lens))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
            Assert.IsNotNull(definition.Sounds.Motor, "its propellers are heard");
            Assert.Greater(definition.Sounds.MotorFullSpeed, 0f, "only as it goes");
            Assert.AreEqual(AudioRules.VoicePitch(RobotKind.Drone), definition.Sounds.VoicePitch, 1e-5f);
        }

        [Test]
        public void EachPropellerTurnsOnItsOwnMotorAndTheTubePointsAhead()
        {
            using var f = new Flyer();
            var rotors = f.Drone.Rotors;
            for (int i = 0; i < 4; i++)
            {
                var at = f.Local(rotors[i].position);
                Assert.AreEqual(i < 2, at.z > 0f, $"propeller {i}: the front pair first");
                Assert.AreEqual(i % 2 == 0, at.x < 0f, $"propeller {i}: left, right");
                var blades = rotors[i].GetComponentInChildren<MeshFilter>();
                Assert.IsNotNull(blades, $"propeller {i}");
                Assert.Less(Vector3.Distance(at, f.Local(blades.transform.TransformPoint(blades.sharedMesh.bounds.center))), 0.06f, $"propeller {i} on its axis");
            }
            var muzzle = f.Robot.Muzzle;
            Assert.IsNotNull(muzzle);
            var way = f.At.InverseTransformDirection(muzzle.forward);
            Assert.Greater(way.z, 0.95f, "forward");
            Assert.Less(way.y, 0f, "a little down");
            var lens = f.Local(f.Body.Lens[0].bounds.center);
            Assert.Greater(lens.z, 0.15f, "it looks from its front");
            Assert.Less(Vector3.Distance(lens, f.Local(f.Robot.Eye.position)), 0.02f, "from its lens");
        }

        [Test]
        public void SwitchedOffItComesDownOnItsLegsWithItsCapsuleAndGoesUpAgain()
        {
            using var f = new Flyer();
            f.For(1f);
            Assert.Greater(f.Lowest, 1.5f, "it hangs over heads");
            f.Switch(true);
            f.For(4f, 0f, () => Assert.Greater(f.Lowest, -0.02f, "never through the floor"));
            Assert.AreEqual(0f, f.Lowest, 0.03f, "on the floor");
            Assert.Greater(f.Body.Model.up.y, 0.99f, "on its legs");
            Assert.AreEqual(0f, f.Body.Model.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y), 0.06f, "the model's feet are where the rule has them");
            var capsule = f.At.GetComponentInChildren<CapsuleCollider>();
            Assert.AreEqual(f.Body.Model.position.y, capsule.transform.TransformPoint(capsule.center).y, 0.08f, "what is hit and hacked is where it lies");
            f.Switch(false);
            f.For(5f);
            Assert.Greater(f.Lowest, 1.5f, "back in the air");
        }

        [Test]
        public void ItsNetIsUnderItUntilItIsThrown()
        {
            using var f = new Flyer();
            f.For(0.1f);
            Assert.IsTrue(f.Drone.RolledNet.activeInHierarchy);
            f.Robot.SetMode((byte)RobotState.Chase | 0x10);
            Assert.AreEqual(RobotState.Chase, f.Robot.State, "the bit is not a part of the state");
            f.For(0.1f);
            Assert.IsFalse(f.Drone.RolledNet.activeSelf, "thrown");
            f.Robot.SetMode((byte)RobotState.Patrol);
            f.For(0.1f);
            Assert.IsTrue(f.Drone.RolledNet.activeSelf, "a new one from the dock");
        }

        [Test]
        public void ThePlayerAndTheDroneHaveTheSameNet()
        {
            var body = Shell.GetComponent<RobotParts>().Definition.Body.GetComponent<DroneBody>();
            var player = TestAssets.Player.GetComponent<Player.PlayerController>();
            Assert.IsNotNull(body.NetPrefab);
            Assert.AreSame(body.NetPrefab, player.NetPrefab);
            Assert.AreEqual(new NetShape().Points.Length, body.NetPrefab.Filter.sharedMesh.vertexCount, "the saved mesh is this pattern's: rebuild ThrownNet");
        }

        [Test]
        public void EveryStateFitsUnderTheNetsBit()
        {
            foreach (RobotState s in System.Enum.GetValues(typeof(RobotState))) Assert.Less((int)s, 0x10, s.ToString());
        }
    }
}
