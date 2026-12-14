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
                var dir = (hand.Joint[f, 1] - hand.Joint[f, 0]).normalized;
                hand.Hinge[f] = Vector3.Cross(dir, hand.Palm).normalized;       // (turning about it brings the finger towards the palm)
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

        /// <summary>Where the palm's middle is (on its skin), in the hand bone's frame.</summary>
        public Vector3 PalmMiddle(bool left) => Know() ? (left ? m_Left : m_Right).PalmMiddle : Vector3.zero;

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
            for (int f = 0; f < 5; f++)
            {
                var take = new Quaternion[3];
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
                if (weight < 1f)
                    for (int j = 0; j < 3; j++)
                        h.Bones[f * 3 + j].localRotation = Quaternion.Slerp(take[j], h.Bones[f * 3 + j].localRotation, weight);
            }
        }
    }
}
