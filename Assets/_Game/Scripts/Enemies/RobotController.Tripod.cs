using Stealth.Player;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Enemies
{
    /// <summary>
    /// A robot that is a tripod (the listener; server). The navmesh agent only finds its way: the body is moved by the
    /// tripod's own walk (<see cref="TripodWalk"/>) — it plants the foot nearest to where it goes, draws its legs together
    /// onto it, turns about it and spreads them again — and its planted foot is replicated (<see cref="Detector.Anchor"/>)
    /// so that every peer poses the legs (<see cref="TripodRig"/>). Its strike is a swing of the microphone: the windup
    /// of its attack (<see cref="RobotTraits.Windup"/>, <see cref="TelegraphRules"/>).
    /// </summary>
    public partial class RobotController
    {
        [Tooltip("A tripod's body (the listener): the robot walks by planting a foot and folding onto it (TripodWalk).")]
        public TripodRig Tripod;

        TripodWalk m_Walk;

        /// <summary>Server, on spawn: the walk starts standing where the robot was put; the agent no longer moves the body.</summary>
        void BeginTripodServer()
        {
            if (Tripod == null) return;
            m_Walk = new TripodWalk(transform.position, transform.eulerAngles.y, Traits.Tripod.Spread);
            m_Agent.updatePosition = false;
            m_Agent.updateRotation = false;
            SetAnchor(m_Walk.Pivot);
        }

        /// <summary>Its centre can go straight from one point to another: both on the navmesh, nothing between.</summary>
        bool TripodClear(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(to, out var end, 0.25f, m_Agent.areaMask)) return false;
            if (!NavMesh.SamplePosition(from, out var start, 0.35f, m_Agent.areaMask)) return false;
            return !NavMesh.Raycast(start.position, end.position, out _, m_Agent.areaMask);
        }

        /// <summary>Server, every frame after the brain: one frame of the walk along the agent's way; the agent follows the body.</summary>
        void UpdateTripodServer(float dt)
        {
            if (m_Walk == null) return;
            var s = Traits.Tripod;
            bool standing = m_Walk.Phase == TripodPhase.Standing;
            bool way = !m_Agent.isStopped && m_Agent.hasPath; // (a new way being worked out: it goes on by the one it has)
            // a new step only for a way worth it; a step begun is finished while it may move
            bool wants = way && (!standing || m_Agent.remainingDistance > s.WorthAStep);
            var goal = way ? m_Agent.steeringTarget : transform.position;
            if (m_Walk.Tick(wants, goal, m_Agent.speed, dt, s, TripodClear))
            {
                var at = m_Walk.Centre;
                if (NavMesh.SamplePosition(at, out var hit, 0.6f, m_Agent.areaMask)) at.y = hit.position.y;
                transform.position = at;
                Face(goal, dt * 0.6f);
            }
            m_Agent.nextPosition = transform.position;
            SetAnchor(m_Walk.Pivot);
        }
    }
}
