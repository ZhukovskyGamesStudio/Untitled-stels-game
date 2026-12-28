using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of a tripod robot on every peer (the listener: a tape recorder on a tripod, a microphone on a boom over it).
    /// Poses the model from the robot's place and its planted foot (<see cref="Detector.Anchor"/>, <see cref="TripodGait"/>): the
    /// three legs from the hinges of the crown to their feet on the floor, the crown turned with them, the head over it as
    /// high as the legs' spread lets it and turned as the robot is, the microphone's holder turned to what the robot listens
    /// to; a strike swings the boom (<see cref="Strike"/>, <see cref="TripodBoom"/>); switched off, the legs slide apart and the boom falls.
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
        [Tooltip("The microphone's holder: turns about the stand's axis (a pivot at TripodGait.BoomJoint, under the head).")]
        [SerializeField] internal Transform Holder;
        [Tooltip("The boom with the microphone: pitches at the holder (a pivot under it).")]
        [SerializeField] internal Transform Boom;

        readonly Vector3[] m_Feet = new Vector3[3];   // where each leg stands (world)
        readonly Vector3[] m_Want = new Vector3[3];
        readonly int[] m_Order = { 0, 1, 2 };
        readonly float[] m_Travel = new float[3];     // how far each foot has gone since it last stood still (it lands when it stops)
        readonly float[] m_Still = new float[3];      // how long each foot has stood
        readonly float[] m_HingeYaw = new float[3];   // each hinge's place round the crown, degrees (from the prefab)
        readonly TripodBoom m_Boom = new();
        bool m_Placed, m_Lies;
        Vector3 m_LaidAt;
        Quaternion m_LaidTurn;
        Vector3 m_Heading = Vector3.forward;
        float m_Strike = -1f, m_StrikeTime = 1f, m_Slump, m_Listen, m_Clock, m_CrownYaw, m_Height;

        /// <summary>How fast a leg's foot goes to where it should stand, metres a second (a client's planted foot arrives a moment before its body does).</summary>
        const float FootSpeed = 6f;
        /// <summary>A foot that went this far and stopped has been set down (heard), metres; one that moves less than <see cref="StillStep"/> in a frame stands.</summary>
        const float StepFrom = 0.08f, StillStep = 0.0015f;
        /// <summary>A foot still this long has stopped (a replicated body's frames without news do not end its step), seconds.</summary>
        const float StillFor = 0.05f;
        /// <summary>Listening, the holder sweeps this far to each side, degrees.</summary>
        const float Sweep = 28f;

        /// <summary>As the prefab stands: where the hinges are, and where it is.</summary>
        void Place()
        {
            m_Placed = true;
            for (int i = 0; i < 3; i++)
            {
                m_Feet[i] = m_Want[i];
                var o = Crown.InverseTransformPoint(Legs[i].position);
                m_HingeYaw[i] = TripodGait.AngleOf(new Vector3(o.x, 0f, o.z));
            }
            m_CrownYaw = transform.eulerAngles.y;
            m_Height = float.NaN;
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
            float y = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 1.2f, Level.LevelMetrics.SolidMask & ~Level.LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : at.y;
            return m_Floor = y;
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
            m_Clock += dt;
            m_Slump = Mathf.MoveTowards(m_Slump, off ? 1f : 0f, dt * (off ? 1.2f : 2.5f));

            var centre = transform.position;
            centre.y = FloorUnder(centre); // (the agent stands on the navmesh, a few centimetres over the floor: the feet floated)
            var planted = Robot.HasAnchor ? Robot.Anchor : centre + transform.forward * settings.Spread;
            planted.y = centre.y;
            var to = planted - centre;
            float spread = Mathf.Min(to.magnitude, settings.Spread * 1.1f);
            if (spread > 0.02f) m_Heading = to / to.magnitude;
            // switched off it sinks: the feet slide out from under it, faster and faster
            spread = Mathf.Lerp(spread, TripodGait.LegLength * TripodGait.SlumpSpread, m_Slump * m_Slump);
            TripodGait.Feet(centre, centre + m_Heading * spread, m_Heading, m_Want);
            if (!m_Placed) Place();
            TripodGait.Assign(m_Feet, m_Want, m_Order);
            float reach = 0f;
            bool stand = true;
            for (int i = 0; i < 3; i++)
            {
                var was = m_Feet[i];
                m_Feet[i] = Vector3.MoveTowards(m_Feet[i], m_Want[m_Order[i]], FootSpeed * dt);
                reach = Mathf.Max(reach, new Vector2(m_Feet[i].x - centre.x, m_Feet[i].z - centre.z).magnitude);
                // a leg that went somewhere and stopped there was set down: heard (not one sliding out from under a
                // switched-off body)
                float moved = (m_Feet[i] - was).magnitude;
                stand &= moved <= 0f;
                if (moved > StillStep) { m_Travel[i] += moved; m_Still[i] = 0f; }
                else if ((m_Still[i] += dt) >= StillFor)
                {
                    if (m_Travel[i] >= StepFrom && !off) Detector.FootDown.Raise(Robot, m_Feet[i]);
                    m_Travel[i] = 0f;
                }
            }

            // the head over the centre, as high as the widest leg lets it; the crown under it goes round with the legs
            float yaw = transform.eulerAngles.y;
            var crown = new Vector3(centre.x, centre.y + TripodGait.CrownHeight(reach), centre.z);
            Head.SetPositionAndRotation(crown, Quaternion.Euler(0f, yaw, 0f));
            m_CrownYaw = TripodGait.CrownYaw(centre, m_Feet, m_HingeYaw, m_CrownYaw);
            Crown.SetPositionAndRotation(crown, Quaternion.Euler(0f, m_CrownYaw, 0f));
            for (int i = 0; i < 3; i++)
            {
                var outward = TripodGait.Dir(m_CrownYaw + m_HingeYaw[i]);
                var hinge = crown + outward * TripodGait.HingeRadius;
                var leg = m_Feet[i] - hinge;
                if (leg.sqrMagnitude < 1e-6f) continue;
                var flat = Vector3.ProjectOnPlane(outward, leg);
                if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(Vector3.forward, leg);
                Legs[i].SetPositionAndRotation(hinge, Quaternion.LookRotation(flat.normalized, -leg.normalized));
            }

            // the holder: listening, it sweeps; onto someone, it points at them; striking, it spins
            float want = Mathf.Sin(m_Clock * 0.7f) * Sweep;
            if (!off && Robot.Awareness > 0.05f && Robot.FocusClient != Detector.Nobody)
            {
                var p = Player.PlayerController.Find(Robot.FocusClient);
                if (p != null)
                {
                    var local = transform.InverseTransformDirection(p.transform.position - centre);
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
            float height = crown.y - centre.y;
            m_Boom.Step(off, float.IsNaN(m_Height) ? 0f : (height - m_Height) / dt, blow, dt);
            m_Height = height;
            Holder.localRotation = Quaternion.Euler(0f, m_Listen + spin, 0f);
            Boom.localRotation = Quaternion.Euler(m_Boom.Pitch, 0f, 0f);
            m_Lies = off && m_Slump >= 1f && stand && m_Boom.Lies;
            (m_LaidAt, m_LaidTurn) = (transform.position, transform.rotation);
        }
    }
}
