using System.Linq;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A hand's shape on its bones (<see cref="HandShape"/>): each hand's anatomy read once from the pose the skin is bound
    /// in — the hand's own axes (wrist to knuckles, out of the palm), each finger's hinge (its three joints bend about one
    /// line, towards the palm), how curled the model's loose hand already is, where the joints are — the same way the grips
    /// are made (Editor/HeldGripSolver). <see cref="Put"/> bends the fingers to a shape over whatever the take has them in;
    /// <see cref="Tip"/> and <see cref="PalmMiddle"/> say where a shape's index fingertip pad and palm's middle are, in the
    /// hand bone's frame, before the shape is put on (the wrist is placed for them: <see cref="HandContact"/>).
    /// </summary>
    public sealed class HumanRigFingers
    {
        readonly HumanRig m_Rig;

        internal HumanRigFingers(HumanRig owner)
        {
            m_Rig = owner;
        }

        /// <summary>One hand as bound: its bones, their rest turns, its axes, each finger's hinge and joints in the hand's frame.</summary>
        sealed class Hand
        {
            public Transform Bone;
            public readonly Transform[] Bones = new Transform[HeldGrip.FingerBones];
            public readonly Quaternion[] Rest = new Quaternion[HeldGrip.FingerBones];
            public Vector3 Along, Palm;
            public readonly Vector3[] Hinge = new Vector3[5];
            /// <summary>Each joint's place and the fingertip's (the fourth), per finger, in the hand's frame.</summary>
            public readonly Vector3[,] Joint = new Vector3[5, 4];
            public readonly float[,] Curled = new float[5, 3];
            public Vector3 PalmMiddle;
            /// <summary>Each finger's tip in its last bone's own frame (where the bones' line ends).</summary>
            public readonly Vector3[] TipLocal = new Vector3[5];
            /// <summary>Each bone's hinge in its own frame (it turns with the bone).</summary>
            public readonly Vector3[] HingeLocal = new Vector3[HeldGrip.FingerBones];
        }

        Hand m_Left, m_Right;
        bool m_Known;

        /// <summary>The fingertip's pad lies this far to the palm's side of the last bone's line, metres of a person of scale 1.</summary>
        const float Pad = 0.006f;
        /// <summary>The palm's skin over the plane of its bones, metres of a person of scale 1.</summary>
        const float PalmSkin = 0.012f;
        /// <summary>The last bone of a finger reaches this share of the one before it past its joint (the tip).</summary>
        const float LastBone = 0.85f;

        /// <summary>The hands as bound, read from the skin's bind poses (once).</summary>
        bool Know()
        {
            if (m_Known) return m_Left != null && m_Right != null;
            m_Known = true;
            var rig = m_Rig;
            var skin = rig.Skin != null ? rig.Skin : rig.OwnSkin;
            if (skin == null || skin.sharedMesh == null || rig.Animator == null || !rig.Animator.isHuman) return false;
            m_Right = Read(skin, false);
            m_Left = Read(skin, true);
            return m_Left != null && m_Right != null;
        }

        Hand Read(SkinnedMeshRenderer skin, bool left)
        {
            var an = m_Rig.Animator;
            var hand = new Hand { Bone = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) };
            if (hand.Bone == null) return null;
            var binds = skin.sharedMesh.bindposes;
            var bones = skin.bones;
            Matrix4x4 Bound(Transform t)
            {
                int k = System.Array.IndexOf(bones, t);
                return k >= 0 && k < binds.Length ? binds[k].inverse : Matrix4x4.zero;
            }
            var handAt = Bound(hand.Bone);
            if (handAt == Matrix4x4.zero) return null;
            var handInv = handAt.inverse;
            Vector3 At(Transform t) => handInv.MultiplyPoint(Bound(t).MultiplyPoint(Vector3.zero));
            for (int i = 0; i < HeldGrip.FingerBones; i++)
            {
                var b = hand.Bones[i] = an.GetBoneTransform(HeldGrip.Bone(i, left));
                if (b == null) return null;
                var at = Bound(b);
                var parent = Bound(b.parent);
                if (at == Matrix4x4.zero || parent == Matrix4x4.zero) return null;
                hand.Rest[i] = Quaternion.Inverse(parent.rotation) * at.rotation;
            }
            // the hand's own axes: wrist to the middle knuckle, little to index (the thumb's side), out of the palm
            hand.Along = At(hand.Bones[6]).normalized;
            var thumbSide = At(hand.Bones[3]) - At(hand.Bones[12]);
            hand.Palm = Vector3.Cross(hand.Along, thumbSide).normalized;
            if (Vector3.Dot(hand.Palm, At(hand.Bones[1]) - At(hand.Bones[3])) < 0f) hand.Palm = -hand.Palm;  // (the thumb lies on the palm's side)
            hand.PalmMiddle = At(hand.Bones[6]) * 0.5f + hand.Palm * PalmSkin;
            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 3; j++) hand.Joint[f, j] = At(hand.Bones[f * 3 + j]);
                var last = hand.Joint[f, 2] - hand.Joint[f, 1];
                hand.Joint[f, 3] = hand.Joint[f, 2] + last * LastBone;
                hand.TipLocal[f] = Bound(hand.Bones[f * 3 + 2]).inverse.MultiplyPoint(handAt.MultiplyPoint(hand.Joint[f, 3]));
                var dir = (hand.Joint[f, 1] - hand.Joint[f, 0]).normalized;
                hand.Hinge[f] = Vector3.Cross(dir, hand.Palm).normalized;       // (turning about it brings the finger towards the palm)
                for (int j = 0; j < 3; j++)
                    hand.HingeLocal[f * 3 + j] = (Quaternion.Inverse(Bound(hand.Bones[f * 3 + j]).rotation) * handAt.rotation * hand.Hinge[f]).normalized;
                // how curled the bound hand already is, joint by joint (a shape's bends are counted from straight; the thumb's
                // first joint from the palm's plane — a flat hand's thumb lies in it, the bound one hangs to the palm's side)
                var before = f == 0 ? Vector3.ProjectOnPlane(dir, hand.Palm).normalized : hand.Along;
                for (int j = 0; j < 3; j++)
                {
                    var d = (hand.Joint[f, j + 1] - hand.Joint[f, j]).normalized;
                    hand.Curled[f, j] = Vector3.SignedAngle(before, d, hand.Hinge[f]);
                    before = d;
                }
            }
            return hand;
        }

        /// <summary>The hand's own axes in its bone's frame: wrist to knuckles, out of the palm (false: not known).</summary>
        public bool Axes(bool left, out Vector3 along, out Vector3 palm)
        {
            along = Vector3.up;
            palm = Vector3.forward;
            if (!Know()) return false;
            var h = left ? m_Left : m_Right;
            along = h.Along;
            palm = h.Palm;
            return true;
        }

        /// <summary>Where the index fingertip's pad is for <paramref name="shape"/>, in the hand bone's frame (metres of the model).</summary>
        public Vector3 Tip(bool left, HandShape shape)
        {
            if (!Know()) return Vector3.zero;
            var h = left ? m_Left : m_Right;
            var p = Chain(h, shape, 1, out var lastDir);
            return p + Pad * Vector3.ProjectOnPlane(h.Palm, lastDir).normalized;
        }

        /// <summary>Where a finger's tip is now (0 the thumb … 4 the little one), in the world: the end of its bones' line, every joint's bend counted.</summary>
        internal Vector3 TipNow(bool left, int finger)
        {
            if (!Know()) return Vector3.zero;
            JointsOf(left ? m_Left : m_Right, finger);
            return m_Chain[3];
        }

        /// <summary>Where the palm's middle is (on its skin), in the hand bone's frame.</summary>
        public Vector3 PalmMiddle(bool left) => Know() ? (left ? m_Left : m_Right).PalmMiddle : Vector3.zero;

        /// <summary>Where a bar gripped in the fist touches the palm — at the roots of the fingers, on the skin — in the hand bone's frame.</summary>
        public Vector3 BarOnPalm(bool left)
        {
            if (!Know()) return Vector3.zero;
            var h = left ? m_Left : m_Right;
            return h.Joint[2, 0] * BarAlong + h.Palm * BarSkin;
        }

        /// <summary>A gripped bar lies this share of the way from the wrist to the knuckles, the palm's flesh there this thick over its bones, metres of a person of scale 1.</summary>
        const float BarAlong = 0.86f, BarSkin = 0.0285f;
        /// <summary>A gripping finger's flesh round its bones' line, the thumb's, metres of a person of scale 1.</summary>
        const float GripSkin = 0.0105f, ThumbSkin = 0.012f;
        /// <summary>The thumb lies along a gripped rim: its end so far past the index finger's knuckle, metres of a person of scale 1.</summary>
        const float ThumbPast = 0.03f;
        /// <summary>How far each joint goes round a bar at most, degrees.</summary>
        static readonly float[] s_WrapMost = { 95f, 105f, 70f };

        readonly Vector3[] m_Chain = new Vector3[4];
        readonly float[] m_Bends = new float[3], m_Beside = new float[3];
        readonly Quaternion[] m_Take = new Quaternion[HeldGrip.FingerBones];

        /// <summary>
        /// The fingers closed round a wheel's rim where the hand now lies on it, <paramref name="weight"/> of the way from how
        /// the take has them: each from straight, joint by joint, until its skin meets the rim (<see cref="RimGrip.Close"/>);
        /// the thumb laid along the rim's side to the driver.
        /// </summary>
        public void Wrap(bool left, in RimGrip rim, Vector3 at, float weight)
        {
            if (weight <= 0f || !Know()) return;
            var h = left ? m_Left : m_Right;
            float size = m_Rig.transform.lossyScale.y;
            for (int i = 0; i < HeldGrip.FingerBones; i++)
            {
                m_Take[i] = h.Bones[i].localRotation;
                h.Bones[i].localRotation = h.Rest[i];
            }
            for (int f = 1; f < 5; f++)
            {
                var hinge = h.Bone.TransformDirection(h.Hinge[f]);
                // the finger straight (the model's loose hand is a little curled)
                for (int j = 0; j < 3; j++)
                    h.Bones[f * 3 + j].rotation = Quaternion.AngleAxis(-h.Curled[f, j], hinge) * h.Bones[f * 3 + j].rotation;
                JointsOf(h, f);
                // (the hand slanted on a turned wheel: the little finger may pass the rim by — it goes no further round than its neighbour then, no lone fist)
                if (rim.Close(m_Chain, hinge, s_WrapMost, GripSkin * size, m_Bends) || f == 1) m_Bends.CopyTo(m_Beside, 0);
                else
                {
                    JointsOf(h, f);
                    rim.Close(m_Chain, hinge, m_Beside, GripSkin * size, m_Bends);
                }
                for (int j = 0; j < 3; j++)
                    h.Bones[f * 3 + j].rotation = Quaternion.AngleAxis(m_Bends[j], hinge) * h.Bones[f * 3 + j].rotation;
            }
            var thumbSide = h.Bones[3].position - h.Bones[12].position;
            float past = Vector3.Dot(h.Bones[3].position - at, thumbSide.normalized) + ThumbPast * size;
            LayThumb(h, rim.Thumb(at, thumbSide, past, ThumbSkin * size));
            // its bones out of the rim, turned at its root (the end may come off its place a little)
            for (int round = 0; round < OpposeRounds; round++)
            {
                JointsOf(h, 0);
                h.Bones[0].rotation = rim.Lift(m_Chain, ThumbSkin * size) * h.Bones[0].rotation;
            }
            if (weight < 1f)
                for (int i = 0; i < HeldGrip.FingerBones; i++)
                    h.Bones[i].localRotation = Quaternion.Slerp(m_Take[i], h.Bones[i].localRotation, weight);
        }

        /// <summary>A finger's three joints and its tip where they are now, into <see cref="m_Chain"/>.</summary>
        void JointsOf(Hand h, int f)
        {
            for (int j = 0; j < 3; j++) m_Chain[j] = h.Bones[f * 3 + j].position;
            m_Chain[3] = h.Bones[f * 3 + 2].TransformPoint(h.TipLocal[f]);
        }

        /// <summary>A finger's tip for a shape, by its joints' bends (forward kinematics in the hand's frame), and its last bone's way.</summary>
        static Vector3 Chain(Hand h, HandShape shape, int f, out Vector3 lastDir)
        {
            var p = new Vector3[4];
            for (int k = 0; k < 4; k++) p[k] = h.Joint[f, k];
            var hinge = h.Hinge[f];
            float fan = shape.Fan(f);
            if (fan != 0f)
            {
                var q = Quaternion.AngleAxis(fan, h.Palm);
                for (int k = 1; k < 4; k++) p[k] = p[0] + q * (p[k] - p[0]);
                hinge = q * hinge;
            }
            for (int j = 0; j < 3; j++)
            {
                var q = Quaternion.AngleAxis(shape.Bend(f, j) - h.Curled[f, j], hinge);
                for (int k = j + 1; k < 4; k++) p[k] = p[j] + q * (p[k] - p[j]);
            }
            lastDir = (p[3] - p[2]).normalized;
            return p[3];
        }

        /// <summary>
        /// The fingers bent to <paramref name="shape"/>, <paramref name="weight"/> of the way from how the take has them: from
        /// the rest each finger fans out about the palm's normal and bends joint by joint about its hinge.
        /// </summary>
        public void Put(bool left, HandShape shape, float weight)
        {
            if (weight <= 0f || !Know()) return;
            var h = left ? m_Left : m_Right;
            var hand = h.Bone;
            var palm = hand.TransformDirection(h.Palm);
            var thumbTake = new Quaternion[3];
            for (int f = 0; f < 5; f++)
            {
                var take = f == 0 ? thumbTake : new Quaternion[3];
                for (int j = 0; j < 3; j++)
                {
                    take[j] = h.Bones[f * 3 + j].localRotation;
                    h.Bones[f * 3 + j].localRotation = h.Rest[f * 3 + j];
                }
                var hinge = hand.TransformDirection(h.Hinge[f]);
                float fan = shape.Fan(f);
                if (fan != 0f)
                {
                    var q = Quaternion.AngleAxis(fan, palm);
                    h.Bones[f * 3].rotation = q * h.Bones[f * 3].rotation;
                    hinge = q * hinge;
                }
                for (int j = 0; j < 3; j++)
                {
                    var b = h.Bones[f * 3 + j];
                    b.rotation = Quaternion.AngleAxis(shape.Bend(f, j) - h.Curled[f, j], hinge) * b.rotation;
                }
                if (f == 0) continue;               // (the thumb: after the index, which it may be laid on)
                if (weight < 1f)
                    for (int j = 0; j < 3; j++)
                        h.Bones[f * 3 + j].localRotation = Quaternion.Slerp(take[j], h.Bones[f * 3 + j].localRotation, weight);
            }
            if (shape.Opposed > 0f) Oppose(h, palm, shape.Opposed, shape.ThumbOnMiddle);
            if (weight < 1f)
                for (int j = 0; j < 3; j++)
                    h.Bones[j].localRotation = Quaternion.Slerp(thumbTake[j], h.Bones[j].localRotation, weight);
        }

        /// <summary>
        /// The thumb's pad laid on the index finger's pad or over the tucked middle finger (<paramref name="onMiddle"/>),
        /// <paramref name="share"/> of the way from where its curl put it:
        /// <see cref="LayThumb"/>.
        /// </summary>
        void Oppose(Hand h, Vector3 palm, float share, float onMiddle)
        {
            var thumb = new[] { h.Bones[0], h.Bones[1], h.Bones[2] };
            var shaped = thumb.Select(b => b.localRotation).ToArray();
            float size = m_Rig.transform.lossyScale.y;
            var index = h.Bones[5];
            var indexTip = index.TransformPoint(h.TipLocal[1]);
            var indexWay = (indexTip - index.position).normalized;
            // the two pads touching: the thumb's line a pad's thickness each from the index's, on its palm's side
            var onIndex = indexTip + Vector3.ProjectOnPlane(palm, indexWay).normalized * (2f * Pad * size);
            // or over the tucked middle finger: the middle of its middle bone, a finger's thickness out on its back
            var middle = h.Bones[7];
            var middleWay = h.Bones[8].position - middle.position;
            var onMid = middle.position + middleWay * 0.5f - Vector3.ProjectOnPlane(palm, middleWay).normalized * (2f * HandContact.FingerSkin * size);
            LayThumb(h, Vector3.Lerp(onIndex, onMid, onMiddle));
            for (int j = 0; j < 3; j++) thumb[j].localRotation = Quaternion.Slerp(shaped[j], thumb[j].localRotation, share);
        }

        /// <summary>The thumb's end put on a point: its first joint turns any way, the two outer ones about their hinge (the cyclic coordinate descent).</summary>
        static void LayThumb(Hand h, Vector3 target)
        {
            for (int round = 0; round < OpposeRounds; round++)
                for (int j = 2; j >= 0; j--)
                {
                    var b = h.Bones[j];
                    var tip = h.Bones[2].TransformPoint(h.TipLocal[0]);
                    var from = tip - b.position;
                    var to = target - b.position;
                    if (j == 0) { b.rotation = Quaternion.FromToRotation(from, to) * b.rotation; continue; }
                    var hinge = b.rotation * h.HingeLocal[j];
                    float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(from, hinge), Vector3.ProjectOnPlane(to, hinge), hinge);
                    b.rotation = Quaternion.AngleAxis(a, hinge) * b.rotation;
                }
        }

        /// <summary>How many rounds the thumb is laid on its place.</summary>
        const int OpposeRounds = 6;

        /// <summary>
        /// The fingers (not the thumb; not the index when it presses) kept off a surface through <paramref name="surface"/>
        /// facing <paramref name="normal"/>: each knuckle turned the least that keeps its finger's joints and tip a finger's
        /// skin over it (<see cref="HandContact.Lift"/>), <paramref name="weight"/> of the way. A hand behind the surface is left as it is.
        /// </summary>
        public void KeepOff(bool left, Vector3 surface, Vector3 normal, bool pressing, float weight)
        {
            if (weight <= 0f || !Know()) return;
            var h = left ? m_Left : m_Right;
            if (Vector3.Dot(h.Bone.position - surface, normal) < 0f) return;
            float radius = HandContact.FingerSkin * m_Rig.transform.lossyScale.y;
            var chain = new Vector3[4];
            for (int f = pressing ? 2 : 1; f < 5; f++)
            {
                var knuckle = h.Bones[f * 3];
                for (int j = 0; j < 3; j++) chain[j] = h.Bones[f * 3 + j].position;
                chain[3] = h.Bones[f * 3 + 2].TransformPoint(h.TipLocal[f]);
                var hinge = Vector3.Cross(chain[1] - chain[0], h.Bone.TransformDirection(h.Palm)).normalized;
                float a = HandContact.Lift(chain, hinge, surface, normal, radius) * weight;
                if (a != 0f) knuckle.rotation = Quaternion.AngleAxis(a, hinge) * knuckle.rotation;
            }
        }
    }
}
