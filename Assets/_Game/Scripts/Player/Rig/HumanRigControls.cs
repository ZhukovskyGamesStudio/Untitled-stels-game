using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The hands on what the body works: both fists on the car's steering wheel, the right hand on a safe's dial — the IK aims them, after the animation the fists close exactly on the rim and the knob.
    /// </summary>
    public sealed class HumanRigControls
    {
        readonly HumanRig m_Rig;

        internal HumanRigControls(HumanRig owner)
        {
            m_Rig = owner;
        }

        /// <summary>
        /// The car's steering wheel this body drives with, in the world (<see cref="HoldWheel"/>, every frame; <see cref="LetGoOfWheel"/>):
        /// where each hand holds its rim now and where it would with the wheel straight, the hub and the steering column
        /// (from the wheel's face to the driver). Both hands go there by IK and turn with the wheel.
        /// </summary>
        struct WheelHands { public Vector3 Left, Right, Left0, Right0, Hub, Column; }

        /// <summary>A safe's dial this body turns (<see cref="HoldDial"/>, every frame; <see cref="LetGoOfDial"/>): the knob's face, its axis out of the door, its radius, the turn.</summary>
        struct DialHand { public Vector3 Knob, Out; public float Radius, Turn; }

        WheelHands m_WheelAt;

        internal bool m_Driving;

        internal float m_Wheel;

        /// <summary>The driver's hands on the wheel this frame (world points; see <see cref="HumanMath.WheelWrist"/>).</summary>
        public void HoldWheel(Vector3 left, Vector3 right, Vector3 left0, Vector3 right0, Vector3 hub, Vector3 column)
        {
            m_WheelAt = new WheelHands { Left = left, Right = right, Left0 = left0, Right0 = right0, Hub = hub, Column = column.normalized };
            m_Driving = true;
        }

        /// <summary>Not driving: the hands go back to what the take does with them.</summary>
        public void LetGoOfWheel() => m_Driving = false;

        DialHand m_DialAt;

        internal bool m_Dialing;

        internal float m_Dial;

        /// <summary>The right hand on a safe's dial this frame (world): the fist on the knob, the wrist twisting with the dial (<see cref="HumanMath.DialRoll"/>).</summary>
        public void HoldDial(Vector3 knob, Vector3 outward, float radius, float turn)
        {
            m_DialAt = new DialHand { Knob = knob, Out = outward.normalized, Radius = radius, Turn = turn };
            m_Dialing = true;
        }

        /// <summary>Off the dial: the hand goes back to what the take does with it.</summary>
        public void LetGoOfDial() => m_Dialing = false;

        /// <summary>
        /// Both hands on the wheel's rim (the IK pass of the upper body): the wrists where the fingers close round the rim
        /// (<see cref="HumanMath.WheelWrist"/>), turned with the wheel from the way the Sit take holds them, the elbows low and
        /// out. The owner's body is moved under the eyes after the animation: the targets allow for last frame's shift.
        /// </summary>
        internal void OnTheWheel(float size)
        {
            var w = m_WheelAt;
            var shift = m_Rig.Eyes != null ? m_Rig.m_EyeShift : Vector3.zero;
            var body = m_Rig.transform;
            var chest = m_Rig.Chest != null ? m_Rig.Chest.position : body.position + body.up * (m_Rig.ChestStanding.y * 0.75f * size);
            Hand(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, w.Left, w.Left0, -1f, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleDistal);
            Hand(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, w.Right, w.Right0, 1f, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleDistal);

            void Hand(AvatarIKGoal goal, AvatarIKHint hint, Vector3 at, Vector3 at0, float side, HumanBodyBones wristBone, HumanBodyBones knuckleBone, HumanBodyBones tipBone)
            {
                // the wrist where the fist's hollow goes round the rim: the hollow from the hand's own bones (last frame's
                // pose: the hand turns slowly), or the rule of thumb before the bones are there
                var wrist = HumanMath.WheelWrist(at, w.Hub, w.Column, size);
                var hand = m_Rig.Animator.GetBoneTransform(wristBone);
                var knuckle = m_Rig.Animator.GetBoneTransform(knuckleBone);
                var tip = m_Rig.Animator.GetBoneTransform(tipBone);
                if (hand != null && knuckle != null && tip != null)
                    wrist = at - (HumanMath.FistHollow(hand.position, knuckle.position, tip.position) - hand.position);
                // (the take's hand as it holds a wheel, turned as far as the rim turned under it)
                var turn = Quaternion.FromToRotation(at0 - w.Hub, at - w.Hub);
                var rotation = turn * m_Rig.Animator.GetIKRotation(goal);
                var elbow = HumanSkeleton.WheelElbow;
                m_Rig.Animator.SetIKPositionWeight(goal, m_Wheel);
                m_Rig.Animator.SetIKRotationWeight(goal, m_Wheel);
                m_Rig.Animator.SetIKHintPositionWeight(hint, m_Wheel);
                m_Rig.Animator.SetIKPosition(goal, wrist - shift);
                m_Rig.Animator.SetIKRotation(goal, rotation);
                m_Rig.Animator.SetIKHintPosition(hint, chest - shift + (body.right * (side * elbow.x) + body.up * elbow.y + body.forward * elbow.z) * size);
            }
        }

        /// <summary>
        /// The right fist on a safe's dial (the IK pass of the upper body): the carrying fist (<see cref="HumanSkeleton.CarryHand"/>)
        /// turned to face the door, its middle on the knob, the wrist twisting with the dial — a few dozen degrees either way,
        /// then it takes a new hold (<see cref="HumanMath.DialRoll"/>); the elbow low and out to the side. The left hand keeps
        /// the take's. The owner's body is moved under the eyes after the animation: the target allows for last frame's shift.
        /// </summary>
        internal void OnTheDial(float size)
        {
            var d = m_DialAt;
            var shift = m_Rig.Eyes != null ? m_Rig.m_EyeShift : Vector3.zero;
            var up = Vector3.ProjectOnPlane(Vector3.up, d.Out);
            up = up.sqrMagnitude > 1e-4f ? up.normalized : Vector3.up;
            var facing = Quaternion.LookRotation(-d.Out, up);               // a body square to the door
            var twist = Quaternion.AngleAxis(HumanMath.DialRoll(d.Turn), d.Out);
            var wrist = d.Knob + d.Out * (HumanMath.DialWristOut * size) - up * (HumanMath.DialWristDrop * size);
            var chest = m_Rig.Chest != null ? m_Rig.Chest.position : m_Rig.transform.position + m_Rig.transform.up * (m_Rig.ChestStanding.y * 0.6f * size);
            var elbow = HumanSkeleton.WheelElbow;
            m_Rig.Animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            m_Rig.Animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            m_Rig.Animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            m_Rig.Animator.SetIKPositionWeight(AvatarIKGoal.RightHand, m_Dial);
            m_Rig.Animator.SetIKRotationWeight(AvatarIKGoal.RightHand, m_Dial);
            m_Rig.Animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, m_Dial);
            m_Rig.Animator.SetIKPosition(AvatarIKGoal.RightHand, wrist - shift);
            m_Rig.Animator.SetIKRotation(AvatarIKGoal.RightHand, twist * facing * HumanSkeleton.CarryHand);
            m_Rig.Animator.SetIKHintPosition(AvatarIKHint.RightElbow, chest - shift + facing * new Vector3(elbow.x, elbow.y, elbow.z) * size);
        }

        /// <summary>
        /// After the animation, driving: each fist's hollow exactly on its point of the rim. The IK pass only aims the hands
        /// (the humanoid's limits and the owner's body moved under the eyes leave them short of the rim once the wheel is
        /// turned — the fists hung in the air beside it); this solves the arm onto the point, the hand keeping its turn.
        /// </summary>
        internal void GripTheRim()
        {
            if (m_Wheel <= 0f || !m_Driving) return;
            m_Rig.BindBones();
            float size = m_Rig.transform.lossyScale.y;
            void Hand(bool left, Transform upper, Transform fore, Transform hand, Transform knuckle, Transform tip, Vector3 rim)
            {
                if (upper == null || fore == null || hand == null || knuckle == null || tip == null) return;
                var hollow = HumanMath.FistHollow(hand.position, knuckle.position, tip.position);
                var keep = hand.rotation;
                var elbow = fore.position - m_Rig.transform.up * (0.2f * size) + m_Rig.transform.right * ((left ? -1f : 1f) * 0.12f * size);
                LimbIK.Reach(upper, fore, hand, hand.position + (rim - hollow), elbow, m_Wheel);
                hand.rotation = keep;
            }
            Hand(true, m_Rig.m_UpperArmL, m_Rig.m_ForearmL, m_Rig.m_HandL, m_Rig.m_KnuckleL, m_Rig.m_TipL, m_WheelAt.Left);
            Hand(false, m_Rig.m_UpperArmR, m_Rig.m_ForearmR, m_Rig.HandR, m_Rig.m_KnuckleR, m_Rig.m_TipR, m_WheelAt.Right);
        }
    }
}
