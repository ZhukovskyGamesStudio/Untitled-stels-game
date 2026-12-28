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
            /// <summary>Climbing, it holds nothing (a leap): the foot goes with the body, near its rest.</summary>
            [NonSerialized] internal bool Loose;
            /// <summary>In the knee's space at rest: away from the hip, where the shin bows.</summary>
            [NonSerialized] internal Vector3 Bow;
            /// <summary>Degrees its shin is turned aside about its own line, out of a surface.</summary>
            [NonSerialized] internal float Roll;
        }

        [SerializeField] internal Leg[] Legs = Array.Empty<Leg>();
        [Tooltip("Climbs (the spider): a foot takes hold of whatever its leg meets on its own side — in a corner some stand on one wall, some on the other, some on the ceiling.")]
        [SerializeField] internal bool Climbs;

        /// <summary>The spider's webs in its room: they hold its feet as walls do (they have no colliders: nothing else stands on them).</summary>
        [NonSerialized] internal SpiderWebs.Sheet[] Webs = Array.Empty<SpiderWebs.Sheet>();

        /// <summary>How far the feet stand from their rest spots on the average, in the robot's space (climbing: the body gives after them).</summary>
        internal Vector3 Give { get; private set; }

        /// <summary>The robot or device these legs carry.</summary>
        public Detector Detector { get; private set; }

        /// <summary>0…1: the feet are drawn in under the body (a crouch before a leap or a blow) — by <see cref="TuckIn"/> of the way to it.</summary>
        [NonSerialized] internal float Tuck;
        /// <summary>Fully tucked, a foot stands this share of its way in towards the point under the body.</summary>
        public const float TuckIn = 0.45f;

        /// <summary>0…1: the model it carries has left the floor (a repairman up a wall): the feet go with that model, as they stand under it at rest.</summary>
        [NonSerialized] internal float Carried;
        [NonSerialized] internal Transform Carrier;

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
                leg.Bow = leg.Knee.InverseTransformDirection(leg.Knee.position - leg.Hip.position);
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

            int may = Climbs ? StepTurns.None : Turn(lead, up);

            var give = Vector3.zero;
            foreach (var leg in Legs)
            {
                if (leg.Hip == null || leg.Knee == null) continue;
                float length = leg.Upper + leg.Lower;
                // (a planted foot waiting for the other group stays where it is: its ground is not looked for)
                // one that no longer reaches its foot, or has it right under its hip, steps out of turn
                float least = Climbs ? LegMath.LeastReach(leg.Upper, leg.Lower) : 0f, apart = (leg.Hip.position - leg.Planted).magnitude;
                bool late = Climbs && leg.Ready && (apart > length * 0.98f || apart < least);
                bool waits = leg.Ready && !teleport && !leg.Stepping && !leg.Loose && !late && !(Climbs ? MayStep(leg.Group) : leg.Group == may);
                var normal = up;
                bool holds = true;
                var target = waits ? leg.Planted : Climbs ? Hold(leg, transform.TransformPoint(leg.RestFoot) + lead, up, 1f, out normal, out holds) : Ground(transform.TransformPoint(leg.RestFoot), up, length) + lead;
                if (!holds && leg.Ready && !teleport)
                {
                    // nothing to hold (a leap): it comes along, trailing a little, and takes hold with a step
                    var rest = transform.TransformPoint(leg.RestFoot);
                    var from = leg.Loose ? leg.Planted + move : leg.Stepping ? LegMath.Swing(leg.From, leg.To, leg.StepT, up, 0f) : leg.Planted;
                    leg.Planted = Vector3.Lerp(from, rest, 1f - Mathf.Exp(-LooseRate * dt));
                    var reaches = leg.Planted - leg.Hip.position;
                    if (Meets(leg.Hip.position, reaches, reaches.magnitude, out var stops, out _)) leg.Planted = stops;
                    leg.Loose = true;
                    leg.Stepping = false;
                }
                else if (leg.Loose && !waits)
                {
                    leg.Loose = false;
                    late = true;
                }
                if (!leg.Ready || teleport)
                {
                    leg.Loose = false;
                    leg.Planted = target;
                    leg.Stepping = false;
                    leg.Ready = true;
                    leg.Normal = leg.Eased = normal;
                }
                if (!waits && !leg.Loose && !leg.Stepping && (late || LegMath.ShouldStep(leg.Planted, target, length * m_S.StepStride) && (Climbs ? MayStep(leg.Group) : leg.Group == may)))
                {
                    leg.Stepping = true;
                    m_LastGroup = leg.Group;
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
                    if (Tuck > 0f) foot = Hold(leg, foot, up, 1f - Tuck * TuckIn, out _, out _); // (drawn in along what it stands on)
                }
                else if (Tuck > 0f)
                {
                    // drawn in along the surface it stands on, towards the point under the body
                    var under = transform.position + Vector3.Project(foot - transform.position, up);
                    foot = Vector3.Lerp(foot, under, Tuck * TuckIn);
                }
                if (Climbs)
                {
                    var bent = foot - leg.Hip.position;
                    if (bent.sqrMagnitude < least * least) foot = leg.Hip.position + bent.normalized * least;
                    KeepKneeOut(leg, foot);
                }
                bool carried = Carried > 0f && Carrier != null;
                if (carried) foot = Vector3.Lerp(foot, Carrier.TransformPoint(leg.RestFoot), Carried);
                Solve(leg, foot, Climbs ? leg.Eased : Vector3.zero, carried ? Carrier : transform);
                if (Climbs) RollShin(leg, foot, dt);
            }
            if (Legs.Length > 0) Give = give / Legs.Length;
        }

        /// <summary>How quickly a foot that holds nothing comes to its rest beside the body, a second.</summary>
        const float LooseRate = 14f;

        int m_LastGroup = 1;

        /// <summary>On a floor: the group that may begin a step in this frame (<see cref="StepTurns"/>).</summary>
        int Turn(Vector3 lead, Vector3 up)
        {
            int stepping = StepTurns.None;
            float furthest = 0f;
            bool due0 = false, due1 = false;
            foreach (var leg in Legs)
            {
                if (leg.Hip == null || leg.Knee == null || !leg.Ready) continue;
                if (leg.Stepping)
                {
                    stepping = leg.Group;
                    furthest = Mathf.Max(furthest, leg.StepT);
                    continue;
                }
                var behind = Vector3.ProjectOnPlane(transform.TransformPoint(leg.RestFoot) + lead - leg.Planted, up); // (its ground is looked for when it steps)
                if (!LegMath.ShouldStep(Vector3.zero, behind, (leg.Upper + leg.Lower) * m_S.StepStride)) continue;
                if (leg.Group == 0) due0 = true;
                else due1 = true;
            }
            return StepTurns.May(stepping, furthest, m_LastGroup, due0, due1);
        }

        /// <summary>Climbing: no leg of the other group is in a step, and its own group's step has only begun (joined late, and again, a group never let the other one step).</summary>
        bool MayStep(int group)
        {
            foreach (var l in Legs)
                if (l.Stepping && (l.Group != group || l.StepT > StepTurns.JoinTill)) return false;
            return true;
        }

        /// <summary>What feet stand on: the house, the ceilings too (a spider on the top floor's ceiling stands on the roof), no moving body.</summary>
        static int Solid => LevelMetrics.SolidAndCeilingMask & ~LevelMetrics.MovingMask;

        /// <summary>The first surface a climbing leg meets this way: the house's, or a web's.</summary>
        bool Meets(Vector3 from, Vector3 way, float reach, out Vector3 point, out Vector3 normal)
        {
            way.Normalize();
            bool met = Physics.Raycast(from, way, out var hit, reach, Solid, QueryTriggerInteraction.Ignore);
            (point, normal) = met ? (hit.point, hit.normal) : (from + way * reach, -way);
            if (met) reach = hit.distance;
            foreach (var web in Webs)
                if (web.Meets(from, way, reach, out float at, out var face)) (met, reach, point, normal) = (true, at, from + way * at, face);
            return met;
        }

        /// <summary>
        /// What a climbing leg takes hold of: the surface it meets reaching from its hip to <paramref name="rest"/>, held as far
        /// from the hip as the leg likes to stand (<paramref name="share"/> of it), along that surface — or on the next
        /// one, if that comes first. The straight line from the hip to the foot is always free. Nothing there (an open
        /// door): it feels closer under itself; nothing at all (in the air): <paramref name="rest"/>.
        /// </summary>
        Vector3 Hold(Leg leg, Vector3 rest, Vector3 up, float share, out Vector3 normal, out bool met)
        {
            var hip = leg.Hip.position;
            var way = rest - hip;
            float likes = Mathf.Min(way.magnitude, (leg.Upper + leg.Lower) * 0.95f) * share, least = LegMath.LeastReach(leg.Upper, leg.Lower) * 1.05f, reach = (leg.Upper + leg.Lower) * 0.99f;
            likes = Mathf.Max(likes, least); // (nearer, along the surface: never folded under its hip)
            var out_ = Vector3.ProjectOnPlane(way, up);
            if (out_.sqrMagnitude < 1e-3f) out_ = Vector3.ProjectOnPlane(hip - transform.position, up);
            out_.Normalize();
            normal = up;
            var at = rest;
            met = false;
            for (int i = 0; i < 4 && !met; i++) // from where it stands at rest to straight under itself
                met = Meets(hip, Vector3.Slerp(way.normalized, -up, i / 3f), reach, out at, out normal);
            if (!met)
            {
                normal = up;
                return share < 1f ? hip + way * share : rest;
            }
            for (int i = 0; i < 2; i++)
            {
                float height = Vector3.Dot(hip - at, normal);
                // along the surface away from the hip; met head on: up it, out of the corner
                var along = Vector3.ProjectOnPlane(out_ + up * 0.6f, normal).normalized;
                var spot = hip - normal * height + along * Mathf.Sqrt(Mathf.Max(0f, likes * likes - height * height));
                if (!Meets(hip, spot - hip, (spot - hip).magnitude + 0.05f, out var next, out var face)) break; // (an edge: the first hold is good)
                bool same = Vector3.Dot(face, normal) > 0.95f;
                (at, normal) = (next, face);
                if (same) break;
            }
            return at;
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
                if (Meets(hip, knee - hip, leg.Upper + KneeRoom, out _, out _)) continue;
                if (i > 0) leg.Eased = turned - out_;
                return;
            }
        }

        void Solve(Leg leg, Vector3 foot, Vector3 normal, Transform axes)
        {
            leg.Hip.localRotation = leg.HipRest;
            leg.Knee.localRotation = leg.KneeRest;
            var hip = leg.Hip.position;
            var knee = LegMath.Knee(hip, foot, leg.Upper, leg.Lower, axes.TransformDirection(leg.KneeHint) + normal);
            leg.Hip.rotation = Quaternion.FromToRotation(leg.Knee.position - hip, knee - hip) * leg.Hip.rotation;
            var kneeAt = leg.Knee.position;
            var footNow = leg.Knee.TransformPoint(leg.FootInKnee);
            leg.Knee.rotation = Quaternion.FromToRotation(footNow - kneeAt, foot - kneeAt) * leg.Knee.rotation;
        }

        /// <summary>How quickly a shin turns about its own line, degrees a second.</summary>
        const float RollRate = 900f;

        /// <summary>
        /// The shin of a climbing leg is a bow (its needle bends out, away from the hip): it is turned about its own line so that
        /// it bows outwards, or, where that would be into a surface (drawn in before a leap, the knee hangs out over the foot),
        /// as little aside as clears it.
        /// </summary>
        void RollShin(Leg leg, Vector3 foot, float dt)
        {
            var knee = leg.Knee.position;
            var line = (foot - knee).normalized;
            var bows = Vector3.ProjectOnPlane(leg.Knee.TransformDirection(leg.Bow), line);
            var outwards = Vector3.ProjectOnPlane(knee - leg.Hip.position, line);
            if (bows.sqrMagnitude < 1e-6f || outwards.sqrMagnitude < 1e-6f) return;
            outwards.Normalize();
            float aside = 0f, sense = leg.Roll != 0f ? Mathf.Sign(leg.Roll) : leg.RestFoot.x * leg.RestFoot.z < 0f ? -1f : 1f;
            for (int i = 0; i < 11; i++)
            {
                // 0, 30, -30, 60, -60… degrees, first the way it is already turned
                float turned = (i + 1) / 2 * (i % 2 == 0 ? -30f : 30f) * sense;
                var out_ = Quaternion.AngleAxis(turned, line) * outwards;
                if (Meets(foot - line * (leg.Lower * 0.13f), out_, leg.Lower * 0.15f, out _, out _) || Meets(foot - line * (leg.Lower * 0.4f), out_, leg.Lower * 0.2f, out _, out _)) continue;
                aside = turned;
                break;
            }
            leg.Roll = Mathf.MoveTowards(leg.Roll, aside, RollRate * dt);
            leg.Knee.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(bows, outwards, line) + leg.Roll, line) * leg.Knee.rotation;
        }

        // ------------------------------------------------------------------ baking (asset builder)

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
        }
    }
}
