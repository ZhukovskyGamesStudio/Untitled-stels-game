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
    /// Carrying knocked-out players (server): a robot with <see cref="RobotTraits.CarriesPlayers"/> walks to a body, takes
    /// it by an ankle and drags it to its place (Player.DragRules) (<see cref="HaulRules.PlaceOf"/>). Hacked on the way, it lets the body go
    /// where it stands — the team's chance.
    /// </summary>
    public sealed class RobotCarrier
    {
        readonly RobotController m_Robot;

        internal RobotCarrier(RobotController owner)
        {
            m_Robot = owner;
        }

        internal HaulStep HaulState;

        internal PlayerController Hauled;

        float m_HaulUntil;

        readonly HaulProgress m_Progress = new();

        HaulStep m_ProgressOf; // the step its progress is measured for

        PlayerController m_GaveUpOn; // the body it last gave up on (its way was blocked), and when
        float m_GaveUpAt;

        /// <summary>Server: it gave up on this body a moment ago (<see cref="RobotTraits.HaulRetry"/>): not sent for it again yet.</summary>
        internal bool GaveUpOn(PlayerController body, float now) => body != null && body == m_GaveUpOn && now - m_GaveUpAt < m_Robot.Traits.HaulRetry;

        Vector3 m_HaulTo;

        /// <summary>Server: the body's place for this robot — a spot of the prison by the body's number, or where it stands.</summary>
        Vector3 HaulPlace(PlayerController body)
        {
            var layout = ActiveLevel.Layout;
            var place = HaulRules.PlaceOf(m_Robot.Kind);
            if (place == CaptiveKind.Lair) return m_Robot.Roles.HomeSpot; // a renegade's own corner: where it was put into the house
            // the nurse's patient goes to a bed of her bay (the nearest to where she was put), a free one while there is one
            if (place == CaptiveKind.Ward && layout != null && HaulRules.NearestBed(layout, m_Robot.Roles.HomeSpot, WardSleepers(body)) is Vector3 bed) return bed;
            if (layout == null || layout.PrisonSpots.Count == 0) return m_Robot.transform.position;
            return layout.PrisonSpots[(int)(body.ClientId % (ulong)layout.PrisonSpots.Count)];
        }

        /// <summary>Where the ward's sleepers lie now (<paramref name="but"/> aside): their beds are taken.</summary>
        static List<Vector3> WardSleepers(PlayerController but)
        {
            var lying = new List<Vector3>();
            foreach (var p in PlayerController.All)
                if (p != but && p.Captive == CaptiveKind.Ward) lying.Add(p.transform.position);
            return lying;
        }

        /// <summary>Server: it drags a body right now (the one it went for, held by it).</summary>
        internal bool HoldsBody => Hauled != null && Hauled.Captive == CaptiveKind.Carried && Hauled.CaptorId == m_Robot.NetId;

        /// <summary>Server: the body it has hold of — bending to take it, dragging it, laying it down (<see cref="RescueRules.Holds"/>) — or null.</summary>
        internal PlayerController Prey => RescueRules.Holds(HaulState, HoldsBody) ? Hauled : null;

        /// <summary>Server: the haul's part of a frame; true while it drives the body (the brain waits).</summary>
        internal bool UpdateHaulServer(float now, float dt)
        {
            if (HaulState == HaulStep.None) return false;
            var body = Hauled;
            bool there = body != null && body.IsSpawned;
            bool liftable = there && body.CanBeCarried;
            bool held = there && body.Captive == CaptiveKind.Carried && body.CaptorId == m_Robot.NetId;
            var goal = HaulState is HaulStep.Carry or HaulStep.Put ? m_HaulTo : there ? body.transform.position : m_Robot.transform.position;
            var flat = goal - m_Robot.transform.position;
            flat.y = 0f;
            bool near = flat.magnitude <= (HaulState == HaulStep.Carry ? HaulRules.PutReach : HaulRules.Reach) && Mathf.Abs(goal.y - m_Robot.Feet.y) < 1.6f;
            if (HaulState == HaulStep.Carry && m_Robot.Arrived && flat.magnitude < 3f) near = true; // (as close as the navmesh lets it)
            if (HaulState != m_ProgressOf)
            {
                m_ProgressOf = HaulState;
                m_Progress.Restart(now);
            }
            bool walking = HaulState is HaulStep.Fetch or HaulStep.Carry;
            bool stalled = walking && m_Progress.Stalled(WayLeft(flat.magnitude + Mathf.Abs(goal.y - m_Robot.Feet.y)), now, m_Robot.Traits.HaulGiveUp);
            var next = HaulRules.Next(HaulState, liftable, held, near, now >= m_HaulUntil, stalled);
            if (next != HaulState)
            {
                switch (next)
                {
                    case HaulStep.Lift:
                        m_Robot.Stop();
                        m_HaulUntil = now + m_Robot.Traits.LiftTime;
                        break;
                    case HaulStep.Carry:
                        if (!body.Captivity.PickUpServer(m_Robot)) { EndHaul(); return false; }
                        m_HaulTo = HaulPlace(body);
                        m_Robot.MoveTo(m_HaulTo, m_Robot.Traits.CarrySpeed);
                        break;
                    case HaulStep.Put:
                        m_Robot.Stop();
                        m_HaulUntil = now + m_Robot.Traits.LiftTime * 0.6f;
                        break;
                    case HaulStep.None:
                        if (HaulState == HaulStep.Put && held) body.Captivity.ImprisonServer(HaulRules.PlaceOf(m_Robot.Kind), m_HaulTo);
                        else if (HaulState == HaulStep.Carry && held) body.Captivity.DropServer(); // (stalled on the way: it lets go)
                        if (stalled) { m_GaveUpOn = body; m_GaveUpAt = now; }
                        EndHaul();
                        return false;
                }
                HaulState = next;
            }
            switch (HaulState)
            {
                case HaulStep.Fetch: m_Robot.MoveTo(body.transform.position, m_Robot.Traits.InvestigateSpeed); break;
                case HaulStep.Lift: m_Robot.Stop(); m_Robot.Face(body.transform.position, dt); break;
                case HaulStep.Carry: m_Robot.Move(m_Robot.Traits.CarrySpeed); break;
                case HaulStep.Put: m_Robot.Stop(); break;
            }
            return true;
        }

        /// <summary>
        /// How far it still has to go: along its path when the navmesh knows it (a way to the stairs or round a wing leads away
        /// from the goal first, and that is progress too), else <paramref name="straight"/>.
        /// </summary>
        float WayLeft(float straight)
        {
            var agent = m_Robot.Agent;
            if (agent == null || agent.pathPending || !agent.hasPath) return straight;
            float left = agent.remainingDistance;
            return float.IsInfinity(left) || float.IsNaN(left) ? straight : left;
        }

        void EndHaul()
        {
            if (Hauled != null && Hauled.Fetcher == m_Robot) Hauled.Fetcher = null;
            Hauled = null;
            m_ProgressOf = HaulStep.None;
            HaulState = HaulStep.None;
            m_Robot.PatrolToNextPoint();
        }

        /// <summary>Server: stopped (hacked): the body on its back falls where it stands.</summary>
        internal void DropHauledServer()
        {
            if (HaulState == HaulStep.None) return;
            if (HoldsBody) Hauled.Captivity.DropServer();
            if (Hauled != null && Hauled.Fetcher == m_Robot) Hauled.Fetcher = null;
            Hauled = null;
            m_ProgressOf = HaulStep.None;
            HaulState = HaulStep.None;
        }
    }
}
