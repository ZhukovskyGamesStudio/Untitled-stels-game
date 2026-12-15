using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A robot as another robot's target: what <see cref="RobotBrain"/> needs of an intruder, answered by a robot, so a
    /// renegade that turned on the servants (<see cref="RobotFeud"/>) notices, chases and strikes one of them the way it
    /// does a player. It belongs to no client: no screen shows its marker. One per robot (<see cref="RobotController.AsTarget"/>).
    /// </summary>
    public sealed class RobotTarget : IIntruder
    {
        public RobotController Robot { get; }

        readonly float m_Height;

        internal RobotTarget(RobotController robot)
        {
            Robot = robot;
            var capsule = robot.GetComponent<CapsuleCollider>();
            m_Height = capsule != null ? Mathf.Max(capsule.height, 0.5f) : 1.6f;
        }

        public ulong ClientId => Detector.Nobody;
        public Vector3 Position => Robot != null ? Robot.Feet : Vector3.zero;
        public float Height => m_Height;
        public bool IsCrouching => false;
        /// <summary>Gone or switched off (hacked, knocked out): nothing to strike.</summary>
        public bool IsDown => Robot == null || !Robot.isActiveAndEnabled || Robot.IsHacked;
        public float GroundSpeed => GroundVelocity.magnitude;
        public Vector3 GroundVelocity
        {
            get
            {
                if (Robot == null || Robot.Agent == null) return Vector3.zero;
                var v = Robot.Agent.velocity;
                v.y = 0f;
                return v;
            }
        }

        /// <summary>
        /// Nothing: a robot is struck through <see cref="RobotRoles.AttackServer"/>, which knows how long the striker's
        /// blow switches it off (<see cref="RobotTraits.FoeKnockOut"/>) — a player's kind of hit does not apply to it.
        /// </summary>
        public void HitServer(Vector3 source, DownCause cause = DownCause.Servant) { }
    }
}
