using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The drone's body (Tools/Blender/drones): four propellers, a camera in a socket and the net's tube under the belly, each
    /// on a pivot of its own. On every peer <see cref="RobotAnimator"/> tells it how the robot goes, <see cref="DroneFlight"/>
    /// works out the rest. The rolled net is seen while it has one (<see cref="RobotController.NetSpentShown"/>); thrown, it is a
    /// <see cref="ThrownNet"/>.
    /// </summary>
    public class DroneBody : MonoBehaviour
    {
        [Tooltip("The propellers, each a pivot on its motor's axis: front left, front right, rear left, rear right.")]
        [SerializeField] internal Transform[] Rotors = new Transform[4];
        [Tooltip("The camera, a pivot in its socket.")]
        [SerializeField] internal Transform Camera;
        [Tooltip("The net's tube, a pivot on the belly plate; the rolled net is its child.")]
        [SerializeField] internal Transform Launcher;
        [SerializeField] internal GameObject RolledNet;
        [Tooltip("What flies out of the tube.")]
        [SerializeField] internal ThrownNet NetPrefab;

        DroneFlight m_Flight;
        bool m_Thrown;

        /// <summary>How far it has fallen, metres.</summary>
        internal float Fallen => m_Flight?.Fallen ?? 0f;

        /// <summary>One frame: its parts are put, <paramref name="lean"/> and <paramref name="shift"/> are the whole body's.</summary>
        internal void Fly(in DroneMotion motion, float hover, float seed, float dt, out Quaternion lean, out Vector3 shift)
        {
            m_Flight ??= new DroneFlight(seed);
            m_Flight.Tick(motion, Mathf.Max(hover - DroneFlight.Feet, 0f), dt);
            lean = Quaternion.Euler(m_Flight.Pitch, 0f, m_Flight.Roll);
            shift = m_Flight.Shift;
            for (int i = 0; i < Rotors.Length; i++) Rotors[i].localRotation = Quaternion.Euler(0f, m_Flight.Turned(i), 0f);
            Camera.localRotation = Quaternion.Euler(m_Flight.Gaze.x, m_Flight.Gaze.y, 0f);
            Launcher.localRotation = Quaternion.Euler(m_Flight.Swing.x, 0f, m_Flight.Swing.y);
            if (m_Flight.Hit > 0.6f)
                Audio.Sfx.At(Audio.Sfx.Bank?.DoorBreak, transform.position + shift, Mathf.Clamp01(m_Flight.Hit * 0.12f), Audio.Sfx.Group.Robots, 1.5f);
        }

        /// <summary>Has it a net under it now (<paramref name="spent"/>: thrown and not yet wound anew at a dock).</summary>
        internal void ShowNet(bool spent)
        {
            // (its own throw is seen before the word of it comes; the word then says when there is a new one)
            if (spent) m_Thrown = false;
            bool on = !spent && !m_Thrown;
            if (RolledNet.activeSelf != on) RolledNet.SetActive(on);
        }

        /// <summary>Every peer: the net flies out of the tube at <paramref name="aim"/>.</summary>
        internal void Throw(Vector3 from, Vector3 aim)
        {
            m_Thrown = true;
            RolledNet.SetActive(false);
            m_Flight?.Kick();
            ThrownNet.Make(NetPrefab).Throw(from, aim);
        }
    }
}
