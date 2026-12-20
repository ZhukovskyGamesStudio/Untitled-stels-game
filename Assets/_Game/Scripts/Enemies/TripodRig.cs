using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of a tripod robot on every peer (prefab RobotListener: a studio microphone on a tripod). Poses the model
    /// from the robot's place and its planted foot (<see cref="Detector.Anchor"/>, <see cref="TripodGait"/>): the three legs
    /// from the hinges under the head to their feet on the floor, the head as high as the legs' spread lets it, the
    /// microphone's holder turned to what the robot listens to; a strike swings the boom (<see cref="Strike"/>); switched
    /// off, the legs slide apart and the boom hangs.
    /// </summary>
    public class TripodRig : MonoBehaviour
    {
        [SerializeField] internal RobotController Robot;
        [Tooltip("The head: the hub the legs hinge on with everything that stands on it (a pivot at TripodGait.Crown).")]
        [SerializeField] internal Transform Head;
        [Tooltip("The three legs: a pivot at each hinge, the leg hanging along its −Y, its +Z out from the head.")]
        [SerializeField] internal Transform[] Legs = new Transform[3];
        [Tooltip("The microphone's holder: turns about the stand's axis (a pivot at TripodGait.BoomJoint, under the head).")]
        [SerializeField] internal Transform Holder;
        [Tooltip("The boom with the microphone and the pop filter: pitches at the holder (a pivot under it).")]
        [SerializeField] internal Transform Boom;

        readonly Vector3[] m_Feet = new Vector3[3];   // where each leg stands (world)
        readonly Vector3[] m_Want = new Vector3[3];
        readonly int[] m_Order = { 0, 1, 2 };
        readonly float[] m_Travel = new float[3];     // how far each foot has gone since it last stood still (it lands when it stops)
        readonly float[] m_Still = new float[3];      // how long each foot has stood
        readonly float[] m_HingeYaw = new float[3];   // each hinge's place round the head, degrees (from the prefab)
        bool m_Placed;
        Vector3 m_Heading = Vector3.forward;
        float m_Strike = -1f, m_StrikeTime = 1f, m_Slump, m_Listen, m_Seed;

        /// <summary>How fast a leg's foot goes to where it should stand, metres a second (a client's planted foot arrives a moment before its body does).</summary>
        const float FootSpeed = 6f;
        /// <summary>A foot that went this far and stopped has been set down (heard), metres; one that moves less than <see cref="StillStep"/> in a frame stands.</summary>
        const float StepFrom = 0.08f, StillStep = 0.0015f;
        /// <summary>A foot still this long has stopped (a replicated body's frames without news do not end its step), seconds.</summary>
        const float StillFor = 0.05f;
        /// <summary>Switched off, the feet slide out to this share of a leg's length.</summary>
        const float SlumpSpread = 0.86f;
        /// <summary>Listening, the holder sweeps this far to each side, degrees; the boom hangs this far when switched off.</summary>
        const float Sweep = 28f, Droop = 70f;

        void Awake()
        {
            for (int i = 0; i < Legs.Length && i < 3; i++)
                if (Legs[i] != null && Head != null)
                {
                    var o = Head.InverseTransformPoint(Legs[i].position);
                    m_HingeYaw[i] = TripodGait.AngleOf(new Vector3(o.x, 0f, o.z));
                }
            m_Seed = (transform.position.x * 5.3f + transform.position.z * 2.9f) % 7f;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[8];
        float m_Floor = float.NaN, m_FloorAt = -1f;
        Vector3 m_FloorFrom;

        /// <summary>The floor's height under the robot (its own colliders ignored; looked up again when it moved or every half second).</summary>
        float FloorUnder(Vector3 at)
        {
            if (!float.IsNaN(m_Floor) && Time.time - m_FloorAt < 0.5f && (at - m_FloorFrom).sqrMagnitude < 0.01f) return m_Floor;
            m_FloorAt = Time.time;
            m_FloorFrom = at;
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.5f, Vector3.down, s_Hits, 1.2f, Level.LevelMetrics.SolidMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = at.y;
            for (int i = 0; i < n; i++)
            {
                var h = s_Hits[i];
                if (h.collider.transform.IsChildOf(transform) || h.collider.attachedRigidbody != null || h.distance >= best) continue;
                best = h.distance;
                y = h.point.y;
            }
            return m_Floor = y;
        }

        /// <summary>Every peer: the boom strikes over <paramref name="seconds"/> (it lands at <see cref="TripodGait.StrikeHit"/> of them).</summary>
        public void Strike(float seconds)
        {
            m_StrikeTime = Mathf.Max(seconds, 0.1f);
            m_Strike = 0f;
        }

        void LateUpdate()
        {
            if (Robot == null || Head == null || Robot.Profile == null) return;
            float dt = Time.deltaTime;
            var settings = Robot.Traits.Tripod;
            bool off = Robot.IsHacked;
            m_Slump = Mathf.MoveTowards(m_Slump, off ? 1f : 0f, dt * (off ? 1.2f : 2.5f));

            var centre = transform.position;
            centre.y = FloorUnder(centre); // (the agent stands on the navmesh, a few centimetres over the floor: the feet floated)
            var planted = Robot.HasAnchor ? Robot.Anchor : centre + transform.forward * settings.Spread;
            planted.y = centre.y;
            var to = planted - centre;
            float spread = Mathf.Min(to.magnitude, settings.Spread * 1.1f);
            if (spread > 0.02f) m_Heading = to / to.magnitude;
            // switched off it sinks: the feet slide out from under it
            spread = Mathf.Lerp(spread, TripodGait.LegLength * SlumpSpread, m_Slump);
            TripodGait.Feet(centre, centre + m_Heading * spread, m_Heading, m_Want);
            if (!m_Placed)
            {
                for (int i = 0; i < 3; i++) m_Feet[i] = m_Want[i];
                m_Placed = true;
            }
            TripodGait.Assign(m_Feet, m_Want, m_Order);
            float reach = 0f;
            for (int i = 0; i < 3; i++)
            {
                var was = m_Feet[i];
                m_Feet[i] = Vector3.MoveTowards(m_Feet[i], m_Want[m_Order[i]], FootSpeed * dt);
                reach = Mathf.Max(reach, new Vector2(m_Feet[i].x - centre.x, m_Feet[i].z - centre.z).magnitude);
                // a leg that went somewhere and stopped there was set down: heard (not one sliding out from under a
                // switched-off body)
                float moved = (m_Feet[i] - was).magnitude;
                if (moved > StillStep) { m_Travel[i] += moved; m_Still[i] = 0f; }
                else if ((m_Still[i] += dt) >= StillFor)
                {
                    if (m_Travel[i] >= StepFrom && !off) Detector.FootDown.Raise(Robot, m_Feet[i]);
                    m_Travel[i] = 0f;
                }
            }

            // the head over the centre, as high as the widest leg lets it
            float yaw = transform.eulerAngles.y;
            var crown = new Vector3(centre.x, centre.y + TripodGait.CrownHeight(reach), centre.z);
            Head.SetPositionAndRotation(crown, Quaternion.Euler(0f, yaw, 0f));
            for (int i = 0; i < 3 && i < Legs.Length; i++)
            {
                if (Legs[i] == null) continue;
                var outward = TripodGait.Dir(yaw + m_HingeYaw[i]);
                var hinge = crown + outward * TripodGait.HingeRadius;
                var leg = m_Feet[i] - hinge;
                if (leg.sqrMagnitude < 1e-6f) continue;
                var flat = Vector3.ProjectOnPlane(outward, leg);
                if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(Vector3.forward, leg);
                Legs[i].SetPositionAndRotation(hinge, Quaternion.LookRotation(flat.normalized, -leg.normalized));
            }

            // the holder: listening, it sweeps; onto someone, it points at them; striking, it spins
            float want = Mathf.Sin((Time.time + m_Seed) * 0.7f) * Sweep;
            if (!off && Robot.Awareness > 0.05f && Robot.FocusClient != Detector.Nobody)
            {
                var p = Player.PlayerController.Find(Robot.FocusClient);
                if (p != null)
                {
                    var local = transform.InverseTransformDirection(p.transform.position - centre);
                    want = Mathf.Clamp(TripodGait.AngleOf(new Vector3(local.x, 0f, local.z)), -120f, 120f);
                }
            }
            if (off) want = m_Listen;
            m_Listen = Mathf.MoveTowardsAngle(m_Listen, want, (Robot.State is RobotState.Chase or RobotState.Alerted ? 360f : 90f) * dt);
            float spin = 0f, pitch = Droop * m_Slump;
            if (m_Strike >= 0f)
            {
                m_Strike += dt / m_StrikeTime;
                spin = TripodGait.StrikeSpin(m_Strike);
                pitch += TripodGait.StrikePitch(m_Strike);
                if (m_Strike >= 1f) m_Strike = -1f;
            }
            if (Holder != null) Holder.localRotation = Quaternion.Euler(0f, m_Listen + spin, 0f);
            if (Boom != null) Boom.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
