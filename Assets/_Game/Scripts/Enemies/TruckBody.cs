using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of a robot that is a truck (the worker: Tools/Blender/workers): what rides on its springs is the body's
    /// <see cref="RobotBody.Model"/>, the wheels stand beside it on the floor. On every peer <see cref="RobotAnimator"/> tells
    /// it how the robot goes, <see cref="TruckRide"/> works out the rest.
    /// </summary>
    public class TruckBody : MonoBehaviour
    {
        [Tooltip("The wheels, each a pivot at its hub with the axle along X: front left, front right, rear left, rear right.")]
        [SerializeField] internal Transform[] Wheels = new Transform[4];

        readonly TruckRide m_Ride = new();
        float m_ShownLeft = -1f, m_ShownRight = -1f, m_ShownSteer;

        /// <summary>One frame: the wheels are put, <paramref name="lean"/> and <paramref name="shift"/> are the body's on its springs.</summary>
        internal void Ride(in TruckMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            m_Ride.Step(motion, dt);
            lean = Quaternion.Euler(m_Ride.Pitch, 0f, m_Ride.Roll);
            shift = Vector3.down * m_Ride.Sink;
            if (m_ShownLeft == m_Ride.RolledLeft && m_ShownRight == m_Ride.RolledRight && m_ShownSteer == m_Ride.Steer) return; // (it stands)
            m_ShownLeft = m_Ride.RolledLeft;
            m_ShownRight = m_Ride.RolledRight;
            m_ShownSteer = m_Ride.Steer;
            for (int i = 0; i < Wheels.Length; i++)
                Wheels[i].localRotation = Quaternion.Euler(0f, i < 2 ? m_ShownSteer : 0f, 0f) * Quaternion.Euler(i % 2 == 0 ? m_ShownLeft : m_ShownRight, 0f, 0f);
        }
    }
}
