using System;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Legs that walk (guard, hound, the wall spider): every foot is planted on the surface under it (the floor, or the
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
        }

        [SerializeField] internal Leg[] Legs = Array.Empty<Leg>();

        /// <summary>A foot has landed (the end of its step): the sound director plays the step there.</summary>
        public static readonly Signal<ProceduralLegs, Vector3> FootDown = new();

        /// <summary>The robot or device these legs carry.</summary>
        public Detector Detector { get; private set; }

        /// <summary>0…1: the feet are drawn in under the body (a crouch before a leap or a blow) — by <see cref="TuckIn"/> of the way to it.</summary>
        [NonSerialized] internal float Tuck;
        /// <summary>Fully tucked, a foot stands this share of its way in towards the point under the body.</summary>
        public const float TuckIn = 0.45f;

        AnimationSettings m_S = new();
        Vector3 m_LastPos, m_Velocity;
        static readonly RaycastHit[] s_Hits = new RaycastHit[8];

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

        void LateUpdate() => Step(Time.deltaTime);

        /// <summary>One frame of the legs (the game's LateUpdate; a still picture's tool steps them itself).</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;
            var move = transform.position - m_LastPos;
            m_LastPos = transform.position;
            bool teleport = move.magnitude > 3f;
            if (!teleport) m_Velocity = Vector3.Lerp(m_Velocity, move / dt, 1f - Mathf.Exp(-8f * dt));
            var up = transform.up;
            var lead = Vector3.ProjectOnPlane(m_Velocity, up) * m_S.StepTime * 0.6f; // step a little ahead of the body

            foreach (var leg in Legs)
            {
                if (leg.Hip == null || leg.Knee == null) continue;
                float length = leg.Upper + leg.Lower;
                var rest = transform.TransformPoint(leg.RestFoot);
                var target = Ground(rest, up, length) + lead;
                if (!leg.Ready || teleport)
                {
                    leg.Planted = target;
                    leg.Stepping = false;
                    leg.Ready = true;
                }
                if (!leg.Stepping && LegMath.ShouldStep(leg.Planted, target, length * m_S.StepStride) && !OtherGroupStepping(leg.Group))
                {
                    leg.Stepping = true;
                    leg.StepT = 0f;
                    leg.From = leg.Planted;
                }
                Vector3 foot;
                if (leg.Stepping)
                {
                    leg.To = target;
                    leg.StepT += dt / Mathf.Max(0.05f, m_S.StepTime);
                    foot = LegMath.Swing(leg.From, leg.To, leg.StepT, up, length * m_S.StepLift);
                    if (leg.StepT >= 1f)
                    {
                        leg.Stepping = false;
                        leg.Planted = leg.To;
                        FootDown.Raise(this, leg.To);
                    }
                }
                else foot = leg.Planted;
                if (Tuck > 0f)
                {
                    // drawn in along the surface it stands on, towards the point under the body
                    var under = transform.position + Vector3.Project(foot - transform.position, up);
                    foot = Vector3.Lerp(foot, under, Tuck * TuckIn);
                }
                Solve(leg, foot);
            }
        }

        bool OtherGroupStepping(int group)
        {
            foreach (var l in Legs)
                if (l.Stepping && l.Group != group) return true;
            return false;
        }

        /// <summary>The surface under the foot's rest spot along the robot's −up (its own colliders ignored), or the spot itself.</summary>
        Vector3 Ground(Vector3 rest, Vector3 up, float length)
        {
            // every layer: a spider on the top floor's ceiling plants its feet on the roof (kept out of vision checks)
            int n = Physics.RaycastNonAlloc(rest + up * length, -up, s_Hits, length * 2f, Perception.SightMask | (1 << LevelMetrics.CeilingLayer), QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            var point = rest;
            for (int i = 0; i < n; i++)
            {
                var h = s_Hits[i];
                // (its own robot's colliders too: on a robot made of parts the legs are the body's, under the robot's capsule)
                if (h.collider.transform.IsChildOf(Detector != null ? Detector.transform : transform) || h.distance >= best) continue;
                best = h.distance;
                point = h.point;
            }
            return point;
        }

        void Solve(Leg leg, Vector3 foot)
        {
            leg.Hip.localRotation = leg.HipRest;
            leg.Knee.localRotation = leg.KneeRest;
            var hip = leg.Hip.position;
            var knee = LegMath.Knee(hip, foot, leg.Upper, leg.Lower, transform.TransformDirection(leg.KneeHint));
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
