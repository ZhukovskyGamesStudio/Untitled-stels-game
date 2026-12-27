using System;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Legs that walk (the thumper, the wall spider): every foot is planted on the surface under it (the floor, or the
    /// wall the spider crawls on — "down" is always the robot's own −up) and stays there while the body moves; once it
    /// falls behind it steps to its new spot in an arc, the legs in two alternating groups. Knees bend by two-bone
    /// inverse kinematics (<see cref="LegMath"/>). The rig — hip and knee pivots with the thigh and shin meshes — is baked
    /// into the prefab by the asset builder (RobotRigBaker) from parts named AccentLeg{n}Upper / AccentLeg{n}Lower.
    /// Purely visual, runs on every peer after <see cref="RobotAnimator"/> has posed the body.
    /// </summary>
    public class ProceduralLegs : MonoBehaviour
    {
        public const string UpperSuffix = "Upper", LowerSuffix = "Lower";

        [Serializable]
        public class Leg
        {
            [SerializeField] internal Transform Hip, Knee;
            [Tooltip("Where the foot rests, in the robot's space.")]
            [SerializeField] internal Vector3 RestFoot;
            [Tooltip("The foot point in the knee pivot's space.")]
            [SerializeField] internal Vector3 FootInKnee;
            [Tooltip("Which way the knee bends, in the robot's space.")]
            [SerializeField] internal Vector3 KneeHint;
            public float Lower;
            [SerializeField] internal float Upper;
            [Tooltip("Legs of one group step together, the other group stays planted.")]
            public int Group;

            [NonSerialized] internal Quaternion HipRest, KneeRest;
            [NonSerialized] public Vector3 From, To;
            [NonSerialized] internal Vector3 Planted;
            [NonSerialized] internal float StepT;
            [NonSerialized] public bool Ready;
            [NonSerialized] internal bool Stepping;
            /// <summary>Out of the surface it stands on or steps to, and the same eased (the knee bends out of it).</summary>
            [NonSerialized] internal Vector3 Normal, Eased;
        }

        [SerializeField] internal Leg[] Legs = Array.Empty<Leg>();
        [Tooltip("Climbs (the spider): a foot takes hold of whatever its leg meets on its own side — in a corner some stand on one wall, some on the other, some on the ceiling.")]
        [SerializeField] internal bool Climbs;

        /// <summary>How far the feet stand from their rest spots on the average, in the robot's space (climbing: the body gives after them).</summary>
        internal Vector3 Give { get; private set; }

        /// <summary>The robot or device these legs carry.</summary>
        public Detector Detector { get; private set; }

        /// <summary>0…1: the feet are drawn in under the body (a crouch before a leap or a blow) — by <see cref="TuckIn"/> of the way to it.</summary>
        [NonSerialized] internal float Tuck;
        /// <summary>Fully tucked, a foot stands this share of its way in towards the point under the body.</summary>
        public const float TuckIn = 0.45f;

        AnimationSettings m_S = new();
        Vector3 m_LastPos, m_Velocity;

        void Awake() => Setup();

        /// <summary>Remembers the legs at rest (the game's Awake; a still picture's tool calls it itself).</summary>
        public void Setup()
        {
            var detector = GetComponentInParent<Detector>(true); // (on a robot made of parts the legs are its body's, under it)
            Detector = detector;
            if (detector != null && detector.Animation != null) m_S = detector.Animation;
            foreach (var leg in Legs)
            {
                if (leg.Hip == null || leg.Knee == null) continue;
                leg.HipRest = leg.Hip.localRotation;
                leg.KneeRest = leg.Knee.localRotation;
            }
            m_LastPos = transform.position;
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("ProceduralLegs.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            Step(Time.deltaTime);
        }

        /// <summary>One frame of the legs (the game's LateUpdate; a still picture's tool steps them itself).</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;
            var move = transform.position - m_LastPos;
            m_LastPos = transform.position;
            bool teleport = move.magnitude > 3f;
            if (!teleport) m_Velocity = Vector3.Lerp(m_Velocity, move / dt, 1f - Mathf.Exp(-8f * dt));
            var up = transform.up;
            float speed = Vector3.ProjectOnPlane(m_Velocity, up).magnitude;
            var lead = Vector3.ProjectOnPlane(m_Velocity, up) * m_S.StepTime * 0.6f; // step a little ahead of the body

            var give = Vector3.zero;
            foreach (var leg in Legs)
            {
                if (leg.Hip == null || leg.Knee == null) continue;
                float length = leg.Upper + leg.Lower;
                // (a planted foot waiting for the other group stays where it is: its ground is not looked for)
                // one that no longer reaches its foot steps out of turn
                bool late = Climbs && leg.Ready && (leg.Hip.position - leg.Planted).sqrMagnitude > length * length * 0.96f;
                bool waits = leg.Ready && !teleport && !leg.Stepping && !late && !MayStep(leg.Group);
                var normal = up;
                var target = waits ? leg.Planted : Climbs ? Hold(leg, transform.TransformPoint(leg.RestFoot) + lead, up, 1f, out normal) : Ground(transform.TransformPoint(leg.RestFoot), up, length) + lead;
                if (!leg.Ready || teleport)
                {
                    leg.Planted = target;
                    leg.Stepping = false;
                    leg.Ready = true;
                    leg.Normal = leg.Eased = normal;
                }
                if (!waits && !leg.Stepping && (late || LegMath.ShouldStep(leg.Planted, target, length * m_S.StepStride) && MayStep(leg.Group)))
                {
                    leg.Stepping = true;
                    leg.StepT = 0f;
                    leg.From = leg.Planted;
                }
                Vector3 foot;
                if (leg.Stepping)
                {
                    leg.To = target;
                    leg.Normal = normal;
                    leg.StepT += dt / Mathf.Max(0.05f, LegMath.StepTimeAt(m_S.StepTime, length, speed));
                    foot = LegMath.Swing(leg.From, leg.To, leg.StepT, Climbs ? (up + leg.Normal).normalized : up, length * m_S.StepLift);
                    if (leg.StepT >= 1f)
                    {
                        leg.Stepping = false;
                        leg.Planted = leg.To;
                        if (Detector != null) Detector.FootDown.Raise(Detector, leg.To);
                    }
                }
                else foot = leg.Planted;
                if (Climbs)
                {
                    give += transform.InverseTransformPoint(foot) - leg.RestFoot;
                    leg.Eased = Vector3.Slerp(leg.Eased, leg.Normal, 1f - Mathf.Exp(-12f * dt));
                    if (Tuck > 0f) foot = Hold(leg, foot, up, 1f - Tuck * TuckIn, out _); // (drawn in along what it stands on)
                }
                else if (Tuck > 0f)
                {
                    // drawn in along the surface it stands on, towards the point under the body
                    var under = transform.position + Vector3.Project(foot - transform.position, up);
                    foot = Vector3.Lerp(foot, under, Tuck * TuckIn);
                }
                if (Climbs) KeepKneeOut(leg, foot);
                Solve(leg, foot, Climbs ? leg.Eased : Vector3.zero);
            }
            if (Legs.Length > 0) Give = give / Legs.Length;
        }

        /// <summary>A step under way can be joined by its group till this share of it.</summary>
        const float JoinTill = 0.35f;

        /// <summary>No leg of the other group is in a step; climbing, its own group's step has only begun (joined late, and again, a group never let the other one step).</summary>
        bool MayStep(int group)
        {
            foreach (var l in Legs)
                if (l.Stepping && (l.Group != group || Climbs && l.StepT > JoinTill)) return false;
            return true;
        }

        /// <summary>What feet stand on: the house, the ceilings too (a spider on the top floor's ceiling stands on the roof), no moving body.</summary>
        static int Solid => LevelMetrics.SolidAndCeilingMask & ~LevelMetrics.MovingMask;

        /// <summary>
        /// What a climbing leg takes hold of: the surface it meets reaching from its hip to <paramref name="rest"/>, held as far
        /// from the hip as the leg likes to stand (<paramref name="share"/> of it), along that surface — or on the next
        /// one, if that comes first. The straight line from the hip to the foot is always free. Nothing there (an open
        /// door): it feels closer under itself; nothing at all (in the air): <paramref name="rest"/>.
        /// </summary>
        Vector3 Hold(Leg leg, Vector3 rest, Vector3 up, float share, out Vector3 normal)
        {
            var hip = leg.Hip.position;
            var way = rest - hip;
            float likes = Mathf.Min(way.magnitude, (leg.Upper + leg.Lower) * 0.95f) * share, reach = (leg.Upper + leg.Lower) * 0.99f;
            var out_ = Vector3.ProjectOnPlane(way, up).normalized;
            normal = up;
            RaycastHit hit = default;
            bool met = false;
            for (int i = 0; i < 4 && !met; i++) // from where it stands at rest to straight under itself
                met = Physics.Raycast(hip, Vector3.Slerp(way.normalized, -up, i / 3f), out hit, reach, Solid, QueryTriggerInteraction.Ignore);
            if (!met) return share < 1f ? hip + way * share : rest;
            for (int i = 0; i < 2; i++)
            {
                float height = Vector3.Dot(hip - hit.point, hit.normal);
                // along the surface away from the hip; met head on: up it, out of the corner
                var along = Vector3.ProjectOnPlane(out_ + up * 0.6f, hit.normal).normalized;
                var spot = hip - hit.normal * height + along * Mathf.Sqrt(Mathf.Max(0f, likes * likes - height * height));
                if (!Physics.Raycast(hip, spot - hip, out var next, (spot - hip).magnitude + 0.05f, Solid, QueryTriggerInteraction.Ignore)) break; // (an edge: the first hold is good)
                bool same = Vector3.Dot(next.normal, hit.normal) > 0.95f;
                hit = next;
                if (same) break;
            }
            normal = hit.normal;
            return hit.point;
        }

        /// <summary>The surface under the foot's rest spot along the robot's −up (the house's, not a body's), or the spot itself.</summary>
        Vector3 Ground(Vector3 rest, Vector3 up, float length)
        {
            return Physics.Raycast(rest + up * length, -up, out var hit, length * 2f, Solid, QueryTriggerInteraction.Ignore)
                ? hit.point : rest;
        }

        /// <summary>How near a surface a climbing leg's knee may come, metres.</summary>
        const float KneeRoom = 0.05f;

        /// <summary>
        /// A knee that would go into a wall is turned about the line from hip to foot, the least that gets it out of there (it
        /// eases back by itself).
        /// </summary>
        void KeepKneeOut(Leg leg, Vector3 foot)
        {
            var hip = leg.Hip.position;
            var out_ = transform.TransformDirection(leg.KneeHint);
            var hint = out_ + leg.Eased;
            var line = (foot - hip).normalized;
            for (int i = 0; i < 12; i++)
            {
                // 0, 30, -30, 60, -60… degrees
                var turned = Quaternion.AngleAxis((i + 1) / 2 * (i % 2 == 0 ? -30f : 30f), line) * hint;
                var knee = LegMath.Knee(hip, foot, leg.Upper, leg.Lower, turned);
                if (Physics.Raycast(hip, knee - hip, leg.Upper + KneeRoom, Solid, QueryTriggerInteraction.Ignore)) continue;
                if (i > 0) leg.Eased = turned - out_;
                return;
            }
        }

        void Solve(Leg leg, Vector3 foot, Vector3 normal)
        {
            leg.Hip.localRotation = leg.HipRest;
            leg.Knee.localRotation = leg.KneeRest;
            var hip = leg.Hip.position;
            var knee = LegMath.Knee(hip, foot, leg.Upper, leg.Lower, transform.TransformDirection(leg.KneeHint) + normal);
            leg.Hip.rotation = Quaternion.FromToRotation(leg.Knee.position - hip, knee - hip) * leg.Hip.rotation;
            var kneeAt = leg.Knee.position;
            var footNow = leg.Knee.TransformPoint(leg.FootInKnee);
            leg.Knee.rotation = Quaternion.FromToRotation(footNow - kneeAt, foot - kneeAt) * leg.Knee.rotation;
        }

        // ------------------------------------------------------------------ baking (asset builder)

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
        }
    }
}
