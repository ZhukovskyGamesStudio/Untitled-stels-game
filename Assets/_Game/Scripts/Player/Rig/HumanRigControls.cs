using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The hands and feet on what the body works: both fists on the car's steering wheel, the feet on its pedals — the IK aims the hands, after the animation the fingers close round the rim, the soles on the pedals; a hand on a safe's or a charging room's dial, the fingertips round its knob.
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

        float m_DialRoll;
        Vector3 m_OnDial;       // where the wrist last was wanted on the knob (world)
        /// <summary>A hand is on a dial this frame (<see cref="HoldDial"/>, asked every frame; the rig puts it back).</summary>
        internal bool AtDial;

        /// <summary>
        /// A hand on a dial (a safe's, a charging room's) this frame (world): the fingertips round the knob, the thumb across from them,
        /// the wrist twisting with the dial — a few dozen degrees either way, then the fingers open and it goes back for a new
        /// hold (<see cref="HumanMath.DialRoll"/>). It goes there and back as any hand (<see cref="HumanRigReach"/>).
        /// <paramref name="left"/>: the left one (the right holds a thing); <paramref name="time"/>: how long it takes there, seconds;
        /// <paramref name="beside"/>: it waits open beside the knob, whose face is to be read, for its next turn; <paramref name="span"/>: how far the wrist twists on one hold;
        /// <paramref name="by"/>: how the hand takes it (a safe's, if not said).
        /// </summary>
        public void HoldDial(Vector3 knob, Vector3 outward, float radius, float turn, bool left = false, float time = DialReach, bool beside = false, float span = HumanMath.DialRollSpan, KnobHold? by = null)
        {
            if (!m_Rig.Fingers.Axes(left, out var alongLocal, out var palmLocal)) return;
            AtDial = true;
            outward = outward.normalized;
            float roll = beside ? 0f : HumanMath.DialRoll(turn, span);
            // the fingers open as they leave the knob and close over the last of the way to it, and the wrist turns back only clear of it: closed, they cut through its edge
            bool goes = m_Rig.Reach.OnWay(left, beside ? BesideMark : DialMark, out var at, out float yet);
            float away = beside && goes ? (at - m_OnDial).magnitude : 0f;
            // (called back while it leaves: as far open as it is off the knob)
            if (!beside && !goes && m_Rig.Reach.OnWay(left, BesideMark, out at, out _)) (goes, yet) = (true, (at - m_OnDial).magnitude);
            float opened = beside ? Mathf.InverseLerp(-DialEases, DialLetsGo, away) : goes ? Mathf.InverseLerp(0f, DialCloses, yet) : 1f;
            if (!beside || away >= DialCloses) m_DialRoll = Mathf.MoveTowards(m_DialRoll, roll, HumanMath.DialRegrip * m_Rig.m_Dt);
            var hold = by ?? KnobHold.Safe;
            hold.Place(outward, m_DialRoll, left, out var rim, out var finger, out var palm);
            var hand = HandContact.Turn(alongLocal, palmLocal, finger, palm);
            var tip = beside ? Vector3.Cross(outward, Vector3.up).normalized * (left ? -BesideAcross : BesideAcross) + outward * BesideOff : rim * (radius + hold.Off) - outward * hold.Deep;
            var wrist = HandContact.Wrist(knob + tip, hand, m_Rig.Fingers.Tip(left, hold.On) * m_Rig.transform.lossyScale.y);
            if (!beside)
            {
                m_OnDial = wrist;
                opened = Mathf.Max(opened, Mathf.InverseLerp(4f, 30f, Mathf.Abs(roll - m_DialRoll)));
            }
            var shape = HandShape.Lerp(hold.OnFor(m_Rig.transform.lossyScale.y), hold.Open, opened);
            m_Rig.Reach.Want(left, wrist, hand, shape: shape, pace: new ReachPace { Time = time, Mark = beside ? BesideMark : DialMark, Steady = true, Lean = HandWorkRules.DoorLean, Swing = beside ? Vector3.zero : outward * (hold.Before * m_Rig.transform.lossyScale.y) });
        }

        /// <summary>How long the hand takes to a dial, seconds.</summary>
        const float DialReach = 0.45f;
        // the fingers close over the last so many metres to a knob, and open over the first so many off it, a little open as they start (a frame late, they were still in its edge)
        const float DialCloses = 0.03f, DialLetsGo = 0.006f, DialEases = 0.003f;
        const int DialMark = -77, BesideMark = -78, FingerMark = -79; // (an act's are counted up from 1)

        Vector3 m_FingerAt;     // where the fingertip is on its way from key to key of a panel, eased
        bool m_FingerIn;        // a press it has not shown yet

        /// <summary>
        /// A fingertip before a key or a toggle of a panel this frame (world), gliding from one to the next as the pointer does;
        /// <paramref name="press"/>: it goes in now, as soon as it is there.
        /// </summary>
        internal void FingerAt(Vector3 at, Vector3 outward, bool left, bool press)
        {
            AtDial = true;
            var before = at + outward * HandWorkRules.ReadyOff;
            if (!m_Rig.Reach.Reaching(left)) (m_FingerAt, m_FingerIn) = (before, false);
            m_FingerIn |= press;
            bool taps = m_FingerIn || m_Rig.Reach.Tapping(left);
            m_FingerAt = Vector3.Lerp(m_FingerAt, taps ? at : before, 1f - Mathf.Exp(-FingerFollow * m_Rig.m_Dt));
            m_Rig.Reach.Touch(left, m_FingerAt, outward, HandShape.Point, pace: new ReachPace { Time = DialReach, Mark = FingerMark, Steady = true, Lean = HandWorkRules.DoorLean });
            if (!m_FingerIn || m_Rig.Reach.Tapping(left) || !m_Rig.Reach.There(left) || (m_FingerAt - at).sqrMagnitude > OnKey * OnKey) return;
            m_FingerIn = false;
            m_Rig.Reach.Tap(left);
        }

        /// <summary>The finger is on its way into a key, or in it.</summary>
        internal bool FingerGoesIn(bool left) => m_FingerIn || m_Rig.Reach.Tapping(left);

        /// <summary>How fast a finger goes after the pointer, 1/s (quicker than after the eyes: a press waits for it); so near to a key's face it is on it, metres.</summary>
        const float FingerFollow = 26f, OnKey = 0.008f;

        // a hand waiting beside a dial: how far to its own side of the knob's middle the index fingertip is and off its face, metres — clear of the scale round it
        const float BesideAcross = 0.15f, BesideOff = 0.068f;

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
