using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using System.Collections.Generic;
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
    public sealed class RobotTripodGait
    {
        readonly RobotController m_Robot;

        internal RobotTripodGait(RobotController owner)
        {
            m_Robot = owner;
        }

        internal TripodWalk Walk;

        /// <summary>Server, on spawn: the walk starts standing where the robot was put; the agent no longer moves the body.</summary>
        internal void BeginTripodServer()
        {
            if (m_Robot.Tripod == null) return;
            Walk = new TripodWalk(m_Robot.transform.position, m_Robot.transform.eulerAngles.y, m_Robot.Traits.Tripod.Spread);
            m_Robot.Agent.updatePosition = false;
            m_Robot.Agent.updateRotation = false;
            m_Robot.SetAnchor(Walk.Pivot);
        }

        /// <summary>Its centre can go straight from one point to another: both on the navmesh, nothing between.</summary>
        System.Func<Vector3, Vector3, bool> m_Clear;

        bool TripodClear(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(to, out var end, 0.25f, m_Robot.Agent.areaMask)) return false;
            if (!NavMesh.SamplePosition(from, out var start, 0.35f, m_Robot.Agent.areaMask)) return false;
            return !NavMesh.Raycast(start.position, end.position, out _, m_Robot.Agent.areaMask);
        }

        /// <summary>Server, every frame after the brain: one frame of the walk along the agent's way; the agent follows the body.</summary>
        internal void UpdateTripodServer(float dt)
        {
            if (Walk == null) return;
            var s = m_Robot.Traits.Tripod;
            bool standing = Walk.Phase == TripodPhase.Standing;
            bool way = !m_Robot.Agent.isStopped && m_Robot.Agent.hasPath; // (a new way being worked out: it goes on by the one it has)
            // a new step only for a way worth it; a step begun is finished while it may move
            bool wants = way && (!standing || m_Robot.Agent.remainingDistance > s.WorthAStep);
            var goal = way ? m_Robot.Agent.steeringTarget : m_Robot.transform.position;
            if (Walk.Tick(wants, goal, m_Robot.Agent.speed, dt, s, m_Clear ??= TripodClear)) // (the method as a delegate once, not every frame)
            {
                var at = Walk.Centre;
                if (NavMesh.SamplePosition(at, out var hit, 0.6f, m_Robot.Agent.areaMask)) at.y = hit.position.y;
                m_Robot.transform.position = at;
                m_Robot.Face(goal, dt * 0.6f);
            }
            m_Robot.Agent.nextPosition = m_Robot.transform.position;
            m_Robot.SetAnchor(Walk.Pivot);
        }
    }
}
