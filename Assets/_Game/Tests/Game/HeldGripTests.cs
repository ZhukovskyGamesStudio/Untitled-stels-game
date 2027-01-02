using NUnit.Framework;
using Stealth.Configs;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What an arm may do while it holds a thing (<see cref="ArmRules"/>): a wrung wrist is told from an easy one.</summary>
    public class HeldGripTests
    {
        // a right arm held before oneself: the elbow by the side, the forearm forward and a little up
        static readonly Vector3 Shoulder = new(0.18f, 1.42f, 0f), Elbow = new(0.24f, 1.14f, 0.06f), Wrist = new(0.2f, 1.3f, 0.3f);

        [Test]
        public void AHandshakeIsAtEase()
        {
            ArmRules.AtEase(Shoulder, Elbow, Wrist, out var fingers, out var palm);
            var s = ArmRules.Of(Shoulder, Elbow, Wrist, fingers, palm);
            Assert.AreEqual(0f, s.Bend, 0.5f);
            Assert.AreEqual(0f, s.Side, 0.5f);
            Assert.AreEqual(0f, s.Twist, 0.5f);
            Assert.Less(s.Worst, 0.05f);
            // a right hand at ease before the body: the palm faces the body's middle (−x), the thumb is up
            Assert.Less(palm.x, -0.7f, "the palm of a right hand at ease faces left");
            Assert.Greater(Vector3.Cross(palm, fingers).y, 0.5f, "the thumb up");
        }

        [Test]
        public void EachWayOfWringingIsFound()
        {
            ArmRules.AtEase(Shoulder, Elbow, Wrist, out var fingers, out var palm);
            var thumb = Vector3.Cross(palm, fingers);
            var fore = (Wrist - Elbow).normalized;

            // flexed: the fingers go towards the palm's side; bent back: away from it
            var flexedTurn = Quaternion.AngleAxis(60f, Vector3.Cross(fingers, palm));
            var backTurn = Quaternion.AngleAxis(-60f, Vector3.Cross(fingers, palm));
            var flexed = ArmRules.Of(Shoulder, Elbow, Wrist, flexedTurn * fingers, flexedTurn * palm);
            var back = ArmRules.Of(Shoulder, Elbow, Wrist, backTurn * fingers, backTurn * palm);
            Assert.Greater(Vector3.Dot(flexedTurn * fingers, palm), 0.5f, "(the test's own flexed hand: fingers towards the palm's side)");
            Assert.AreEqual(60f, flexed.Bend, 1f, "+ is flexed");
            Assert.AreEqual(-60f, back.Bend, 1f, "− is bent back");
            Assert.Greater(flexed.Worst, 1f);
            Assert.Greater(back.Worst, 1f);

            // tipped to the thumb's side and to the little finger's
            var thumbTurn = Quaternion.AngleAxis(30f, Vector3.Cross(fingers, thumb));
            var tipped = ArmRules.Of(Shoulder, Elbow, Wrist, thumbTurn * fingers, palm);
            Assert.Greater(Vector3.Dot(thumbTurn * fingers, thumb), 0.4f, "(the test's own tipped hand: fingers towards the thumb)");
            Assert.AreEqual(30f, tipped.Side, 1f, "+ is towards the thumb");
            Assert.Greater(tipped.Worst, 1f);

            // the palm turned down and up: the forearm's twist, a quarter turn each way
            foreach (float quarter in new[] { 90f, -90f })
            {
                var turned = Quaternion.AngleAxis(quarter, fore) * palm;
                var s = ArmRules.Of(Shoulder, Elbow, Wrist, fingers, turned);
                Assert.AreEqual(90f, Mathf.Abs(s.Twist), 1f);
                Assert.AreEqual(turned.y < 0f, s.Twist > 0f, "+ twist is the palm turned down");
                Assert.Greater(s.Worst, 1f, "a quarter turn of the forearm is past ease");
            }
        }

        [Test]
        public void ALittleOfEachIsStillAtEase()
        {
            ArmRules.AtEase(Shoulder, Elbow, Wrist, out var fingers, out var palm);
            var thumb = Vector3.Cross(palm, fingers);
            var turn = Quaternion.AngleAxis(12f, Vector3.Cross(fingers, palm)) * Quaternion.AngleAxis(-15f, Vector3.Cross(fingers, thumb));
            Assert.Less(ArmRules.Of(Shoulder, Elbow, Wrist, turn * fingers, turn * palm).Worst, 1f);
        }

        [Test]
        public void OthersSeeTheThingWhereItsHolderDoes()
        {
            // another player's thing is hung before his body's own eyes; the holder's own view is in those eyes too (a body
            // with its eyes at the view is not moved: OwnShift) — one place for the thing, whoever looks
            var head = new Vector3(1f, 1.52f, 2f);
            var forward = new Vector3(0.6f, 0f, 0.8f);
            foreach (float size in new[] { 0.94f, 1f, 1.07f })
            {
                var eyes = HumanMath.ViewFrom(head, forward, size);
                Assert.Less(HumanMath.OwnShift(eyes, eyes, forward, size, planted: true).magnitude, 1e-4f);
                Assert.Greater(Vector3.Dot(eyes - head, forward), 0f, "ahead of the head's bone");
                Assert.Less(Vector3.Dot(eyes - head, forward), 0.1f * size, "in the head, not an arm's length before it");
            }
        }

        [Test]
        public void TheOtherHandsGripIsTheMirrorOfThisOne()
        {
            var g = new HeldGrip
            {
                Wrist = new Vector3(0.2f, -0.1f, 0.3f), WristTurn = Quaternion.Euler(20f, 40f, -70f), Thing = new Vector3(0.1f, 0f, 0.2f),
                ThingTurn = Quaternion.Euler(5f, -15f, 30f), Fingers = new[] { Quaternion.Euler(10f, 20f, 30f) }, Kind = GripKind.Plate,
            };
            var m = g.Mirrored();
            Assert.AreEqual(-g.Wrist.x, m.Wrist.x, 1e-6f);
            Assert.AreEqual(g.Wrist.y, m.Wrist.y, 1e-6f);
            // what the turn does to a mirrored direction is the mirror of what it did
            var v = new Vector3(0.3f, -0.5f, 0.8f);
            var was = g.WristTurn * v;
            var now = m.WristTurn * new Vector3(-v.x, v.y, v.z);
            Assert.Less((now - new Vector3(-was.x, was.y, was.z)).magnitude, 1e-5f);
            var twice = m.Mirrored();
            Assert.Less(Quaternion.Angle(g.WristTurn, twice.WristTurn), 0.01f);
            Assert.Less(Quaternion.Angle(g.Fingers[0], twice.Fingers[0]), 0.01f);
        }

        [Test]
        public void OutOfThePocketAndBack()
        {
            HeldGripRules.Anchor(0f, out var up, out var upTurn);
            HeldGripRules.Anchor(1f, out var down, out var downTurn);
            Assert.Less((up - HeldGripRules.AnchorFromEyes).magnitude, 1e-5f, "held up: where the view has the thing");
            Assert.Less(Quaternion.Angle(upTurn, HeldGripRules.AnchorTurn), 0.01f);
            Assert.Less((down - (HeldGripRules.AnchorFromEyes + HeldGripRules.PocketOff)).magnitude, 1e-4f, "put away: by the hip");
            Assert.Less(down.y, -0.7f, "by the hip: below the view");
            Assert.Greater(Quaternion.Angle(downTurn, upTurn), 20f);
            HeldGripRules.Anchor(0.5f, out var half, out _);
            Assert.Less(half.y, up.y);
            Assert.Greater(half.y, down.y);
        }

        [Test]
        public void AScrewdriverTurnsOneWayAndComesBack()
        {
            float period = HeldGripRules.UnscrewGo + HeldGripRules.UnscrewBack, was = HeldGripRules.UnscrewAngle(0f);
            Assert.AreEqual(-HeldGripRules.UnscrewLead, was, 0.01f);
            Assert.AreEqual(-(HeldGripRules.UnscrewLead + HeldGripRules.UnscrewTurn), HeldGripRules.UnscrewAngle(HeldGripRules.UnscrewGo), 0.01f);
            Assert.AreEqual(was, HeldGripRules.UnscrewAngle(period * 3f), 0.5f, "every go the same");
            for (float t = 0f; t < period * 2f; t += 0.01f)
            {
                float a = HeldGripRules.UnscrewAngle(t);
                Assert.Less(Mathf.Abs(a - was), 12f, "no jump");
                Assert.LessOrEqual(a, 0f, "to one side of the hand's own turn only");
                was = a;
            }

            // at work the tool looks most of the way to the work, its axis still through the point it turns about
            var at = HeldGripRules.AnchorFromEyes;
            var turn = HeldGripRules.AnchorTurn;
            Vector3 pivot = new(0.02f, 0.05f, 0.03f), tip = new Vector3(0.1f, 0.9f, 0.3f).normalized;
            float before = Vector3.Angle(tip, HeldGripRules.WorkAhead);
            var turn0 = turn;
            var at0 = at;
            HeldGripRules.Unscrew(ref at, ref turn, pivot, tip, 1f, 0.1f);
            var now = Quaternion.Inverse(turn0) * turn * tip;
            Assert.Less(Vector3.Angle(now, HeldGripRules.WorkAhead), before * 0.4f);
            var moved = Quaternion.Inverse(turn0) * (at + turn * pivot - (at0 + turn0 * pivot));
            Assert.Less(Vector3.Cross(moved, now).magnitude, 1e-4f, "the tool only goes on along itself");
            Assert.AreEqual(HeldGripRules.UnscrewReach, Vector3.Dot(moved, now), 1e-4f);
            HeldGripRules.Unscrew(ref at0, ref turn0, pivot, tip, 0f, 0.1f);
            Assert.AreEqual(HeldGripRules.AnchorFromEyes, at0, "not at work: as held");
        }

        [Test]
        public void TheTypingFingerGoesFromKeyToKey()
        {
            var keys = new System.Collections.Generic.HashSet<Vector2>();
            HeldGripRules.Typing(0f, out var was, out float liftWas);
            for (float t = 0f; t < 6f; t += 0.005f)
            {
                HeldGripRules.Typing(t, out var key, out float lift);
                Assert.LessOrEqual(Mathf.Abs(key.x), 1f);
                Assert.LessOrEqual(Mathf.Abs(key.y), 1f);
                Assert.That(lift, Is.InRange(0f, 1f));
                Assert.Less((key - was).magnitude, 0.2f, "no jump");
                Assert.Less(Mathf.Abs(lift - liftWas), 0.2f);
                float tap = Mathf.Repeat(t * HeldGripRules.TapsPerSecond, 1f);
                if (tap < HeldGripRules.TapDown * 0.9f)
                {
                    Assert.AreEqual(0f, lift, 1e-4f, "down on its key");
                    keys.Add(new Vector2(Mathf.Round(key.x * 100f), Mathf.Round(key.y * 100f)));
                }
                was = key;
                liftWas = lift;
            }
            Assert.Greater(keys.Count, 20, "all over the keys");
            var grips = UnityEditor.AssetDatabase.LoadAssetAtPath<HeldGrips>("Assets/_Game/Data/HeldGrips.asset");
            Assert.IsTrue(grips.Typing != null && grips.Typing.Made, "Tools/held_grips.sh");
            Assert.That(grips.Typing.Tip.magnitude, Is.InRange(0.1f, 0.24f), "the index fingertip, a hand's length from the wrist");
        }

        [Test]
        public void TheOpenMapHasAGripForEachHand()
        {
            var grips = UnityEditor.AssetDatabase.LoadAssetAtPath<HeldGrips>("Assets/_Game/Data/HeldGrips.asset");
            var right = grips.Map(false);
            var left = grips.Map(true);
            Assert.IsNotNull(right, "Tools/held_grips.sh");
            Assert.IsNotNull(left);
            Assert.Greater(right.Wrist.x, 0.15f, "the right hand on the sheet's right part");
            Assert.AreEqual(-right.Wrist.x, left.Wrist.x, 1e-4f);
            Assert.Less(Mathf.Abs(right.Wrist.x), 0.4f);
        }

        /// <summary>
        /// Both hands get to their places on the open map, whoever is short or tall, before their own eyes and (<paramref name="seen"/>)
        /// before a teammate's, looking level, up over it and down at it: an arm short of it comes nearer to the body, its fingers through the paper.
        /// </summary>
        [Test]
        public void BothHandsReachTheOpenMap([Values(0.93f, 1f, 1.07f)] float size, [Values(false, true)] bool seen, [Values(-40f, 0f, 30f)] float pitch)
        {
            const float dt = 1f / 30f;
            var grips = UnityEditor.AssetDatabase.LoadAssetAtPath<HeldGrips>("Assets/_Game/Data/HeldGrips.asset");
            var go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            var head = new GameObject("View").transform;
            try
            {
                go.transform.localScale *= size;
                var sheet = Object.Instantiate(TestAssets.Player.GetComponent<PlayerController>().HeldMap, head, false).transform;
                sheet.gameObject.SetActive(true);
                var turn = HeldGripRules.MapTurn(pitch);
                sheet.SetLocalPositionAndRotation(turn * HeldGripRules.MapFromEyes, turn);
                var rig = go.GetComponent<HumanRig>();
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                rig.Eyes = seen ? null : head;
                rig.Grip = sheet;
                rig.Held = seen ? sheet : null;
                (rig.HeldAt, rig.HeldTurn) = (turn * HeldGripRules.MapFromEyes, turn);
                (rig.Hold, rig.HoldLeft) = (grips.Map(false), grips.Map(true));
                rig.Cupped = true;
                for (int i = 0; i < 45; i++)
                {
                    head.SetPositionAndRotation(Vector3.up * (rig.EyeHeight > 0f ? rig.EyeHeight : 1.65f * size) + rig.ViewLean, Quaternion.Euler(pitch, 0f, 0f));
                    rig.Pose(0f, false, false, pitch, holding: true);
                    if (i == 0) rig.Settle();
                    rig.Animator.Update(dt);
                    rig.AfterAnimation(dt);
                }
                float Off(HeldGrip g, HumanBodyBones hand) => (sheet.position + sheet.rotation * g.Wrist - rig.Animator.GetBoneTransform(hand).position).magnitude;
                Assert.Less(Off(rig.Hold, HumanBodyBones.RightHand), 0.004f, "the right hand is short of its place");
                Assert.Less(Off(rig.HoldLeft, HumanBodyBones.LeftHand), 0.004f, "the left hand is short of its place");
            }
            finally { foreach (var o in new[] { go, head.gameObject }) Object.DestroyImmediate(o); }
        }

        /// <summary>
        /// An arm of each length gets to every place a thing is held at, before its own eyes and a teammate's, looking level, up
        /// and down: an arm short of it stops nearer to the body, its fingers through the thing (a torch held too far out was).
        /// Only for a short person looking far up the thing comes a little to the hand.
        /// </summary>
        [Test]
        public void AnArmReachesEveryPlaceAThingIsHeldAt([Values(0.93f, 1f, 1.07f)] float size, [Values(false, true)] bool seen, [Values(-40f, 0f, 35f)] float pitch)
        {
            const float dt = 1f / 30f;
            var grips = UnityEditor.AssetDatabase.LoadAssetAtPath<HeldGrips>("Assets/_Game/Data/HeldGrips.asset");
            var places = new System.Collections.Generic.Dictionary<Vector3, int>();                 // (the things of one way of holding share their place)
            for (int shape = 0; shape < grips.ByShape.Length; shape++)
                if (grips.Of(shape) is { } g) places.TryAdd(new Vector3(Mathf.Round(g.Wrist.x * 200f), Mathf.Round(g.Wrist.y * 200f), Mathf.Round(g.Wrist.z * 200f)), shape);
            Assert.Greater(places.Count, 1, "what points ahead has a place of its own");
            var bad = new System.Text.StringBuilder();
            foreach (int shape in places.Values)
            {
                var go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
                var head = new GameObject("View").transform;
                try
                {
                    go.transform.localScale *= size;
                    var anchor = new GameObject("Anchor").transform;
                    anchor.SetParent(head, false);
                    var rig = go.GetComponent<HumanRig>();
                    rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    rig.Animator.Rebind();
                    (rig.Eyes, rig.Grip, rig.Hold) = (seen ? null : head, anchor, grips.Of(shape));
                    rig.Held = seen ? anchor : null;
                    rig.Cupped = Stealth.Items.ItemCatalog.HeldPoseOf(shape).Compact;
                    for (int i = 0; i < 45; i++)
                    {
                        head.SetPositionAndRotation(Vector3.up * (rig.EyeHeight > 0f ? rig.EyeHeight : 1.65f * size) + rig.ViewLean, Quaternion.Euler(pitch, 0f, 0f));
                        anchor.SetLocalPositionAndRotation(HeldGripRules.AnchorFromEyes, HeldGripRules.AnchorTurn);
                        // (another's thing hangs at a head that does not pitch before his body places it: PlayerHand.UpdateHeldThing)
                        if (seen) head.rotation = Quaternion.identity;
                        if (seen) anchor.localRotation = HeldGripRules.AnchorTurn * Quaternion.Euler(pitch * 0.6f, 0f, 0f);
                        rig.Pose(0f, false, false, pitch, holding: true);
                        if (i == 0) rig.Settle();
                        rig.Animator.Update(dt);
                        rig.AfterAnimation(dt);
                    }
                    if (rig.Came > (size < 1f && pitch < 0f ? 0.035f : 0.004f)) bad.AppendLine($"{Stealth.Items.ItemCatalog.Shapes[shape].Id}: the arm is {rig.Came * 1000f:0} mm too short for its place");
                    float off = (anchor.position + anchor.rotation * rig.Hold.Wrist - rig.Animator.GetBoneTransform(HumanBodyBones.RightHand).position).magnitude;
                    if (off > 0.002f) bad.AppendLine($"{Stealth.Items.ItemCatalog.Shapes[shape].Id}: the hand is {off * 1000f:0} mm short of its place");
                }
                finally { foreach (var o in new[] { go, head.gameObject }) Object.DestroyImmediate(o); }
            }
            Assert.IsEmpty(bad.ToString());
        }

        /// <summary>No finger of a baked grip is bent backwards at its middle or last joint: let out of its neighbour too far, it looked broken.</summary>
        [Test]
        public void NoHoldingFingerIsBentBackwards()
        {
            var grips = UnityEditor.AssetDatabase.LoadAssetAtPath<HeldGrips>("Assets/_Game/Data/HeldGrips.asset");
            var go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            try
            {
                var rig = go.GetComponent<HumanRig>();
                Assert.IsTrue(rig.Fingers.Axes(false, out var along, out var palm));
                var bones = new Transform[HeldGrip.FingerBones];
                for (int i = 0; i < bones.Length; i++) bones[i] = rig.Animator.GetBoneTransform(HeldGrip.Bone(i));
                var hinge = rig.HandR.TransformDirection(Vector3.Cross(along, palm));
                var bad = new System.Text.StringBuilder();
                void Check(string id, HeldGrip g)
                {
                    for (int i = 0; i < bones.Length; i++) bones[i].localRotation = g.Fingers[i];
                    for (int f = 1; f < 5; f++)
                    {
                        Vector3 a = bones[f * 3].position, b = bones[f * 3 + 1].position, c = bones[f * 3 + 2].position;
                        float bend = Vector3.SignedAngle(b - a, c - b, hinge), last = Vector3.SignedAngle(c - b, rig.Fingers.TipNow(false, f) - c, hinge);
                        if (bend < -4f || last < -4f) bad.AppendLine($"{id}: finger {f} (1 the index) is bent backwards: the middle joint {bend:0}°, the last {last:0}°");
                    }
                }
                for (int shape = 0; shape < grips.ByShape.Length; shape++)
                    if (grips.Of(shape) is { } g) Check(Stealth.Items.ItemCatalog.Shapes[shape].Id, g);
                Check("the open map", grips.Map(false));
                Assert.IsEmpty(bad.ToString());
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AThingsSwitchIsWhereItsModelHasIt()
        {
            var visuals = UnityEditor.AssetDatabase.LoadAssetAtPath<Stealth.Items.ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            int switches = 0;
            for (int shape = 0; shape < Stealth.Items.ItemCatalog.Shapes.Length; shape++)
            {
                var at = Stealth.Items.ItemCatalog.SwitchOf(shape);
                if (at == Vector3.zero) continue;
                switches++;
                var model = visuals.Model(shape);
                float near = float.MaxValue, over = 0f;
                foreach (var part in model.GetComponentsInChildren<MeshFilter>(true))
                    foreach (var v in part.sharedMesh.vertices)
                    {
                        var p = model.transform.InverseTransformPoint(part.transform.TransformPoint(v));
                        near = Mathf.Min(near, (p - at).magnitude);
                        if (new Vector2(p.x - at.x, p.z - at.z).magnitude < 0.01f) over = Mathf.Max(over, p.y - at.y);
                    }
                string id = Stealth.Items.ItemCatalog.Shapes[shape].Id;
                Assert.Less(near, 0.009f, $"{id}: nothing of its model is where its switch is said to be");
                Assert.Less(over, 0.002f, $"{id}: its switch is under its skin");
            }
            Assert.Greater(switches, 0, "the flashlight's at least");
        }

        [Test]
        public void EveryThingHasAModelAndABakedGripOfAnArmAtEase()
        {
            var grips = UnityEditor.AssetDatabase.LoadAssetAtPath<HeldGrips>("Assets/_Game/Data/HeldGrips.asset");
            var visuals = UnityEditor.AssetDatabase.LoadAssetAtPath<Stealth.Items.ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            Assert.IsNotNull(grips, "Stealth → Bake Held Grips");
            Assert.AreEqual(Stealth.Items.ItemCatalog.Shapes.Length, grips.ByShape.Length, "a new thing: bake the grips again (Tools/held_grips.sh)");
            for (int shape = 0; shape < grips.ByShape.Length; shape++)
            {
                string id = Stealth.Items.ItemCatalog.Shapes[shape].Id;
                var g = grips.Of(shape);
                if (Stealth.Items.ItemCatalog.IsPiece(shape)) continue; // (the old pieces: nobody hands them out, they have no look)
                Assert.IsNotNull(visuals.Model(shape), $"{id}: no model");
                Assert.IsNotNull(g, $"{id}: no grip baked (Tools/held_grips.sh)");
                Assert.LessOrEqual(g.Strain, 1f, $"{id}: the wrist is wrung");
                // the hand is by the thing, before the eyes, low on the right — not across the view or behind it
                Assert.Less((g.Wrist - g.Thing).magnitude, 0.5f, $"{id}: the hand is not at the thing");
                var wrist = HeldGripRules.AnchorFromEyes + HeldGripRules.AnchorTurn * g.Wrist;
                var wish = HoldRules.Of(g.Kind, g.Kind == GripKind.Wrap && Stealth.Items.ItemCatalog.ThumbOnTop(shape));
                Assert.Less((wrist - wish.Wrist).magnitude, 0.02f, $"{id}: the wrist is not where a hand holding such a thing is");
                foreach (var q in g.Fingers)
                    Assert.AreEqual(1f, Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w), 1e-3f, $"{id}: a finger's turn is no turn");
                Assert.AreEqual(1f, Quaternion.Dot(g.ThingTurn, g.ThingTurn), 1e-3f, id);
            }
        }
    }
}
