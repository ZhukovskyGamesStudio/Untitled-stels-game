using System;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of a robot that has a skeleton and takes (the guard: Tools/Blender/guards; the nurse: Tools/Blender/nurses):
    /// it stands, goes, strikes, rests at its charging station and hangs switched off by its animator, on every peer, told by
    /// <see cref="RobotAnimator"/> what it does. Over the take, every frame: the feet (the nurse has none: a wheel) are put on
    /// the real floor under them (stairs, the navmesh's gap) and stay where they stand while the body leans or turns over
    /// them, the arm it drags a body with goes where <see cref="RobotAnimator"/> has it, and a foot that comes down is heard
    /// (<see cref="Detector.FootDown"/>).
    /// </summary>
    public class RobotTakes : MonoBehaviour
    {
        [Serializable]
        public class Leg
        {
            [SerializeField] internal Transform Thigh, Shin, Foot, Toe;

            [NonSerialized] internal bool Down;
            [NonSerialized] internal float Ground;
            [NonSerialized] internal Vector3 Target;
            [NonSerialized] internal Quaternion Turn;
            internal readonly FootHold Hold = new();
        }

        [Tooltip("Its animator: a state for each of its takes by name; Move is walk to run by Speed, at the rate Stride, a blow is played by Blow, 0…1.")]
        [SerializeField] internal Animator Animator;
        [Tooltip("The nurse's takes (NurseTakes), not the guards' (RobotTakeRules).")]
        [SerializeField] internal bool Nurse;
        [SerializeField] internal Transform Hips;
        [SerializeField] internal Leg[] Legs = Array.Empty<Leg>();
        [Tooltip("The arm it drags a body and strikes with.")]
        [SerializeField] internal Transform UpperArm, Forearm, Hand;
        [Tooltip("The arm whose hand holds the staff: it stays where it stands while the body leans.")]
        [SerializeField] internal Transform StaffUpperArm, StaffForearm, StaffHand;
        [Tooltip("The middle of the free hand's grip, in the hand bone's space.")]
        [SerializeField] internal Vector3 Palm;
        [Tooltip("How high the ankle and the toes' joint are over the floor with the foot flat, metres.")]
        [SerializeField] internal float AnkleHeight, ToeHeight;
        [SerializeField] internal RobotGait Gait;
        [Tooltip("The wheel it rides (the nurse): turned about its X by the way it goes, under whatever its take does with the wheel's bone.")]
        [SerializeField] internal Transform Wheel;
        [SerializeField] internal float WheelRadius;

        static readonly int SpeedId = Animator.StringToHash("Speed"), StrideId = Animator.StringToHash("Stride"), BlowId = Animator.StringToHash("Blow");

        /// <summary>Seconds the feet take to be let go as it walks off, and the arm to be taken over from the take.</summary>
        const float HoldTime = 0.2f, ArmTime = 0.15f;

        RobotAnimator m_Body;
        Detector m_Detector;
        Vector3 m_ModelBase, m_PalmNow;
        Quaternion m_ModelRest;
        bool m_Shown, m_PalmKnown;
        float m_Held, m_Arm, m_Shift, m_Seed;
        NurseTakes m_Nurse;

        /// <summary>The take it shows.</summary>
        public RobotTake Take { get; private set; }

        /// <summary>Its weapon against robots is in its hand, not where it hangs (the nurse's mallet).</summary>
        internal bool WeaponInHand => m_Nurse != null && m_Nurse.MalletInHand;

        /// <summary><paramref name="seed"/>: robots out of step with each other.</summary>
        internal void Setup(RobotAnimator body, Detector detector, float seed)
        {
            m_Body = body;
            m_Detector = detector;
            m_Seed = seed;
            m_Nurse = Nurse ? new NurseTakes(Mathf.RoundToInt(seed * 1000f)) : null;
            m_ModelBase = body.Model.localPosition;
            m_ModelRest = body.Model.localRotation;
            if (!Application.isPlaying) Animator.Rebind(); // (a still picture's tool: nothing has woken it)
        }

        /// <summary>The blow it shows for an attack: the one it was told; the nurse is told none (hers differ only in the look) and shows one of her own.</summary>
        internal StaffBlow Shows(StaffBlow blow, bool atRobot) => blow == StaffBlow.None && m_Nurse != null ? m_Nurse.Blow(atRobot) : blow;

        /// <summary>It is done with the blow it shows before its end: the nurse's needle, once she is after a robot.</summary>
        internal bool Drops(StaffBlow blow, bool armed) => m_Nurse != null && NurseTakes.Drops(blow, armed);

        /// <summary>One frame before the animator's: what the body does; a blow it strikes, <paramref name="blowAt"/> (0…1) through its take.</summary>
        internal void Play(float dt, in RobotMotion motion, StaffBlow blow = StaffBlow.None, float blowAt = 0f)
        {
            bool strikes = blow != StaffBlow.None && !motion.Off;
            var take = strikes ? BlowRules.TakeOf(blow)
                : m_Nurse != null ? m_Nurse.TakeOf(dt, motion)
                : RobotTakeRules.TakeOf(Take, motion.Off, motion.Resting, motion.Speed);
            if (strikes) Animator.SetFloat(BlowId, blowAt);
            float roll = Wheel != null ? motion.Forward * dt / WheelRadius * Mathf.Rad2Deg : 0f;
            if (roll != 0f) Wheel.Rotate(roll, 0f, 0f, Space.Self);
            if (m_Nurse == null)
            {
                Animator.SetFloat(SpeedId, Mathf.Clamp(motion.Speed, Gait.WalkSpeed, Gait.RunSpeed));
                Animator.SetFloat(StrideId, Gait.Rate(motion.Speed) * (RobotTakeRules.Backwards(motion.Forward, motion.Speed) ? -1f : 1f));
            }
            if (!m_Shown) Animator.Play(take.ToString(), 0, take == RobotTake.Off ? 1f : Mathf.Repeat(m_Seed, 1f)); // (one found switched off has settled)
            else if (take != Take) Animator.CrossFadeInFixedTime(take.ToString(), RobotTakeRules.Fade(take));
            m_Shown = true;
            Take = take;
        }

        /// <summary>Where the hand it drags with is now, in the world (false before its first frame).</summary>
        internal bool TryPalm(out Vector3 palm)
        {
            palm = transform.TransformPoint(m_PalmNow);
            return m_PalmKnown;
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("RobotTakes.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            AfterTake(Time.deltaTime);
        }

        /// <summary>One frame of a still picture's tool, where nothing runs by itself: the animator, then what goes over it.</summary>
        public void Step(float dt)
        {
            Animator.Update(dt);
            AfterTake(dt);
        }

        void AfterTake(float dt)
        {
            if (m_Body == null || !m_Shown || dt <= 0f) return;
            if (Wheel != null) PutWheel(dt);
            else PutFeet(dt);
            PutArm(dt);
            m_PalmNow = transform.InverseTransformPoint(Hand.TransformPoint(Palm));
            m_PalmKnown = true;
        }

        /// <summary>A body on a wheel comes down to the real floor whole (the navmesh lies a little over it).</summary>
        void PutWheel(float dt)
        {
            m_Shift = Mathf.Lerp(m_Shift, GroundUnder(transform.position), 1f - Mathf.Exp(-RobotTakeRules.GroundRate * dt));
            Animator.transform.localPosition = Vector3.up * m_Shift;
        }

        void PutFeet(float dt)
        {
            var model = m_Body.Model;
            bool stands = Take != RobotTake.Move && !RobotTakeRules.Strikes(Take); // (walking and striking the feet go with the take)
            bool grips = stands && m_Held <= 0f;
            m_Held = Mathf.MoveTowards(m_Held, stands ? 1f : 0f, dt / HoldTime);
            float lowest = float.MaxValue;
            for (int i = 0; i < Legs.Length; i++)
            {
                var leg = Legs[i];
                // where the take has the foot on the robot's own floor: without the lean, the sway and the swelling of the body
                var inModel = model.InverseTransformPoint(leg.Foot.position);
                var at = Unleant(leg.Foot, out var turn);
                float sole = HumanMath.Sole(inModel.y, model.InverseTransformPoint(leg.Toe.position).y, AnkleHeight, ToeHeight);
                bool landed = HumanMath.FootLands(ref leg.Down, sole, 1f) && !stands;
                if (m_Held > 0f)
                {
                    var place = new Vector3(at.x, transform.position.y + AnkleHeight, at.z);
                    float yaw = Yaw(leg);
                    if (grips || (leg.Hold.Position - place).sqrMagnitude > 1f) leg.Hold.Put(place, yaw); // (just stopped, or put elsewhere)
                    landed |= leg.Hold.Tick(dt, place, yaw, !OtherSteps(i));
                    at = Vector3.Lerp(at, leg.Hold.Position + Vector3.up * Mathf.Max(0f, at.y - place.y), m_Held);
                    turn = Quaternion.AngleAxis(Mathf.DeltaAngle(yaw, leg.Hold.Yaw) * m_Held, Vector3.up) * turn;
                }
                leg.Ground = Mathf.Lerp(leg.Ground, GroundUnder(at), 1f - Mathf.Exp(-RobotTakeRules.GroundRate * dt));
                leg.Target = at + Vector3.up * leg.Ground;
                leg.Turn = turn;
                lowest = Mathf.Min(lowest, leg.Ground);
                if (landed && m_Detector != null) Detector.FootDown.Raise(m_Detector, leg.Target - Vector3.up * AnkleHeight);
            }
            var staff = Unleant(StaffHand, out var staffTurn);
            // the body comes down to its lower foot, the other knee bends
            m_Shift = HumanMath.PlantFollow(m_Shift, lowest, dt);
            Hips.position += Vector3.up * m_Shift;
            foreach (var leg in Legs)
            {
                LimbIK.Reach(leg.Thigh, leg.Shin, leg.Foot, leg.Target, leg.Shin.position + transform.forward * 0.5f);
                leg.Foot.rotation = leg.Turn;
            }
            // a staff standing on the floor stays there too: a lunge does not drive it into the ground
            LimbIK.Reach(StaffUpperArm, StaffForearm, StaffHand, staff + Vector3.up * m_Shift, StaffForearm.position, m_Held);
            StaffHand.rotation = Quaternion.Slerp(StaffHand.rotation, staffTurn, m_Held);
        }

        /// <summary>Where the take has a bone, and how turned, without what <see cref="RobotAnimator"/> does to the whole body (the lean, the sway, the swelling).</summary>
        Vector3 Unleant(Transform bone, out Quaternion turn)
        {
            var model = m_Body.Model;
            turn = transform.rotation * m_ModelRest * Quaternion.Inverse(model.rotation) * bone.rotation;
            return transform.TransformPoint(m_ModelBase + m_ModelRest * model.InverseTransformPoint(bone.position));
        }

        /// <summary>Which way the foot points in the take, degrees about the vertical.</summary>
        static float Yaw(Leg leg)
        {
            var along = leg.Toe.position - leg.Foot.position;
            return Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
        }

        bool OtherSteps(int leg)
        {
            for (int i = 0; i < Legs.Length; i++)
                if (i != leg && Legs[i].Hold.Stepping) return true;
            return false;
        }

        /// <summary>How far the house's floor under a foot is over (or under) the robot's own height; none in reach: its own.</summary>
        float GroundUnder(Vector3 foot)
        {
            const float reach = RobotTakeRules.GroundReach;
            float own = transform.position.y;
            return Physics.Raycast(new Vector3(foot.x, own + reach, foot.z), Vector3.down, out var hit, reach * 2f, LevelMetrics.SolidMask & ~LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y - own : 0f;
        }

        void PutArm(float dt)
        {
            m_Arm = Mathf.MoveTowards(m_Arm, m_Body.ArmBusy ? 1f : 0f, dt / ArmTime);
            if (m_Arm <= 0f) return;
            m_Body.DragArmNow(out var elbow, out var hand);
            LimbIK.Reach(UpperArm, Forearm, Hand, hand, elbow, Mathf.SmoothStep(0f, 1f, m_Arm));
        }
    }
}
