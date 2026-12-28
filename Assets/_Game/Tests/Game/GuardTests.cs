using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The guards (Tools/Blender/guards): three looks of one robot, moved by the takes of their file (<see cref="RobotTakes"/>).</summary>
    public class GuardTests
    {
        const float Step = 1f / 60f;

        /// <summary>
        /// The user, 2026-12-24: «guards have blind spots, in close proximity they don't see player». Seconds the real guard
        /// needs to fill its suspicion with a player this far from its middle and this far round from its front.
        /// </summary>
        static float SecondsToNotice(Run run, float away, float yaw, bool crouching, float light = 1f, float speed = 1.8f)
        {
            var at = run.Go.transform.position + Quaternion.Euler(0f, yaw, 0f) * run.Go.transform.forward * away;
            var player = new FakeIntruder { Position = at, Height = crouching ? 1.1f : 1.8f, IsCrouching = crouching, GroundSpeed = speed };
            if (!run.Robot.Look(player, Tuning.Perception.Vision, out var g)) return float.PositiveInfinity;
            var lit = new Glimpse
            {
                Distance = g.Distance, Range = g.Range, Exposure = g.Exposure, OffCentre = g.OffCentre, Beside = g.Beside, Close = g.Close,
                Crouching = g.Crouching, Moving = g.Moving, Light = light, // (no lamps in a test: the light is given)
            };
            return 1f / (run.Robot.Senses.DetectionSpeed * SensorMath.VisionFactor(lit, v: Tuning.Perception.Vision));
        }

        [Test]
        public void AGuardSeesWhoeverStandsRightBeforeIt([ValueSource(nameof(Looks))] string name)
        {
            using var run = new Run(name);
            run.For(0.5f);
            foreach (bool crouching in new[] { false, true })
            foreach (float away in new[] { 0.8f, 1f, 1.3f, 1.7f })
                Assert.Less(SecondsToNotice(run, away, 0f, crouching, speed: 0f), away < 1.5f ? 1.5f : 3f, $"{away} m ahead, crouching {crouching}");
            Assert.Less(SecondsToNotice(run, 0.9f, 0f, true, light: 0.2f), 2.5f, "the dark does not hide who is in its face");
            float suspicious = run.Robot.Traits.SuspiciousAt; // (from here on it turns to look)
            foreach (float yaw in new[] { -100f, -90f, -70f, 70f, 90f, 100f })
                Assert.Less(SecondsToNotice(run, 1f, yaw, false) * suspicious, 3f, $"beside it, {yaw} degrees off");
            foreach (bool crouching in new[] { false, true })
                Assert.Greater(SecondsToNotice(run, 1f, 180f, crouching), 5f, $"behind it there is time for a hack, crouching {crouching}");
        }

        static readonly string[] Looks = { "RobotGuard", "RobotGuardB", "RobotGuardC" };

        static GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Robots/{name}.prefab");

        /// <summary>A robot with takes put together in an empty place, run by hand frame by frame (<see cref="NurseTests"/> too).</summary>
        internal sealed class Run : System.IDisposable
        {
            readonly AssembledRobot m_Robot;
            public readonly RobotAnimator Body;
            public readonly RobotTakes Takes;
            public readonly RobotController Robot;
            public GameObject Go => m_Robot.Go;

            public Run(string name)
            {
                m_Robot = new AssembledRobot(Prefab(name));
                Go.transform.position = new Vector3(500f, 0f, 500f); // (away from anything another test left behind)
                Physics.SyncTransforms();
                Robot = Go.GetComponent<RobotController>();
                Body = Go.GetComponent<RobotAnimator>();
                Takes = Go.GetComponentInChildren<RobotTakes>(true);
                Body.Setup();
            }

            public void For(float seconds, Vector3 velocity = default, float turn = 0f, System.Action each = null)
            {
                for (float t = 0f; t < seconds; t += Step)
                {
                    Go.transform.position += velocity * Step;
                    Go.transform.Rotate(0f, turn * Step, 0f);
                    each?.Invoke();
                    Body.Tick(Step);
                    Takes.Step(Step);
                }
            }

            /// <summary>The lowest its foot is over the floor now: under the ankle or under the ball.</summary>
            public float Sole(RobotTakes.Leg leg) => Mathf.Min(leg.Foot.position.y - Takes.AnkleHeight, leg.Toe.position.y - Takes.ToeHeight) - Go.transform.position.y;

            public void Dispose() => m_Robot.Dispose();
        }

        [Test]
        public void TheGuardHasThreeLooksOfOneRobot()
        {
            var first = Prefab(Looks[0]).GetComponent<RobotParts>().Definition;
            var kits = Looks.Select(name =>
            {
                var shell = Prefab(name);
                Assert.IsNotNull(shell, name);
                Assert.AreEqual(RobotKind.Guard, shell.GetComponent<Detector>().Kind, name);
                Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), $"{name}: no model in the shell, the body brings it");
                var d = shell.GetComponent<RobotParts>().Definition;
                Assert.AreSame(first.Behaviour, d.Behaviour, $"{name}: the same behaviour");
                Assert.AreSame(first.Animation, d.Animation, $"{name}: the same animation set");
                Assert.AreSame(first.Sounds, d.Sounds, $"{name}: the same sounds");
                var skins = d.Body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.AreEqual(2, skins.Length, $"{name}: the common body and its own kit");
                foreach (var skin in skins)
                    foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                        Assert.IsNotNull(skin.sharedMaterial.GetTexture(map), $"{name}: {skin.name} {map}");
                return skins.Single(s => s.name != "Body").sharedMesh;
            }).ToArray();
            CollectionAssert.AllItemsAreUnique(kits, "each look its own kit");
        }

        [Test]
        public void ItStandsUprightWithItsPartsWhereTheyBelong([ValueSource(nameof(Looks))] string name)
        {
            using var run = new Run(name);
            run.For(0.5f);
            var body = run.Go.GetComponent<RobotParts>().Body;
            Vector3 Local(Vector3 p) => run.Go.transform.InverseTransformPoint(p);
            Assert.AreEqual(RobotTake.Idle, run.Takes.Take);
            var lens = Local(body.Lens[0].bounds.center);
            Assert.AreEqual(1.7f, lens.y, 0.12f, "its lens at the height of its face");
            Assert.Greater(lens.z, 0.25f, "and ahead of it: it faces the way it walks");
            Assert.Less(Vector3.Distance(Local(body.Eye.position), lens), 0.2f, "it looks from its lens");
            Assert.Greater(Local(run.Takes.Hand.position).x, 0.1f, "the free arm is the right one");
            var gauge = body.GetComponentInChildren<BatteryGauge>(true);
            Assert.Less(Local(gauge.Fill.position).z, 0.1f, "the battery's bar is on its back");
            Assert.Greater(gauge.Fill.up.y, 0.7f, "and grows upwards");
            var bar = gauge.Bar.bounds;
            gauge.Fill.localScale = new Vector3(1f, 0.5f, 1f);
            Assert.AreEqual(bar.min.y, gauge.Bar.bounds.min.y, 0.01f, "from its lower edge");
            Assert.Less(gauge.Bar.bounds.size.y, bar.size.y * 0.8f);
            Assert.AreEqual(2, run.Takes.Legs.Length);
            foreach (var bone in new[] { run.Takes.Hips, run.Takes.StaffUpperArm, run.Takes.StaffForearm, run.Takes.StaffHand }) Assert.IsNotNull(bone, "what its stance is worked out on");
            foreach (var leg in run.Takes.Legs) Assert.AreEqual(0f, run.Sole(leg), 0.01f, "both feet on the floor");
        }

        [TestCase(1.8f)]
        [TestCase(4f)]
        public void ItsFeetStandOnTheGroundItWalksAndAreHeard(float speed)
        {
            using var run = new Run(Looks[0]);
            run.For(1.5f, Vector3.forward * speed);
            Assert.AreEqual(RobotTake.Move, run.Takes.Take);
            int steps = 0;
            void Heard(Detector d, Vector3 at) { if (d == run.Robot) steps++; }
            var last = run.Takes.Legs.Select(l => l.Foot.position).ToArray();
            float slid = 0f, lowest = 1f;
            int planted = 0;
            Detector.FootDown.Listen(Heard);
            try
            {
                run.For(1.8f, Vector3.forward * speed, 0f, () =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var leg = run.Takes.Legs[i];
                        // flat on the floor: ankle and ball both down
                        bool flat = leg.Foot.position.y < run.Takes.AnkleHeight + 0.006f && leg.Toe.position.y < run.Takes.ToeHeight + 0.006f;
                        if (flat) { slid += Mathf.Abs(leg.Foot.position.z - last[i].z); planted++; }
                        lowest = Mathf.Min(lowest, run.Sole(leg));
                        last[i] = leg.Foot.position;
                    }
                });
            }
            finally { Detector.FootDown.Unlisten(Heard); }
            Assert.Greater(planted, 5);
            Assert.Less(slid / planted / Step, speed * 0.25f, "a foot flat on the floor stays there");
            Assert.Greater(lowest, -0.03f, "no foot goes through the floor");
            float cycle = speed < 3f ? run.Takes.Gait.WalkTime : run.Takes.Gait.RunTime;
            Assert.AreEqual(2f * 1.8f / cycle, steps, 1.01f, "every step is heard once");
        }

        [Test]
        public void TurningOnTheSpotItStepsRound()
        {
            using var run = new Run(Looks[0]);
            run.For(0.6f);
            int steps = 0;
            void Heard(Detector d, Vector3 at) { if (d == run.Robot) steps++; }
            Detector.FootDown.Listen(Heard);
            try { run.For(1.5f, default, 90f); }
            finally { Detector.FootDown.Unlisten(Heard); }
            Assert.GreaterOrEqual(steps, 4, "its feet step after it");
        }

        [Test]
        public void ItsHandReachesTheAnkleItDrags()
        {
            using var run = new Run(Looks[0]);
            var grip = run.Robot.Traits.DragGrip;
            float arm = (run.Body.DragElbow - run.Body.DragShoulder).magnitude + (run.Body.DragHand - run.Body.DragElbow).magnitude;
            Assert.Less(Vector3.Distance(run.Body.DragShoulder, grip), arm, "the grip is within its arm's reach");
            run.For(0.3f);
            var held = Vector3.zero;
            run.For(1.5f, Vector3.forward * run.Robot.Traits.CarrySpeed, 0f, () => held = run.Body.HoldAnkle(grip));
            var hand = run.Go.transform.InverseTransformPoint(run.Takes.Hand.position);
            Assert.Less(Vector3.Distance(hand, grip), 0.12f, "its hand is at the grip");
            Assert.Less(Vector3.Distance(held, run.Takes.Hand.position), 0.2f, "and the ankle in it");
        }

        [Test]
        public void ItHasFourBlowsOfItsStaffAndHearsWithoutBeingSure()
        {
            var robot = Prefab(Looks[0]).GetComponent<RobotParts>().Definition.Behaviour;
            var blows = robot.Traits.Blows;
            CollectionAssert.AreEquivalent(new[] { StaffBlow.Thrust, StaffBlow.Chop, StaffBlow.Sweep, StaffBlow.Rise }, blows.Select(b => b.Blow));
            foreach (var b in blows)
            {
                Assert.GreaterOrEqual(b.Windup, 0.45f, $"{b.Blow}: time to see it");
                Assert.Greater(b.Reach, robot.Traits.AttackRange, $"{b.Blow}: it reaches from where it begins");
            }
            Assert.IsTrue(BlowRules.Of(blows, StaffBlow.Sweep).DuckUnder, "one is ducked under");
            Assert.Greater(robot.Senses.HearingMultiplier, 0f, "it hears");
            Assert.IsFalse(robot.Senses.SureByEar, "but goes after nobody it has not seen");
        }

        [Test]
        public void ItStrikesWithItsStaffInBothHands([Values(StaffBlow.Thrust, StaffBlow.Chop, StaffBlow.Sweep, StaffBlow.Rise)] StaffBlow blow)
        {
            using var run = new Run(Looks[0]);
            run.For(0.5f);
            float windup = BlowRules.Of(run.Robot.Traits.Blows, blow).Windup, lowest = 1f, moved = 0f, apart = 0f;
            var staff = run.Takes.StaffHand.position;
            run.Body.Telegraph(run.Robot.Traits.Attack, windup, false, blow);
            for (float t = 0f; t < windup + BlowRules.After - 0.05f; t += Step)
            {
                run.For(Step * 0.5f); // (one frame)
                if (t > 0.1f) Assert.AreEqual(BlowRules.TakeOf(blow), run.Takes.Take);
                moved = Mathf.Max(moved, Vector3.Distance(staff, run.Takes.StaffHand.position));
                if (Mathf.Abs(t - windup) < Step) apart = Vector3.Distance(run.Takes.Hand.position, run.Takes.StaffHand.position);
                foreach (var leg in run.Takes.Legs) lowest = Mathf.Min(lowest, run.Sole(leg));
            }
            Assert.Greater(moved, 0.25f, "the staff is swung");
            Assert.That(apart, Is.InRange(0.15f, 1.1f), "both hands along the staff as it lands");
            Assert.Greater(lowest, -0.04f, "no foot goes through the floor");
            run.For(0.6f);
            Assert.AreEqual(RobotTake.Idle, run.Takes.Take, "back on its post");
        }

        [Test]
        public void SwitchedOffItHangsOnItsStaffAndRestingItStandsStill()
        {
            using var run = new Run(Looks[0]);
            run.Robot.SetMode(0x80);
            run.For(1.5f);
            Assert.AreEqual(RobotTake.Rest, run.Takes.Take, "at its station");
            float head = run.Go.GetComponent<RobotParts>().Body.Lens[0].bounds.center.y;
            var state = DetectorSnapshot.Initial;
            state.Hacked = true;
            run.Robot.ApplyReplicated(state);
            run.For(2.5f);
            Assert.AreEqual(RobotTake.Off, run.Takes.Take);
            Assert.Less(run.Go.GetComponent<RobotParts>().Body.Lens[0].bounds.center.y, head - 0.15f, "its head has sunk");
            foreach (var leg in run.Takes.Legs) Assert.AreEqual(0f, run.Sole(leg), 0.02f, "its feet still on the floor");
        }
    }
}
