using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of a tripod robot on every peer (the listener: a tape recorder on a tripod, a microphone on a boom over it).
    /// It props itself along over the robot's place: how high and to which side the server says (<see cref="Detector.Anchor"/>,
    /// <see cref="BraceWay"/>), its three legs, drawn out as far as they need, hold to the floor, the walls and the ceiling
    /// round it (<see cref="BraceLegs"/>) and the body goes no farther than they reach; the crown turns with them under the head,
    /// the microphone's holder to what the robot listens to; the capsule goes where the body is. A strike swings the boom
    /// (<see cref="Strike"/>, <see cref="TripodBoom"/>); switched off it lets go and falls, its legs slide apart.
    /// </summary>
    public class TripodRig : MonoBehaviour
    {
        [SerializeField] internal RobotController Robot;
        [Tooltip("The crown the legs hinge on: it turns with them under the head (a pivot at TripodGait.Crown).")]
        [SerializeField] internal Transform Crown;
        [Tooltip("The head: everything that stands on the crown (a pivot at the same point).")]
        [SerializeField] internal Transform Head;
        [Tooltip("The three legs: a pivot at each hinge, the leg hanging along its −Y, its +Z out from the crown.")]
        [SerializeField] internal Transform[] Legs = new Transform[3];
        [Tooltip("Each leg's shin (a pivot at the knee, under the leg) and the shoe that draws out of it along its −Y.")]
        [SerializeField] internal Transform[] Rods = new Transform[3];
        [SerializeField] internal Transform[] Shoes = new Transform[3];
        [Tooltip("The microphone's holder: turns about the stand's axis (a pivot at TripodGait.BoomJoint, under the head).")]
        [SerializeField] internal Transform Holder;
        [Tooltip("The boom with the microphone: pitches at the holder (a pivot under it).")]
        [SerializeField] internal Transform Boom;

        readonly Vector3[] m_Feet = new Vector3[3];   // where each leg ends (world)
        readonly Vector3[] m_Local = new Vector3[3];
        readonly Vector3[] m_Lie = new Vector3[3];    // where they slide to, switched off
        readonly float[] m_HingeYaw = new float[3];   // each hinge's place round the crown, degrees (from the prefab)
        readonly TripodBoom m_Boom = new();
        BraceLegs m_Props;
        BraceProbe m_Probe;
        CapsuleCollider m_Capsule;
        RobotBody m_Body;
        bool m_Off, m_Lies, m_Bare;
        Vector3 m_LaidAt, m_Was, m_Velocity, m_Aside, m_Crown, m_Up = Vector3.up;
        Quaternion m_LaidTurn;
        float m_Strike = -1f, m_StrikeTime = 1f, m_Listen, m_Clock, m_CrownYaw, m_Height, m_Fall, m_Rise = float.NaN;

        /// <summary>How it props itself (the tests look at it).</summary>
        internal BraceLegs Props => m_Props;

        /// <summary>Listening, the holder sweeps this far to each side, degrees.</summary>
        const float Sweep = 28f;
        /// <summary>Farther from its body than this, the robot was put elsewhere: it stands there anew, metres.</summary>
        const float PutElsewhere = 2.5f;
        /// <summary>Falling: how fast, m/s², and how fast it turns over, degrees a second; from under this height it sinks slowly.</summary>
        const float Gravity = 9.8f, TurnsOver = 520f, SinkFrom = 1.12f, Sinks = 1.1f;

        /// <summary>As the prefab stands: where the hinges are.</summary>
        void Place()
        {
            for (int i = 0; i < 3; i++)
            {
                var o = Crown.InverseTransformPoint(Legs[i].position);
                m_HingeYaw[i] = TripodGait.AngleOf(new Vector3(o.x, 0f, o.z));
            }
            m_Props = new BraceLegs(m_HingeYaw);
            m_Probe = Probe;
            m_Capsule = Robot.GetComponent<CapsuleCollider>();
            m_Body = GetComponent<RobotBody>();
            m_Clock = (transform.position.x * 5.3f + transform.position.z * 2.9f) % 7f; // (robots out of step with each other)
        }

        float m_Floor = float.NaN, m_FloorAt = -1f;
        Vector3 m_FloorFrom;

        /// <summary>The floor's height under the robot (not a body nor a thing lying there; looked up again when it moved or every half second).</summary>
        float FloorUnder(Vector3 at)
        {
            if (!float.IsNaN(m_Floor) && Time.time - m_FloorAt < 0.5f && (at - m_FloorFrom).sqrMagnitude < 0.01f) return m_Floor;
            m_FloorAt = Time.time;
            m_FloorFrom = at;
            m_Bare = !Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 1.2f, Level.LevelMetrics.SolidMask & ~Level.LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore);
            return m_Floor = m_Bare ? at.y : hit.point.y;
        }

        /// <summary>What a leg meets: the house's solid things (with no house round it, as in pictures of it, a floor under it).</summary>
        bool Probe(Vector3 from, Vector3 dir, float reach, out Vector3 point, out Vector3 normal)
        {
            bool met = Physics.Raycast(from, dir, out var hit, reach, RobotTripodGait.HoldMask, QueryTriggerInteraction.Ignore);
            (point, normal) = (hit.point, hit.normal);
            if (met || !m_Bare || dir.y > -0.01f) return met;
            float d = (from.y - m_Floor) / -dir.y;
            (point, normal) = (from + dir * d, Vector3.up);
            return d > 0f && d <= reach;
        }

        /// <summary>Every peer: the boom strikes over <paramref name="seconds"/> (it lands at <see cref="TripodGait.StrikeHit"/> of them).</summary>
        public void Strike(float seconds)
        {
            m_StrikeTime = Mathf.Max(seconds, 0.1f);
            m_Strike = 0f;
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("TripodRig.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            Step(Time.deltaTime);
        }

        /// <summary>One frame of the pose (the game's LateUpdate; a test steps it itself).</summary>
        internal void Step(float dt)
        {
            if (dt <= 0f || Robot == null || Robot.Profile == null) return;
            var settings = Robot.Traits.Tripod;
            bool off = Robot.IsHacked;
            if (m_Lies && off && transform.position == m_LaidAt && transform.rotation == m_LaidTurn) return; // (switched off it lies as it fell)
            if (m_Props == null) Place();
            m_Clock += dt;

            var centre = transform.position;
            centre.y = FloorUnder(centre); // (the agent stands on the navmesh, a few centimetres over the floor)
            var ahead = transform.forward;
            bool anew = !m_Props.Placed || (centre - m_Was).sqrMagnitude > PutElsewhere * PutElsewhere;
            m_Velocity = anew ? Vector3.zero : Vector3.Lerp(m_Velocity, (centre - m_Was) / dt, 1f - Mathf.Exp(-12f * dt));
            m_Was = centre;
            float wanted = Robot.HasAnchor ? Robot.Anchor.y : BraceWay.Height(BraceLane.Floor);
            // the side it lies to turns with the robot; it changes only upright or upside down
            var aside = transform.right * (Robot.HasAnchor && Robot.Anchor.x < 0f ? -1f : 1f);
            if (anew || Mathf.Abs(m_Up.y) > 0.98f || Vector3.Dot(aside, m_Aside) > 0f) m_Aside = aside;
            else m_Aside = transform.right * Mathf.Sign(Vector3.Dot(transform.right, m_Aside));

            if (off) Collapse(centre, dt);
            else Prop(centre, ahead, wanted, anew, dt, settings);

            var turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, m_Up).normalized, m_Up);
            Head.SetPositionAndRotation(m_Crown, turn);
            var back = Quaternion.Inverse(turn);
            for (int i = 0; i < 3; i++) m_Local[i] = back * (m_Feet[i] - m_Crown);
            m_CrownYaw = TripodGait.CrownYaw(Vector3.zero, m_Local, m_HingeYaw, m_CrownYaw);
            Crown.SetPositionAndRotation(m_Crown, turn * Quaternion.Euler(0f, m_CrownYaw, 0f));
            for (int i = 0; i < 3; i++)
            {
                var outward = turn * TripodGait.Dir(m_CrownYaw + m_HingeYaw[i]);
                var hinge = m_Crown + outward * TripodGait.HingeRadius;
                var leg = m_Feet[i] - hinge;
                if (leg.sqrMagnitude < 1e-6f) continue;
                var side = Vector3.ProjectOnPlane(leg, m_Up);
                var knee = TripodGait.Knee(leg, m_Up, side.sqrMagnitude > 0.01f ? side.normalized : outward, out float drawn, out var bent);
                var shin = leg - knee;
                Legs[i].SetPositionAndRotation(hinge, Quaternion.LookRotation(Vector3.ProjectOnPlane(bent, knee).normalized, -knee.normalized));
                Rods[i].SetPositionAndRotation(hinge + knee, Quaternion.LookRotation(Vector3.ProjectOnPlane(bent, shin).normalized, -shin.normalized));
                Shoes[i].localPosition = Vector3.down * drawn;
            }
            Fit(centre);

            // the holder: listening, it sweeps; onto someone, it points at them; striking, it spins
            float want = Mathf.Sin(m_Clock * 0.7f) * Sweep;
            if (!off && Robot.Awareness > 0.05f && Robot.FocusClient != Detector.Nobody)
            {
                var p = Player.PlayerController.Find(Robot.FocusClient);
                if (p != null)
                {
                    var local = back * (p.transform.position + Vector3.up - m_Crown);
                    want = Mathf.Clamp(TripodGait.AngleOf(new Vector3(local.x, 0f, local.z)), -120f, 120f);
                }
            }
            if (off)
            {
                if (m_Strike >= 0f) m_Listen += TripodGait.StrikeSpin(m_Strike); // (a blow cut short: it stays as it was turned)
                m_Strike = -1f;
                want = m_Listen;
            }
            m_Listen = Mathf.MoveTowardsAngle(m_Listen, want, (Robot.State is RobotState.Chase or RobotState.Alerted ? 360f : 90f) * dt);
            float spin = 0f, blow = 0f;
            if (m_Strike >= 0f)
            {
                m_Strike += dt / m_StrikeTime;
                spin = TripodGait.StrikeSpin(m_Strike);
                blow = TripodGait.StrikePitch(m_Strike);
                if (m_Strike >= 1f) m_Strike = -1f;
            }
            float height = Vector3.Dot(m_Crown, m_Up);
            m_Boom.Step(off, float.IsNaN(m_Rise) ? 0f : Mathf.Clamp((height - m_Rise) / dt, -1f, 1f), blow, dt);
            m_Rise = height;
            Holder.localRotation = Quaternion.Euler(0f, m_Listen + spin, 0f);
            Boom.localRotation = Quaternion.Euler(m_Boom.Pitch, 0f, 0f);
            m_Lies = off && m_Fall < 0f && m_Boom.Lies;
            (m_LaidAt, m_LaidTurn) = (transform.position, transform.rotation);
        }

        /// <summary>It goes on propped between what is round it.</summary>
        void Prop(Vector3 centre, Vector3 ahead, float wanted, bool anew, float dt, TripodSettings s)
        {
            if (m_Off || anew)
            {
                if (anew) (m_Height, m_Up) = (wanted, BraceWay.Up(wanted, m_Aside));
                else m_Height = m_Crown.y - centre.y;
                if (anew) m_Props.Place(centre + Vector3.up * m_Height, m_Up, ahead, m_Probe, s);
                else m_Props.Resume(m_Crown, m_Up, ahead, m_Feet);
                m_Off = false;
            }
            m_Height = Mathf.MoveTowards(m_Height, wanted, s.ClimbSpeed * BraceLegs.Pace(m_Props.Lag) * dt);  // (it waits for its feet)
            m_Props.Step(centre + Vector3.up * m_Height, BraceWay.Up(m_Height, m_Aside), ahead, m_Velocity.magnitude > 0.05f ? m_Velocity : Vector3.zero, dt, m_Probe, s);
            (m_Crown, m_Up) = (m_Props.Crown, m_Props.Up);
            for (int i = 0; i < 3; i++)
            {
                m_Feet[i] = m_Props.Feet[i].At;
                if ((m_Props.Landed & 1 << i) != 0) Detector.FootDown.Raise(Robot, m_Feet[i]);
            }
        }

        /// <summary>Switched off: it lets go of all it held and falls to the floor, turning over; standing on it, it sinks. Its feet slide apart.</summary>
        void Collapse(Vector3 centre, float dt)
        {
            const float spread = TripodGait.SlumpSpread;
            if (!m_Off)
            {
                m_Off = true;
                m_Fall = 0f;
                if (!m_Props.Placed) (m_Crown, m_Up) = (centre + Vector3.up * BraceWay.Height(BraceLane.Floor), Vector3.up);
                // each foot out where it is already, a third of a turn from the next (by the hinges' own order, upright)
                float yaw = transform.eulerAngles.y;
                for (int i = 0; i < 3; i++) m_Lie[i] = TripodGait.Dir(yaw + m_HingeYaw[i]) * spread;
            }
            if (m_Fall >= 0f)
            {
                float floor = centre.y + TripodGait.SlumpHeight;
                m_Fall += (m_Crown.y - centre.y > SinkFrom || m_Fall > Sinks ? Gravity : Gravity * 0.25f) * dt;
                m_Crown = Vector3.MoveTowards(m_Crown, new Vector3(centre.x, m_Crown.y, centre.z), dt);
                m_Crown.y -= m_Fall * dt;
                if (m_Crown.y <= floor)
                {
                    m_Crown.y = floor;
                    if (m_Fall > 2f) Detector.FootDown.Raise(Robot, centre); // (it comes down: heard)
                }
                m_Up = BraceLegs.Toward(m_Up, Vector3.up, TurnsOver * dt, m_Aside);
                bool there = m_Crown.y <= floor && m_Up.y > 0.9999f;
                for (int i = 0; i < 3; i++)
                {
                    var to = new Vector3(m_Crown.x, centre.y, m_Crown.z) + m_Lie[i];
                    m_Feet[i] = Vector3.MoveTowards(m_Feet[i], to, (2f + m_Fall * 1.6f) * dt);
                    // (never inside the shortest its leg is, nor under the floor)
                    var leg = m_Feet[i] - m_Crown;
                    if (leg.magnitude < TripodGait.Shortest) m_Feet[i] = m_Crown + leg.normalized * TripodGait.Shortest;
                    m_Feet[i].y = Mathf.Max(m_Feet[i].y, centre.y);
                    there &= (m_Feet[i] - to).sqrMagnitude < 1e-4f;
                }
                if (there) m_Fall = -1f;
            }
        }

        /// <summary>The capsule where the body is: raised off the floor, it is only as big as the recorder with its boom; the eye's point goes with the head.</summary>
        void Fit(Vector3 centre)
        {
            if (Robot.Eye != null) Robot.Eye.position = m_Crown + m_Up * 0.4f;
            if (m_Capsule == null || m_Body == null) return;
            float up = m_Crown.y - centre.y, raised = Mathf.Clamp01((up - 1.15f) / 0.3f);
            float radius = Mathf.Lerp(m_Body.Radius, 0.4f, raised), height = Mathf.Lerp(Mathf.Max(m_Body.Height, m_Body.Radius * 2f), 1.1f, raised);
            var over = transform.InverseTransformPoint(m_Crown); // (its body is where its legs have it, not over the root)
            var mid = Vector3.Lerp(new Vector3(over.x, m_Body.CenterY, over.z), transform.InverseTransformPoint(m_Crown + m_Up * 0.35f), raised);
            if ((m_Capsule.center - mid).sqrMagnitude < 4e-4f && Mathf.Abs(m_Capsule.radius - radius) < 0.01f) return; // (a moved collider costs the physics)
            (m_Capsule.radius, m_Capsule.height, m_Capsule.center) = (radius, height, mid);
        }
    }
}
