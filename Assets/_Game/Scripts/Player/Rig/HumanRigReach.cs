using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A hand to a place in the world with the whole body helping (<see cref="ReachRules"/>): whoever wants a hand somewhere
    /// says so every frame (<see cref="Want"/>). After the animation the knees bend for a low place and the trunk leans
    /// towards one out of the arm's easy reach, the hips going back (<see cref="Body"/>, after the body is put upright under
    /// the owner's view: the view then goes with the leaning head, <see cref="HumanRig.ViewLean"/>); after the held things' hands the arm
    /// goes there, the shoulder girdle with it (<see cref="Arms"/>). Nothing wanted this frame: the body is as the take has it.
    /// </summary>
    public sealed class HumanRigReach
    {
        readonly HumanRig m_Rig;

        internal HumanRigReach(HumanRig owner)
        {
            m_Rig = owner;
        }

        struct Hand { public bool On; public Vector3 Wrist; public Quaternion? Turn; public float Weight; }

        Hand m_Left, m_Right;

        /// <summary>How far the body's help moved its eyes this frame.</summary>
        internal Vector3 m_EyesMoved;

        /// <summary>
        /// A hand's wrist to <paramref name="wrist"/> this frame, turned to <paramref name="turn"/> (none: straight on its
        /// forearm); <paramref name="weight"/> 0…1 from the pose as it is — the caller eases it in and out.
        /// </summary>
        public void Want(bool left, Vector3 wrist, Quaternion? turn, float weight = 1f)
        {
            var hand = new Hand { On = weight > 0f, Wrist = wrist, Turn = turn, Weight = Mathf.Clamp01(weight) };
            if (left) m_Left = hand;
            else m_Right = hand;
        }

        /// <summary>Nothing wanted any more (a frame the rig does not pose: dragged off).</summary>
        internal void Forget()
        {
            m_Left = m_Right = default;
            m_EyesMoved = Vector3.zero;
        }

        /// <summary>
        /// After the feet and the crouch: the body bends for the hands' places — the hips go down for a low one, the trunk
        /// leans (the pelvis, the loins, the chest each their share) towards one out of reach and the hips go back — the feet
        /// kept where they stand, the head still looking where it looked (the neck takes the lean back).
        /// </summary>
        internal void Body()
        {
            m_EyesMoved = Vector3.zero;
            m_Leant = 0f;
            if (!m_Left.On && !m_Right.On) return;
            var rig = m_Rig;
            rig.BindBones();
            var hips = rig.Hips;
            if (hips == null || rig.HeadBone == null) return;
            var help = ReachRules.Help.None;
            float weight = 0f;
            Pick(ref help, ref weight, false, m_Right);
            Pick(ref help, ref weight, true, m_Left);
            if (!rig.HoldFeet()) return;
            var body = rig.transform;
            float size = body.lossyScale.y, lean = help.Lean * weight;
            var before = rig.EyesNow();
            var look = rig.HeadBone.rotation;
            hips.position += ReachRules.HipsShift(help.Axis, body.up, lean, size) - body.up * (help.Drop * weight);
            hips.rotation = Quaternion.AngleAxis(lean * ReachRules.PelvisShare, help.Axis) * hips.rotation;
            var spine = rig.m_Spine;
            if (spine != null && spine != hips) spine.rotation = Quaternion.AngleAxis(lean * ReachRules.LoinsShare, help.Axis) * spine.rotation;
            if (rig.Chest != null && rig.Chest != spine) rig.Chest.rotation = Quaternion.AngleAxis(lean * ReachRules.ChestShare, help.Axis) * rig.Chest.rotation;
            // the loins and the chest bend about their own joints, higher than the hips: the shoulder came less far than the
            // rule had it — the rest is the hips' (asked again of the bones as they are now)
            for (int pass = 0; pass < LeanPasses; pass++)
            {
                if (!Short(out var shoulder, out float arm, out var target)) break;
                float more = Mathf.Min(ReachRules.LeanFor(shoulder, arm, hips.position, body.up, size, target, out var axis) * weight, ReachRules.MostLean - lean);
                if (more < 0.5f) break;
                hips.position += ReachRules.HipsShift(axis, body.up, lean + more, size) - ReachRules.HipsShift(axis, body.up, lean, size);
                hips.rotation = Quaternion.AngleAxis(more, axis) * hips.rotation;
                lean += more;
            }
            m_Leant = lean;
            rig.PutFeetBack();
            rig.HeadBone.rotation = look;
            m_EyesMoved = rig.EyesNow() - before;
        }

        /// <summary>How far the trunk leant this frame, degrees (the reach stand's log: <c>HumanReachSheet</c>).</summary>
        internal float m_Leant;

        /// <summary>How many times the lean is made good on the bones as they are.</summary>
        const int LeanPasses = 2;

        /// <summary>The hand that wants the most help (the right one first): its shoulder, its arm's length, its place.</summary>
        bool Short(out Vector3 shoulder, out float arm, out Vector3 target)
        {
            var rig = m_Rig;
            bool left = !m_Right.On;
            var hand = left ? m_Left : m_Right;
            Transform upper = left ? rig.m_UpperArmL : rig.m_UpperArmR, fore = left ? rig.m_ForearmL : rig.m_ForearmR, wrist = left ? rig.m_HandL : rig.HandR;
            shoulder = upper != null ? upper.position : default;
            target = hand.Wrist;
            arm = upper != null && fore != null && wrist != null ? (fore.position - upper.position).magnitude + (wrist.position - fore.position).magnitude : 0f;
            return arm > 0f;
        }

        /// <summary>The more of the two hands' help: the deeper drop and the further lean (with its way).</summary>
        void Pick(ref ReachRules.Help help, ref float weight, bool left, Hand hand)
        {
            if (!hand.On) return;
            var rig = m_Rig;
            Transform upper = left ? rig.m_UpperArmL : rig.m_UpperArmR, fore = left ? rig.m_ForearmL : rig.m_ForearmR, wrist = left ? rig.m_HandL : rig.HandR;
            if (upper == null || fore == null || wrist == null) return;
            float arm = (fore.position - upper.position).magnitude + (wrist.position - fore.position).magnitude;
            var body = rig.transform;
            var h = ReachRules.For(upper.position, arm, rig.Hips.position, body.position.y, body.up, body.lossyScale.y, hand.Wrist);
            help = new ReachRules.Help(Mathf.Max(help.Drop, h.Drop), Mathf.Max(help.Lean, h.Lean), h.Lean >= help.Lean ? h.Axis : help.Axis);
            weight = Mathf.Max(weight, hand.Weight);
        }

        /// <summary>After the held things' hands: each wanted hand to its place, then forgotten till it is wanted again.</summary>
        internal void Arms()
        {
            if (m_Right.On) m_Rig.ReachTo(false, m_Right.Wrist, m_Right.Turn, m_Right.Weight);
            if (m_Left.On) m_Rig.ReachTo(true, m_Left.Wrist, m_Left.Turn, m_Left.Weight);
            m_Left = m_Right = default;
        }
    }
}
