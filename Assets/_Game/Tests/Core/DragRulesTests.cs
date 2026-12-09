using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A knocked-out body dragged by an ankle (<see cref="DragRules"/>).</summary>
    public class DragRulesTests
    {
        const float Leg = 0.85f, Trunk = 0.45f;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        [Test]
        public void ASlackRopeMovesNothingAndATautOnePullsStraightToTheLead()
        {
            var lead = new Vector3(0f, 0.5f, 0f);
            var near = new Vector3(0.3f, 0.1f, 0.2f);
            Assert.AreEqual(near, DragRules.Trail(near, lead, 0.8f), "within the rope: it lies where it lay");
            var far = new Vector3(3f, 0.1f, 4f);
            var pulled = DragRules.Trail(far, lead, 0.8f);
            Assert.AreEqual(0.8f, (pulled - lead).magnitude, 1e-4f, "taut: the rope's length away, counting the height");
            Assert.AreEqual(far.y, pulled.y, "it stays on the floor");
            Assert.AreEqual(0f, Vector3.Cross(new Vector3(far.x, 0f, far.z), new Vector3(pulled.x, 0f, pulled.z)).magnitude, 1e-4f, "straight towards the lead");
            // a rod pushes out as well
            Assert.AreEqual(0.8f, (DragRules.Trail(near, lead, 0.8f, true) - lead).magnitude, 1e-4f);
            // a lead higher than the rope is long: right under it, no further
            var under = DragRules.Trail(far, new Vector3(0f, 2f, 0f), 0.8f);
            Assert.AreEqual(0f, Flat(under, Vector3.zero), 1e-4f);
        }

        /// <summary>The robot walks off, turns a corner and walks on: the body follows feet first and ends up straight behind it.</summary>
        [Test]
        public void TheBodyFollowsTheHandFeetFirstAndSwingsRoundBehindItAfterATurn()
        {
            // lying with its head towards the robot's way (+z), picked up from the side
            Vector3 hips = new(0f, 0.12f, 0f), chest = new(0f, 0.13f, Trunk);
            var grip = new Vector3(0.6f, 0.55f, 0.3f);
            float slack = DragRules.Slack(hips, grip, Leg);
            const float dt = 1f / 60f;
            void Tick()
            {
                float rope = DragRules.Rope(Leg, ref slack, dt);
                var before = hips;
                hips = DragRules.Pull(hips, grip, rope, DragRules.HipLift, null);
                chest = DragRules.Pull(chest, hips, Trunk, DragRules.ChestLift, null, true);
                Assert.Less((hips - before).magnitude, 0.25f, "never snatched in a frame");
                Assert.LessOrEqual((hips - grip).magnitude, rope + 1e-3f, "the leg holds");
                Assert.AreEqual(Trunk, (chest - hips).magnitude, 2e-3f, "the trunk keeps its length");
            }
            for (int i = 0; i < 240; i++) { grip += Vector3.forward * (2.2f * dt); Tick(); }
            Assert.AreEqual(0f, slack, "the slack is taken up");
            Assert.Less(hips.z, grip.z, "the hips behind the hand");
            Assert.Less(chest.z, hips.z, "the chest behind the hips: turned round, feet first");
            var lie = DragRules.Lie(hips, chest, Quaternion.identity);
            Assert.Less(Vector3.Angle(lie * Vector3.forward, Vector3.forward), 12f, "the feet point after the robot");

            for (int i = 0; i < 300; i++) { grip += Vector3.right * (2.2f * dt); Tick(); }
            lie = DragRules.Lie(hips, chest, Quaternion.identity);
            Assert.Less(Vector3.Angle(lie * Vector3.forward, Vector3.right), 12f, "round the corner after it");

            // the robot stands: nothing creeps
            var (h, c) = (hips, chest);
            for (int i = 0; i < 60; i++) Tick();
            Assert.AreEqual(h, hips);
            Assert.AreEqual(c, chest);
        }

        [Test]
        public void TheBodyLiesOnTheStairsItIsDraggedUp()
        {
            // a flight rising along +z from z = 0: 0.5 m up per metre
            float Floor(Vector3 p) => Mathf.Max(0f, p.z) * 0.5f;
            Vector3 hips = new(0f, 0.12f, -1f), chest = new(0f, 0.13f, -1f - Trunk);
            var grip = new Vector3(0f, 0.55f, -0.3f);
            float slack = 0f;
            for (int i = 0; i < 200; i++)
            {
                grip.z += 0.02f;
                grip.y = Floor(grip) + 0.55f;
                hips = DragRules.Pull(hips, grip, DragRules.Rope(Leg, ref slack, 0.02f), DragRules.HipLift, Floor);
                chest = DragRules.Pull(chest, hips, Trunk, DragRules.ChestLift, Floor, true);
            }
            Assert.Greater(hips.z, 1f, "on the flight");
            Assert.AreEqual(Floor(hips) + DragRules.HipLift, hips.y, 0.01f, "the hips on the steps");
            Assert.AreEqual(Floor(chest) + DragRules.ChestLift, chest.y, 0.01f, "the chest on the steps");
            Assert.Greater((DragRules.Lie(hips, chest, Quaternion.identity) * Vector3.forward).y, 0.3f, "tipped with the flight, feet up");
            // no floor under a point: its height stays
            var held = DragRules.Pull(new Vector3(0f, 3f, 0f), new Vector3(0f, 3f, 5f), 1f, 0.1f, _ => float.NaN);
            Assert.AreEqual(3f, held.y);
        }

        [Test]
        public void SetDownElsewhereTheBodyIsLaidOutBehindTheHand()
        {
            DragRules.LayOut(new Vector3(5f, 0.5f, 5f), new Vector3(0f, 0.7f, -2f), Trunk, out var hips, out var chest);
            Assert.AreEqual(DragRules.Behind, Flat(hips, new Vector3(5f, 0f, 5f)), 1e-4f);
            Assert.Less(chest.z, hips.z, "the chest further back");
            Assert.AreEqual(new Vector3(5.42f, 0.55f, 4.8f), DragRules.Grip(new Vector3(5f, 0f, 5f), Quaternion.identity, new Vector3(0.42f, 0.55f, -0.2f)));
            Assert.AreEqual(Quaternion.identity, DragRules.Lie(Vector3.up, Vector3.zero, Quaternion.identity), "no length along the floor: as it was");
        }

        /// <summary>A short robot's hand is higher than the leg is long: the hips hang off the floor behind it, not under it.</summary>
        [Test]
        public void AHandTooHighForTheLegLiftsTheHipsOffTheFloor()
        {
            var grip = new Vector3(0f, 0.95f, 0f);
            float rope = Leg * DragRules.LegTaut;
            var hips = DragRules.Hips(new Vector3(0f, 0.12f, -2f), grip, rope, Leg, DragRules.HipLift, _ => 0f);
            Assert.GreaterOrEqual(Flat(hips, grip), Leg * DragRules.StandOff - 1e-4f, "not under the hand");
            Assert.Greater(hips.y, DragRules.HipLift + 0.05f, "off the floor");
            Assert.AreEqual(rope, (hips - grip).magnitude, 1e-3f, "hanging by the leg");
            // a hand low enough: the hips stay on the floor, the rope's length away
            var low = DragRules.Hips(new Vector3(0f, 0.12f, -2f), new Vector3(0f, 0.55f, 0f), rope, Leg, DragRules.HipLift, _ => 0f);
            Assert.AreEqual(DragRules.HipLift, low.y, 1e-4f);
            Assert.AreEqual(rope, (low - new Vector3(0f, 0.55f, 0f)).magnitude, 1e-3f);
        }

        [Test]
        public void AWallHoldsThePointBackUntilTheRopeGivesAndThenItComesThrough()
        {
            // a wall at x = 1: nothing passes it
            Vector3 Wall(Vector3 from, Vector3 to) => new(Mathf.Min(to.x, 1f), to.y, to.z);
            var at = new Vector3(0.9f, 0.1f, 0f);
            var held = DragRules.Pull(at, new Vector3(2.1f, 0.1f, 0f), 1f, 0.1f, null, false, Wall);
            Assert.AreEqual(1f, held.x, 1e-4f, "held at the wall: the rope stretches a little");
            var through = DragRules.Pull(held, new Vector3(3f, 0.1f, 0f), 1f, 0.1f, null, false, Wall);
            Assert.AreEqual(2f, through.x, 1e-3f, "stretched too far: through, the rope's length behind");
        }

        [Test]
        public void TheFreeLegLiesAheadOfTheHipOutToItsOwnSideAndTheHeadRollsOnlySoFar()
        {
            var hip = Vector3.zero;
            // trailing behind the hip (towards the head): brought round to its own side
            var back = DragRules.Splay(new Vector3(-0.1f, 0.07f, -0.8f), hip, Vector3.forward, Vector3.left, 0.3f);
            float angle = Mathf.Atan2(-back.x, back.z) * Mathf.Rad2Deg;
            Assert.AreEqual(DragRules.SplayOut, angle, 0.01f);
            Assert.AreEqual(new Vector2(0.1f, 0.8f).magnitude, new Vector2(back.x, back.z).magnitude, 1e-4f, "as far from the hip as it was");
            // across the other leg: back to nearly straight
            var across = DragRules.Splay(new Vector3(0.5f, 0.07f, 0.5f), hip, Vector3.forward, Vector3.left, 0.3f);
            Assert.AreEqual(DragRules.SplayIn, Mathf.Atan2(-across.x, across.z) * Mathf.Rad2Deg, 0.01f);
            // where a leg lies anyway: left alone
            var fine = new Vector3(-0.3f, 0.07f, 0.6f);
            Assert.Less((DragRules.Splay(fine, hip, Vector3.forward, Vector3.left, 0.3f) - fine).magnitude, 1e-4f);

            Assert.AreEqual(DragRules.HeadRoll, Quaternion.Angle(Quaternion.identity, DragRules.Loll(Vector3.back, Vector3.right)), 0.01f, "no further than a neck rolls");
            Assert.AreEqual(20f, Quaternion.Angle(Quaternion.identity, DragRules.Loll(Vector3.back, Quaternion.Euler(0f, 20f, 0f) * Vector3.back)), 0.01f);
            Assert.AreEqual(Quaternion.identity, DragRules.Loll(Vector3.back, Vector3.zero));
        }
    }
}
