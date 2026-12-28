using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Run = Stealth.Tests.GuardTests.Run;

namespace Stealth.Tests
{
    /// <summary>The nurse (Tools/Blender/nurses): one machine in three dresses, moved by the takes of her files (<see cref="NurseTakes"/>, <see cref="RobotTakes"/>).</summary>
    public class NurseTests
    {
        const float Step = 1f / 60f;

        static readonly string[] Looks = { "RobotNurse", "RobotNurseCorset", "RobotNurseMicro" };

        static readonly RobotTake[] Hers =
        {
            RobotTake.Idle, RobotTake.Needle, RobotTake.Hip, RobotTake.Notice, RobotTake.Alert, RobotTake.Ride, RobotTake.Chase,
            RobotTake.Draw, RobotTake.Fight, RobotTake.Rush, RobotTake.Stow, RobotTake.Drag, RobotTake.Off,
            RobotTake.Jab, RobotTake.Plunge, RobotTake.Hook, RobotTake.Smash, RobotTake.Swing, RobotTake.Scoop,
        };

        static RobotBody Body(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Robots/{name}.prefab").GetComponent<RobotParts>().Definition.Body;

        static RobotBody Body(Run run) => run.Go.GetComponent<RobotParts>().Body;

        [Test]
        public void HerLooksAreOneMachineInThreeDresses()
        {
            var bodies = Looks.Select(Body).ToArray();
            SkinnedMeshRenderer Skin(RobotBody body, string name) => body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(s => s.name == name);
            foreach (var body in bodies)
            {
                foreach (var part in new[] { "Accent", "Body" })
                    foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                        Assert.IsNotNull(Skin(body, part).sharedMaterial.GetTexture(map), $"{body.name}: {part} {map}");
                Assert.AreSame(Skin(bodies[0], "Accent").sharedMaterial, Skin(body, "Accent").sharedMaterial, $"{body.name}: the machine is the same");
                Assert.AreSame(bodies[0].GetComponent<RobotTakes>().Animator.runtimeAnimatorController, body.GetComponent<RobotTakes>().Animator.runtimeAnimatorController, $"{body.name}: the takes are the same");
            }
            CollectionAssert.AllItemsAreUnique(bodies.Select(b => Skin(b, "Body").sharedMesh), "each look its own dress");
            CollectionAssert.AllItemsAreUnique(bodies.Select(b => Skin(b, "Body").sharedMaterial.GetTexture("_BaseMap")), "with maps of its own");
        }

        [Test]
        public void EveryTakeOfHersIsInHerAnimator()
        {
            var controller = (AnimatorController)Body(Looks[0]).GetComponent<RobotTakes>().Animator.runtimeAnimatorController;
            var states = controller.layers[0].stateMachine.states.ToDictionary(s => s.state.name, s => s.state);
            CollectionAssert.AreEquivalent(Hers.Select(t => t.ToString()), states.Keys);
            AnimationClip Clip(RobotTake take) => (AnimationClip)states[take.ToString()].motion;
            foreach (var take in Hers)
            {
                Assert.AreEqual(take.ToString(), Clip(take).name);
                Assert.AreEqual(!RobotTakeRules.Strikes(take) && take is not (RobotTake.Needle or RobotTake.Notice or RobotTake.Draw or RobotTake.Stow or RobotTake.Off), Clip(take).isLooping, $"{take} goes round");
                Assert.AreEqual(RobotTakeRules.Strikes(take), states[take.ToString()].timeParameterActive, $"{take}: only a blow is played by its attack's time");
            }
            Assert.AreEqual(NurseTakes.NeedleTime, Clip(RobotTake.Needle).length, 0.05f, "the look at her needle is seen through");
            Assert.AreEqual(NurseTakes.NoticeTime, Clip(RobotTake.Notice).length, 0.05f, "her start too");
            Assert.AreEqual(NurseTakes.DrawTime, Clip(RobotTake.Draw).length, 0.05f, "the mallet drawn");
            Assert.AreEqual(NurseTakes.StowTime, Clip(RobotTake.Stow).length, 0.05f, "and put back");
            Assert.AreEqual(NurseTakes.HipTime, Clip(RobotTake.Hip).length, 0.05f, "so is the hand on her hip");
        }

        [Test]
        public void SheStandsUprightWithHerPartsWhereTheyBelong([ValueSource(nameof(Looks))] string name)
        {
            using var run = new Run(name);
            run.For(0.5f);
            var body = Body(run);
            Vector3 Local(Vector3 p) => run.Go.transform.InverseTransformPoint(p);
            Assert.AreEqual(RobotTake.Idle, run.Takes.Take);
            Assert.IsNotNull(run.Takes.Wheel, "she rides a wheel");
            Assert.IsEmpty(run.Takes.Legs, "she has no feet");
            var lens = Local(body.Lens[0].bounds.center);
            Assert.AreEqual(1.62f, lens.y, 0.1f, "her lens at the height of her face");
            Assert.Greater(lens.z, 0.05f, "and ahead of it: she faces the way she rides");
            Assert.Less(Vector3.Distance(Local(body.Eye.position), lens), 0.15f, "she looks from her lens");
            Assert.Less(Local(run.Takes.Hand.position).x, -0.1f, "the arm she drags with is the left one");
            Assert.AreEqual(run.Takes.WheelRadius * 2f, run.Takes.Wheel.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.size.y, 0.02f, "her wheel as big as it rolls");
            Assert.AreEqual(run.Takes.WheelRadius, Local(run.Takes.Wheel.position).y, 0.015f, "and on the floor");
            Assert.Greater(Vector3.Dot(run.Takes.Wheel.right, run.Go.transform.right), 0.98f, "its axle across her way");
            Assert.Greater(Local(body.WeaponStowed.GetComponent<Renderer>().bounds.center).x, 0.1f, "the mallet on her right hip");
        }

        [TestCase(1.6f)]
        [TestCase(-1f)]
        public void HerWheelRollsAsFarAsSheGoes(float speed)
        {
            using var run = new Run(Looks[0]);
            run.For(1.5f, Vector3.forward * speed);
            float rolled = 0f;
            var last = run.Takes.Wheel.localRotation;
            run.For(1f, Vector3.forward * speed, 0f, () =>
            {
                var turn = Quaternion.Inverse(last) * run.Takes.Wheel.localRotation;
                rolled += Mathf.Asin(Mathf.Clamp((turn * Vector3.up).z, -1f, 1f)); // (its top goes forward with her)
                last = run.Takes.Wheel.localRotation;
            });
            Assert.AreEqual(speed, rolled * run.Takes.WheelRadius, Mathf.Abs(speed) * 0.05f);
        }

        [Test]
        public void HerTakeFollowsWhatSheDoes()
        {
            using var run = new Run(Looks[0]);
            RobotTake After(int mode, float speed, float seconds = 1f)
            {
                run.Robot.SetMode((byte)mode);
                run.For(seconds, Vector3.forward * speed);
                return run.Takes.Take;
            }
            Assert.AreEqual(RobotTake.Ride, After((int)RobotState.Patrol, 1.6f));
            Assert.AreEqual(RobotTake.Alert, After((int)RobotState.Alerted, 0f, 1.5f), "once she has stopped and started");
            Assert.AreEqual(RobotTake.Chase, After((int)RobotState.Chase, 3.6f));
            Assert.AreEqual(RobotTake.Rush, After((int)RobotState.Chase | Armed, 3.6f, 1.5f), "once she has drawn her mallet");
            Assert.AreEqual(RobotTake.Fight, After((int)RobotState.Chase | Armed, 0f));
            Assert.IsTrue(Body(run).WeaponDrawn.activeInHierarchy, "the mallet is in her hand");
            Assert.AreEqual(RobotTake.Idle, After((int)RobotState.Patrol, 0f, 1.5f), "once she has put it back");
            Assert.IsFalse(Body(run).WeaponDrawn.activeInHierarchy, "and back on her belt");
        }

        [Test]
        public void ANeedleBlowIsLeftOffForARobot()
        {
            using var run = new Run(Looks[0]);
            run.For(0.5f);
            run.Body.Telegraph(run.Robot.Traits.Attack, run.Robot.Traits.Windup);
            run.For(0.3f);
            Assert.IsTrue(RobotTakeRules.Strikes(run.Takes.Take), "she draws the needle back");
            run.Robot.SetMode((byte)((int)RobotState.Alerted | Armed));
            run.For(0.1f);
            Assert.AreEqual(RobotTake.Draw, run.Takes.Take, "a servant with a body: the mallet at once");
        }

        [Test]
        public void HerHandsAreReadyInTime()
        {
            using var run = new Run(Looks[0]);
            var traits = run.Robot.Traits;
            Assert.LessOrEqual(NurseTakes.DrawTime, traits.WarningTime, "the mallet is drawn while she warns the robot");
            // (the soonest there is: the body lies at her wheel as her last blow at a robot lands)
            Assert.Less(BlowRules.After + NurseTakes.HomeAt, traits.LiftTime, "and back on her belt before she has a body to drag");
        }

        /// <summary>The bit of a robot's mode that says it is after another robot (<see cref="RobotController.ArmedShown"/>).</summary>
        const byte Armed = 0x20;

        [Test]
        public void HerMalletGoesFromHerBeltToHerHandAndBackWithoutAJump([ValueSource(nameof(Looks))] string name, [Values(0f, 3.6f)] float speed)
        {
            using var run = new Run(name);
            var body = Body(run);
            var velocity = Vector3.forward * speed;
            run.For(1f, velocity);
            var belt = body.WeaponStowed.GetComponent<Renderer>();
            var hand = body.WeaponDrawn.GetComponent<Renderer>();
            Vector3 Local(Vector3 p) => run.Go.transform.InverseTransformPoint(p);
            Vector3 Mallet() => Local((body.WeaponDrawn.activeSelf ? hand : belt).bounds.center);
            var hung = Mallet();
            foreach (bool draws in new[] { true, false })
            {
                run.Robot.SetMode((byte)((int)RobotState.Alerted | (draws ? Armed : 0)));
                int swaps = 0;
                float fastest = 0f;
                var last = Mallet();
                bool inHand = !draws;
                // (looked at before each frame: as the frame before left her)
                run.For(1.5f, velocity, 0f, () =>
                {
                    Assert.AreNotEqual(body.WeaponDrawn.activeSelf, body.WeaponStowed.activeSelf, "one mallet, never two or none");
                    var now = Mallet();
                    fastest = Mathf.Max(fastest, Vector3.Distance(now, last) / Step);
                    last = now;
                    if (body.WeaponDrawn.activeSelf == inHand) return;
                    inHand = !inHand;
                    swaps++;
                    // (in the file they lie in one place; the import's compression, half a degree a joint, leaves some 6 mm down the arm)
                    Assert.Less(Apart(hand, belt), 0.01f, "the one that shows from now on lies where the other did");
                });
                Assert.AreEqual(1, swaps, draws ? "taken once" : "put back once");
                Assert.Less(fastest, 8f, "and all the way there it never jumps, metres a second (tossed it goes 5.6, swung round from a rush 7.2)");
                Assert.AreEqual(draws ? speed > 0f ? RobotTake.Rush : RobotTake.Fight : speed > 0f ? RobotTake.Chase : RobotTake.Alert, run.Takes.Take, "and she is ready");
            }
            Assert.Less(Vector3.Distance(Mallet(), hung), 0.15f, "back on her hip");
        }

        /// <summary>How far any point of one thing is from the other thing, metres (their boxes say nothing: each lies along its own mesh's axes).</summary>
        static float Apart(Renderer one, Renderer other)
        {
            static Vector3[] Points(Renderer r) => r.GetComponent<MeshFilter>().sharedMesh.vertices.Select(r.transform.TransformPoint).ToArray();
            var there = Points(other);
            return Mathf.Sqrt(Points(one).Max(p => there.Min(q => (p - q).sqrMagnitude)));
        }

        [Test]
        public void HerHandReachesTheAnkleSheDrags([ValueSource(nameof(Looks))] string name)
        {
            using var run = new Run(name);
            var grip = run.Robot.Traits.DragGrip;
            run.For(0.3f);
            var held = Vector3.zero;
            run.For(1.5f, Vector3.forward * run.Robot.Traits.CarrySpeed, 0f, () => held = run.Body.HoldAnkle(grip));
            Assert.AreEqual(RobotTake.Drag, run.Takes.Take);
            var hand = run.Go.transform.InverseTransformPoint(run.Takes.Hand.position);
            Assert.Less(Vector3.Distance(hand, grip), 0.12f, "her hand is at the grip");
            Assert.Less(Vector3.Distance(held, run.Takes.Hand.position), 0.2f, "and the ankle in it");
        }

        [Test]
        public void TheNeedleIsForPlayersAndTheMalletForRobots([ValueSource(nameof(Looks))] string name, [Values] bool atRobot)
        {
            using var run = new Run(name);
            var traits = run.Robot.Traits;
            float windup = atRobot ? traits.FoeWindup : traits.Windup;
            var blows = atRobot ? new[] { RobotTake.Smash, RobotTake.Swing, RobotTake.Scoop } : new[] { RobotTake.Jab, RobotTake.Plunge, RobotTake.Hook };
            var hand = atRobot ? run.Takes.Hand : run.Takes.Animator.GetComponentsInChildren<Transform>().Single(t => t.name == "hand.R");
            run.For(0.5f);
            for (int n = 0; n < 4; n++)
            {
                run.Body.Telegraph(atRobot ? AttackKind.Hit : traits.Attack, windup, atRobot);
                float back = 1f, ahead = -1f;
                run.For(windup + 0.2f, default, 0f, () =>
                {
                    float z = run.Go.transform.InverseTransformPoint(hand.position).z;
                    back = Mathf.Min(back, z);
                    ahead = Mathf.Max(ahead, z);
                });
                CollectionAssert.Contains(blows, run.Takes.Take);
                Assert.AreEqual(atRobot, Body(run).WeaponDrawn.activeInHierarchy, "the mallet in her hand only at a robot");
                Assert.Greater(ahead - back, 0.3f, $"{run.Takes.Take}: the hand is drawn back and struck out");
                run.For(atRobot ? 2f : 1f);
                Assert.AreEqual(RobotTake.Idle, run.Takes.Take, "and she is done, the mallet put back");
            }
        }

        [Test]
        public void SwitchedOffSheHangsHerHead([ValueSource(nameof(Looks))] string name)
        {
            using var run = new Run(name);
            run.For(1f);
            float head = Body(run).Lens[0].bounds.center.y;
            var state = DetectorSnapshot.Initial;
            state.Hacked = true;
            run.Robot.ApplyReplicated(state);
            run.For(2.5f);
            Assert.AreEqual(RobotTake.Off, run.Takes.Take);
            Assert.Less(Body(run).Lens[0].bounds.center.y, head - 0.05f, "her head has sunk");
            Assert.AreEqual(run.Takes.WheelRadius, run.Go.transform.InverseTransformPoint(run.Takes.Wheel.position).y, 0.015f, "her wheel still on the floor");
        }
    }
}
