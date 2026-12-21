using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The hands and feet on what the body works: both fists on the car's steering wheel, the feet on its pedals, the right hand on a safe's dial — the IK aims the hands, after the animation the fingers close round the rim, the fist on the knob, the soles on the pedals.
    /// </summary>
    public sealed class HumanRigControls
    {
        readonly HumanRig m_Rig;

        internal HumanRigControls(HumanRig owner)
        {
            m_Rig = owner;
        }

        /// <summary>
        /// The car's steering wheel this body drives with (<see cref="HoldWheel"/>, every frame; <see cref="LetGoOfWheel"/>):
        /// where each hand holds its rim, the hub and the steering column (from the wheel's face to the driver) — in the
        /// car's own space: between the game's frame and the rig's the network may move the car, and the hands go with it.
        /// </summary>
        struct WheelHands { public Transform Car; public Vector3 Left, Right, Hub, Column; }

        /// <summary>A safe's dial this body turns (<see cref="HoldDial"/>, every frame; <see cref="LetGoOfDial"/>): the knob's face, its axis out of the door, its radius, the turn.</summary>
        struct DialHand { public Vector3 Knob, Out; public float Radius, Turn; }

        WheelHands m_WheelAt;

        internal bool m_Driving;

        internal float m_Wheel;

        /// <summary>The driver's hands on the wheel of <paramref name="car"/> this frame (world points of its rim, the hub, the column).</summary>
        public void HoldWheel(Transform car, Vector3 left, Vector3 right, Vector3 hub, Vector3 column)
        {
            m_WheelAt = new WheelHands
            {
                Car = car, Left = car.InverseTransformPoint(left), Right = car.InverseTransformPoint(right),
                Hub = car.InverseTransformPoint(hub), Column = car.InverseTransformDirection(column.normalized),
            };
            m_Driving = true;
        }

        /// <summary>The wheel's rim where the car is now.</summary>
        RimGrip Rim => new(m_WheelAt.Car.TransformPoint(m_WheelAt.Hub), m_WheelAt.Car.TransformDirection(m_WheelAt.Column), Vehicles.CarLook.RimRadius, Vehicles.CarLook.RimHalf);

        /// <summary>Not driving: the hands and feet go back to what the take does with them.</summary>
        public void LetGoOfWheel()
        {
            m_Driving = false;
            m_Pedalling = false;
        }

        /// <summary>The car's pedals this frame, in its own space as the wheel (<see cref="HoldPedals"/>): each pad's middle, where the left foot rests, whether the right foot is on the brake and the left on the clutch.</summary>
        struct PedalFeet { public Transform Car; public Vector3 Gas, Brake, Clutch, Rest; public bool Braking, Shifting; }

        PedalFeet m_PedalsAt;
        bool m_Pedalling;
        float m_BrakeFoot, m_ClutchFoot;

        /// <summary>The driver's feet on the pedals this frame (world points): the right one on the accelerator or the brake, the left one by the clutch or on it.</summary>
        public void HoldPedals(Transform car, Vector3 gas, Vector3 brake, Vector3 clutch, Vector3 rest, bool braking, bool shifting)
        {
            Vector3 In(Vector3 p) => car.InverseTransformPoint(p);
            m_PedalsAt = new PedalFeet { Car = car, Gas = In(gas), Brake = In(brake), Clutch = In(clutch), Rest = In(rest), Braking = braking, Shifting = shifting };
            m_Pedalling = true;
        }

        /// <summary>
        /// After the animation, driving: the balls of the feet on the pedals (<see cref="HumanMath.PedalFoot"/>), the knees up
        /// over them — the pads move under the feet, and a foot goes over from one pedal to the next.
        /// </summary>
        internal void FeetOnPedals(float dt)
        {
            if (m_Wheel <= 0f || !m_Pedalling || m_PedalsAt.Car == null) return;
            m_Rig.BindBones();
            float move = HumanMath.PedalFootRate * dt;
            m_BrakeFoot = Mathf.MoveTowards(m_BrakeFoot, m_PedalsAt.Braking ? 1f : 0f, move);
            m_ClutchFoot = Mathf.MoveTowards(m_ClutchFoot, m_PedalsAt.Shifting ? 1f : 0f, move);
            var t = m_Rig.transform;
            float size = m_Rig.m_Size; // (in the pass: AfterAnimation)
            Vector3 At(Vector3 p) => m_PedalsAt.Car.TransformPoint(p);
            void Foot(Transform thigh, Transform shin, Transform foot, Transform toe, float side, Vector3 from, Vector3 to, float over, float fromPitch, float aside)
            {
                if (thigh == null || shin == null || foot == null || toe == null) return;
                var step = toe.position - foot.position;
                // (the sole's own tilt: the ankle stands higher over it than the ball)
                float drop = Mathf.Asin(Mathf.Clamp01((m_Rig.AnkleHeight - m_Rig.BallHeight) * size / Mathf.Max(1e-4f, step.magnitude))) * Mathf.Rad2Deg;
                HumanMath.PedalFoot(from, to, over, fromPitch, t.forward, t.up, m_Rig.BallHeight * size + HumanMath.PedalPad, out var ball, out float pitch);
                var along = Quaternion.AngleAxis(-(pitch - drop), t.right) * t.forward;
                var turn = Quaternion.FromToRotation(step, along) * foot.rotation;
                var knee = t.position + t.right * (side * aside * size) + (t.forward + t.up) * (2f * size);
                LimbIK.Reach(thigh, shin, foot, ball - along * step.magnitude, knee, m_Wheel);
                foot.rotation = Quaternion.Slerp(foot.rotation, turn, m_Wheel);
            }
            Foot(m_Rig.m_ThighR, m_Rig.m_ShinR, m_Rig.FootR, m_Rig.ToeR, 1f, At(m_PedalsAt.Gas), At(m_PedalsAt.Brake), m_BrakeFoot, HumanMath.PedalPitch, HumanMath.DriverKnee);
            Foot(m_Rig.m_ThighL, m_Rig.m_ShinL, m_Rig.FootL, m_Rig.ToeL, -1f, At(m_PedalsAt.Rest), At(m_PedalsAt.Clutch), m_ClutchFoot, HumanMath.RestPitch, Mathf.Lerp(HumanMath.DriverKnee, HumanMath.ClutchKnee, m_ClutchFoot));
        }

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
        /// Both hands to the wheel's rim (the IK pass of the upper body: it brings the arms, the elbows low and out; the
        /// grip itself is <see cref="GripTheRim"/>). The owner's body is moved under the eyes after the animation: the
        /// targets allow for last frame's shift.
        /// </summary>
        internal void OnTheWheel(float size)
        {
            if (m_WheelAt.Car == null) return;
            var shift = m_Rig.Eyes != null ? m_Rig.m_EyeShift : Vector3.zero;
            var body = m_Rig.transform;
            var chest = m_Rig.Chest != null ? m_Rig.Chest.position : body.position + body.up * (m_Rig.ChestStanding.y * 0.75f * size);
            var hub = m_WheelAt.Car.TransformPoint(m_WheelAt.Hub);
            var column = m_WheelAt.Car.TransformDirection(m_WheelAt.Column);
            Hand(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, m_WheelAt.Left, -1f);
            Hand(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, m_WheelAt.Right, 1f);

            void Hand(AvatarIKGoal goal, AvatarIKHint hint, Vector3 at, float side)
            {
                var elbow = HumanSkeleton.WheelElbow;
                m_Rig.Animator.SetIKPositionWeight(goal, m_Wheel);
                m_Rig.Animator.SetIKRotationWeight(goal, 0f);
                m_Rig.Animator.SetIKHintPositionWeight(hint, m_Wheel);
                m_Rig.Animator.SetIKPosition(goal, HumanMath.WheelWrist(m_WheelAt.Car.TransformPoint(at), hub, column, size) - shift);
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
        /// After the animation, driving: each hand round the rim (<see cref="RimGrip"/>) — the rim across the palm, the hand
        /// lying as the forearm comes, the arm solved to it, then every finger closed until its skin meets the rim
        /// (<see cref="HumanRigFingers.Wrap"/>): nothing of the hand goes through the wheel.
        /// </summary>
        internal void GripTheRim()
        {
            if (m_Wheel <= 0f || !m_Driving || m_WheelAt.Car == null) return;
            m_Rig.BindBones();
            float size = m_Rig.m_Size; // (in the pass: AfterAnimation)
            var rim = Rim;
            void Hand(bool left, Transform upper, Transform fore, Transform hand, Vector3 local)
            {
                if (upper == null || fore == null || hand == null || !m_Rig.Fingers.Axes(left, out var alongLocal, out var palmLocal)) return;
                var at = m_WheelAt.Car.TransformPoint(local);
                rim.Lie(at, fore.position, out var along, out var palm);
                var turn = HandContact.Turn(alongLocal, palmLocal, along, palm);
                var wrist = HandContact.Wrist(at - palm * rim.Half(at, palm), turn, m_Rig.Fingers.BarOnPalm(left) * size);
                var elbow = fore.position - m_Rig.transform.up * (0.2f * size) + m_Rig.transform.right * ((left ? -1f : 1f) * 0.12f * size);
                var take = hand.rotation;
                m_Rig.StretchTo(left, wrist, m_Wheel);
                LimbIK.Reach(upper, fore, hand, wrist, elbow, m_Wheel);
                hand.rotation = Quaternion.Slerp(take, turn, m_Wheel);
                m_Rig.Fingers.Wrap(left, rim, at, m_Wheel);
            }
            Hand(true, m_Rig.m_UpperArmL, m_Rig.m_ForearmL, m_Rig.m_HandL, m_WheelAt.Left);
            Hand(false, m_Rig.m_UpperArmR, m_Rig.m_ForearmR, m_Rig.HandR, m_WheelAt.Right);
        }
    }
}
