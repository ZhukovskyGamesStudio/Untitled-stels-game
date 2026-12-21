using Stealth.Game;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Floor lidar of a mobile robot (the sweeper): a red laser line spinning around it at ankle height, stopped by walls,
    /// furniture and door leaves. Feet on the floor that cross the line are noticed; a player standing on a chair or a desk, or in mid-jump,
    /// is above it. The direction comes from the shared clock, so every peer draws the same line the server senses with.
    /// </summary>
    public class RobotLidar : MonoBehaviour
    {
        [SerializeField] internal RobotController Robot;
        [SerializeField] internal LineRenderer Line;
        [Tooltip("Part of the model that turns with the line (its origin on the robot's vertical axis).")]
        [SerializeField] internal Transform Head;

        int m_Frame = -1;
        Vector3 m_Start, m_Dir;
        float m_Length;

        RobotSenses Senses => Robot.Senses;

        /// <summary>The line this frame: start (ankle height above the robot's floor), direction, length up to the first obstacle.</summary>
        public (Vector3 start, Vector3 dir, float length) Beam()
        {
            if (m_Frame == Time.frameCount) return (m_Start, m_Dir, m_Length);
            m_Frame = Time.frameCount;
            m_Dir = ScanLine.Direction(Session.ServerTimeF, Senses.LidarTurnSpeed, Robot.NetId * 41f);
            m_Start = Robot.transform.position + Vector3.up * Senses.LidarHeight;
            m_Length = Perception.BeamLength(m_Start, m_Dir, Senses.LidarRange, Robot.transform);
            return (m_Start, m_Dir, m_Length);
        }

        /// <summary>Do these feet cross the line (on the robot's floor and not above it)?</summary>
        public bool Touches(Vector3 feet)
        {
            var (start, dir, length) = Beam();
            if (!Perception.SameFloor(feet, Robot.transform.position)) return false;
            if (ScanLine.Above(feet.y, start.y)) return false; // on a chair, a desk, in the air
            return ScanLine.Crosses(start, dir, length, false, feet);
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("RobotLidar.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            if (Robot == null || Robot.Profile == null || Senses.LidarRange <= 0f) return;
            bool on = !Robot.IsHacked;
            if (Line != null) Line.enabled = on;
            if (!on) return; // hacked: the puck stops, no beam
            var (start, dir, length) = Beam();
            if (Head != null) Head.rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (Line == null) return;
            Line.SetPosition(0, start);
            Line.SetPosition(1, start + dir * length);
        }
    }
}
