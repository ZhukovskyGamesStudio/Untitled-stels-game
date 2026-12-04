using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The limbs' IK (<see cref="LimbIK"/>) and the hand-over-hand rule of a ladder (<see cref="ClimbRules"/>).</summary>
    public class LimbIKTests
    {
        /// <summary>
        /// A thing held up before the chest with the hand bent back at the wrist under a hanging upper arm: the elbow lifts
        /// and goes out so the forearm runs on in the hand's line — the wrist bends less — but not over the shoulder.
        /// </summary>
        [Test]
        public void TheElbowLiftsAndGoesOutSoTheWristStaysStraight()
        {
            var shoulder = new Vector3(0.2f, 1.45f, 0f);
            var wrist = new Vector3(0.22f, 1.35f, 0.35f);
            var hanging = new Vector3(0.24f, 1.05f, 0.3f);                // the elbow under the wrist: the forearm straight up
            var hand = new Vector3(0.1f, 0.25f, 1f).normalized;          // the hand points ahead: bent back ~70° on that forearm
            float lower = 0.26f;
            var eased = LimbIK.EaseWrist(hanging, wrist, hand, lower, shoulder, Vector3.up, 0.75f, 0.1f);
            float Bend(Vector3 elbow) => Vector3.Angle(wrist - elbow, hand);
            Assert.Less(Bend(eased), Bend(hanging) - 30f, "the wrist bends far less");
            Assert.Greater(eased.y, hanging.y + 0.1f, "the elbow lifts");
            Assert.LessOrEqual(eased.y, shoulder.y + 0.1f + 1e-4f, "never over the shoulder by more than the rise");
            Assert.AreEqual(hanging, LimbIK.EaseWrist(hanging, wrist, hand, lower, shoulder, Vector3.up, 0f, 0.1f), "share 0: as the pose has it");
            Assert.AreEqual(hanging, LimbIK.EaseWrist(hanging, wrist, Vector3.zero, lower, shoulder, Vector3.up, 1f, 0.1f), "no direction: as it was");
            // a hand pointing straight up would want the elbow right under the wrist: it does not go over the shoulder anyway
            var up = LimbIK.EaseWrist(hanging, new Vector3(0.3f, 1.8f, 0.3f), Vector3.down, lower, shoulder, Vector3.up, 1f, 0.1f);
            Assert.LessOrEqual(up.y, shoulder.y + 0.1f + 1e-4f);
        }

        [Test]
        public void ALimbReachesItsTargetWithItsBonesAsLongAsTheyWere()
        {
            var root = new Vector3(0.2f, 1.4f, 0f);
            foreach (var target in new[] { new Vector3(0.3f, 1.2f, 0.35f), new Vector3(0.1f, 1.7f, 0.3f), new Vector3(0.5f, 1.0f, -0.1f) })
            {
                LimbIK.Solve(root, 0.28f, 0.26f, target, root + new Vector3(0.3f, -1f, -0.3f), out var mid, out var end);
                Assert.Less((end - target).magnitude, 1e-4f, "the end at its target");
                Assert.AreEqual(0.28f, (mid - root).magnitude, 1e-4f);
                Assert.AreEqual(0.26f, (end - mid).magnitude, 1e-4f);
                // the elbow leans the way it is hinted: down and back, not up and ahead
                var line = (target - root).normalized;
                var off = Vector3.ProjectOnPlane(mid - root, line);
                Assert.Greater(Vector3.Dot(off, Vector3.ProjectOnPlane(new Vector3(0.3f, -1f, -0.3f), line)), 0f);
            }
        }

        [Test]
        public void AForearmsTwistIsFoundWhateverItsElbowIsBentTo()
        {
            var axis = new Vector3(0.1f, 1f, 0.05f).normalized;
            foreach (float turn in new[] { -80f, -25f, 0f, 40f, 85f })
                foreach (float bend in new[] { 0f, 35f, 90f, 140f })
                {
                    var swing = Quaternion.AngleAxis(bend, Vector3.Cross(axis, Vector3.forward).normalized);
                    var twist = LimbIK.Twist(swing * Quaternion.AngleAxis(turn, axis), axis);
                    Assert.Less(Quaternion.Angle(twist, Quaternion.AngleAxis(turn, axis)), 0.05f, $"turned {turn}, bent {bend}");
                    // the elbow's skin: the whole of it taken back — as if the forearm had not turned about its length
                    Assert.Less(Quaternion.Angle(Quaternion.AngleAxis(turn, axis) * LimbIK.Untwist(twist, 1f), Quaternion.identity), 0.05f);
                    // a third of the way down: two thirds taken back, a third of the turn left
                    Assert.Less(Quaternion.Angle(Quaternion.AngleAxis(turn, axis) * LimbIK.Untwist(twist, 2f / 3f), Quaternion.AngleAxis(turn / 3f, axis)), 0.05f);
                }
            Assert.AreEqual(Quaternion.identity, LimbIK.Twist(Quaternion.AngleAxis(50f, Vector3.right), Vector3.zero));
        }

        [Test]
        public void AHelperBoneGoesItsShareOfTheWayABoneBesideItTurned()
        {
            var rest = Quaternion.Euler(10f, -35f, 80f);
            var helperRest = rest;                                      // (it lies as the bone does)
            Assert.Less(Quaternion.Angle(LimbIK.PartWay(rest, rest, helperRest, 0.5f), helperRest), 0.01f, "a bone at rest: the helper at rest");
            foreach (float raised in new[] { -60f, 30f, 90f, 150f })
            {
                var now = rest * Quaternion.AngleAxis(raised, new Vector3(0.3f, 0.1f, 1f).normalized);
                var half = LimbIK.PartWay(rest, now, helperRest, 0.5f);
                Assert.AreEqual(Mathf.Abs(raised) * 0.5f, Quaternion.Angle(helperRest, half), 0.05f, $"raised {raised}: half of the way from rest");
                Assert.AreEqual(Mathf.Abs(raised) * 0.5f, Quaternion.Angle(half, now), 0.05f, $"raised {raised}: half of the way to the bone");
            }
        }

        [Test]
        public void ATargetOutOfReachIsReachedAsFarAsTheLimbGoes()
        {
            var root = Vector3.zero;
            var target = new Vector3(0f, 0f, 2f);
            LimbIK.Solve(root, 0.3f, 0.3f, target, Vector3.down, out var mid, out var end);
            Assert.AreEqual(0.6f * LimbIK.MaxReach, end.magnitude, 1e-4f);
            Assert.AreEqual(0.3f, (end - mid).magnitude, 1e-3f);
            // … and the root goes after it by what is missing
            var shortBy = LimbIK.Short(root, 0.3f, 0.3f, target);
            Assert.AreEqual(2f - 0.6f * LimbIK.MaxReach, shortBy.z, 1e-4f);
            Assert.AreEqual(Vector3.zero, LimbIK.Short(root, 0.3f, 0.3f, new Vector3(0f, 0.2f, 0.3f)), "within reach the root stays");
            // right at the root: held off, not folded into itself
            LimbIK.Solve(root, 0.3f, 0.25f, root, Vector3.forward, out _, out end);
            Assert.Greater(end.magnitude, 0.04f);
        }

        [Test]
        public void BonesTurnSoTheEndIsAtItsTarget()
        {
            var a = new GameObject("upper").transform;
            var b = new GameObject("lower").transform;
            var c = new GameObject("end").transform;
            try
            {
                a.position = new Vector3(0f, 1.4f, 0f);
                b.SetParent(a, false);
                b.localPosition = new Vector3(0.05f, -0.28f, 0.02f);
                c.SetParent(b, false);
                c.localPosition = new Vector3(0.02f, -0.25f, 0.03f);
                var target = new Vector3(0.1f, 1.25f, 0.4f);
                LimbIK.Reach(a, b, c, target, a.position + new Vector3(0.2f, -1f, -0.2f));
                Assert.Less((c.position - target).magnitude, 1e-3f);
                // half the weight: half the way from where it hung
                b.localRotation = a.localRotation = Quaternion.identity;
                var hung = c.position;
                LimbIK.Reach(a, b, c, target, a.position + new Vector3(0.2f, -1f, -0.2f), 0.5f);
                Assert.Less((c.position - Vector3.Lerp(hung, target, 0.5f)).magnitude, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
            }
        }

        [Test]
        public void OnALadderEveryLimbHoldsEverySecondRungAndAHandGoesWithTheOppositeFoot()
        {
            float R = ClimbRules.RungSpacing;
            for (float feet = -0.7f; feet < 3f; feet += 0.0123f)
            {
                foreach (bool hand in new[] { true, false })
                    foreach (bool left in new[] { true, false })
                    {
                        float over = hand ? ClimbRules.HandsOver : ClimbRules.FeetOver;
                        ClimbRules.Limb(feet, over, ClimbRules.Parity(hand, left), out float h, out float lift);
                        // near where the limb belongs: within a rung and a bit of its mean height over the feet
                        Assert.Less(Mathf.Abs(h - (feet + over)), R + 0.01f, $"feet {feet}: a limb {h - feet:0.00} over them");
                        if (lift > 0f) continue;
                        // on a rung: one of its own parity
                        float rungs = h / R;
                        Assert.AreEqual(Mathf.Round(rungs), rungs, 1e-3f, "on a rung, not between two");
                        Assert.AreEqual(ClimbRules.Parity(hand, left), Mathf.Abs(Mathf.RoundToInt(rungs)) % 2, "every second rung: its own");
                    }
                // the left hand is off its rung exactly when the right foot is; the two hands are never both off
                ClimbRules.Limb(feet, ClimbRules.HandsOver, ClimbRules.Parity(true, true), out _, out float handL);
                ClimbRules.Limb(feet, ClimbRules.HandsOver, ClimbRules.Parity(true, false), out _, out float handR);
                ClimbRules.Limb(feet, ClimbRules.FeetOver, ClimbRules.Parity(false, false), out _, out float footR);
                ClimbRules.Limb(feet, ClimbRules.FeetOver, ClimbRules.Parity(false, true), out _, out float footL);
                Assert.AreEqual(handL > 0f, footR > 0f, $"feet {feet}");
                Assert.AreEqual(handR > 0f, footL > 0f, $"feet {feet}");
                Assert.IsFalse(handL > 0f && handR > 0f, "one hand always holds");
                Assert.IsFalse(footL > 0f && footR > 0f, "one foot always stands");
            }
            // a limb's height never jumps: it travels from rung to rung
            float last = float.NaN;
            for (float feet = 0f; feet < 2f; feet += 0.002f)
            {
                ClimbRules.Limb(feet, ClimbRules.HandsOver, 0, out float h, out _);
                if (!float.IsNaN(last)) Assert.Less(Mathf.Abs(h - last), 0.02f);
                last = h;
            }
        }
    }
}
