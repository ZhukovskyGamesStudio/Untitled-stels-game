using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of the driller, a meat grinder on tracks (Tools/Blender/drillers): <see cref="GrinderDrive"/> works out how it turns, rolls
    /// and shakes, this puts its parts there. The hull tips and shakes with the model, the carriage with the tracks stays on the
    /// floor and only rolls with it in a lunge.
    /// </summary>
    public class GrinderBody : MachineBody
    {
        [Tooltip("What stands on the floor: the axles and springs, the wheels and the links.")]
        [SerializeField] internal Transform Carriage;
        [Tooltip("Turn about their own Z, the robot's forward: the auger with the knife and the crank; the engine's small wheel.")]
        [SerializeField] internal Transform Auger, Pulley;
        [Tooltip("The lens's stalk, a pivot in its clamp.")]
        [SerializeField] internal Transform Stalk;
        [Tooltip("The big wheels, pivots at their hubs with the axle along X: left, right. Idlers in front, sprockets behind.")]
        [SerializeField] internal Transform[] Idlers = new Transform[2], Sprockets = new Transform[2];
        [Tooltip("The small wheels, the same: left front, left rear, right front, right rear.")]
        [SerializeField] internal Transform[] Rollers = new Transform[4];
        [Tooltip("The links of each track in their order round it, pivots in their middles.")]
        [SerializeField] internal Transform[] LinksLeft = new Transform[0], LinksRight = new Transform[0];

        GrinderDrive m_Drive;
        float m_LeftShown = -1f, m_RightShown = -1f, m_RolledShown;
        bool m_Rests;

        internal GrinderDrive Drive => m_Drive;

        internal override void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            m_Drive ??= new GrinderDrive(motion.Seed);
            m_Drive.Step(motion, dt);
            lean = Quaternion.Euler(m_Drive.Pitch, 0f, m_Drive.Roll);
            shift = m_Drive.Shift + Vector3.forward * m_Drive.Rolled;
            if (m_Drive.TrackLeft != m_LeftShown) Run(0, LinksLeft, m_LeftShown = m_Drive.TrackLeft, m_Drive.WheelsLeft);
            if (m_Drive.TrackRight != m_RightShown) Run(1, LinksRight, m_RightShown = m_Drive.TrackRight, m_Drive.WheelsRight);
            if (m_Drive.Rolled != m_RolledShown) Carriage.localPosition = Vector3.forward * (m_RolledShown = m_Drive.Rolled);
            if (m_Drive.Still && m_Rests) return; // (off: it all stands)
            m_Rests = m_Drive.Still;
            Auger.localRotation = Quaternion.Euler(0f, 0f, -m_Drive.Auger);
            Pulley.localRotation = Quaternion.Euler(0f, 0f, -m_Drive.Pulley);
            Stalk.localRotation = Quaternion.Euler(m_Drive.Whip.x, 0f, m_Drive.Whip.y) * Quaternion.Euler(0f, m_Drive.Gaze, 0f);
        }

        void Run(int side, Transform[] links, float run, Vector2 wheels)
        {
            Lay(links, run);
            Idlers[side].localRotation = Quaternion.Euler(wheels.x, 0f, 0f);
            Sprockets[side].localRotation = Quaternion.Euler(GrinderDrive.Way.Tooth(0f) + wheels.x, 0f, 0f);
            for (int i = 0; i < 2; i++) Rollers[side * 2 + i].localRotation = Quaternion.Euler(wheels.y, 0f, 0f);
        }

        /// <summary>The links of one track after it ran so far (its builder lays them too).</summary>
        internal static void Lay(Transform[] links, float run)
        {
            for (int k = 0; k < links.Length; k++)
            {
                var at = GrinderDrive.Way.Link(k, run, out float turn);
                links[k].SetLocalPositionAndRotation(new Vector3(links[k].localPosition.x, at.y, at.x), Quaternion.Euler(turn, 0f, 0f));
            }
        }
    }
}
