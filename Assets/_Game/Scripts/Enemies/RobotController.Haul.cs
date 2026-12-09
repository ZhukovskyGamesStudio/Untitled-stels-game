using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Carrying knocked-out players (server): a robot with <see cref="RobotTraits.CarriesPlayers"/> walks to a body, takes
    /// it by an ankle and drags it to its place (Player.DragRules) (<see cref="HaulRules.PlaceOf"/>). Hacked on the way, it lets the body go
    /// where it stands — the team's chance.
    /// </summary>
    public partial class RobotController
    {
        HaulStep m_Haul;
        PlayerController m_Hauled;
        float m_HaulUntil;
        Vector3 m_HaulTo;

        /// <summary>Busy with a body: walking to it, lifting, carrying, putting down.</summary>
        public bool Hauling => m_Haul != HaulStep.None;
        public HaulStep HaulStep => m_Haul;

        /// <summary>Server: go and take this body away. False if it cannot (hacked, busy, not a carrier, the body is not free).</summary>
        public bool FetchServer(PlayerController body)
        {
            if (!IsServer || IsHacked || Hauling || !Traits.CarriesPlayers || body == null || !body.CanBeCarried) return false;
            if (body.Fetcher != null && body.Fetcher != this && body.Fetcher.Hauling) return false;
            m_Hauled = body;
            body.Fetcher = this;
            m_Haul = HaulStep.Fetch;
            MoveTo(body.transform.position, Traits.InvestigateSpeed);
            return true;
        }

        /// <summary>Server: the body's place for this robot — a spot of the prison by the body's number, or where it stands.</summary>
        Vector3 HaulPlace(PlayerController body)
        {
            var layout = ActiveLevel.Layout;
            var place = HaulRules.PlaceOf(Kind);
            if (place == CaptiveKind.Lair) return m_Home; // a renegade's own corner: where it was put into the house
            if (place == CaptiveKind.Ward && layout != null && HaulRules.NearestBed(layout, transform.position) is Vector3 bed) return bed;
            if (layout == null || layout.PrisonSpots.Count == 0) return transform.position;
            return layout.PrisonSpots[(int)(body.ClientId % (ulong)layout.PrisonSpots.Count)];
        }

        /// <summary>Server: the haul's part of a frame; true while it drives the body (the brain waits).</summary>
        bool UpdateHaulServer(float now, float dt)
        {
            if (m_Haul == HaulStep.None) return false;
            var body = m_Hauled;
            bool there = body != null && body.IsSpawned;
            bool liftable = there && body.CanBeCarried;
            bool held = there && body.Captive == CaptiveKind.Carried && body.CaptorId == NetId;
            var goal = m_Haul is HaulStep.Carry or HaulStep.Put ? m_HaulTo : there ? body.transform.position : transform.position;
            var flat = goal - transform.position;
            flat.y = 0f;
            bool near = flat.magnitude <= (m_Haul == HaulStep.Carry ? HaulRules.PutReach : HaulRules.Reach) && Mathf.Abs(goal.y - Feet.y) < 1.6f;
            if (m_Haul == HaulStep.Carry && Arrived && flat.magnitude < 3f) near = true; // (as close as the navmesh lets it)
            var next = HaulRules.Next(m_Haul, liftable, held, near, now >= m_HaulUntil);
            if (next != m_Haul)
            {
                switch (next)
                {
                    case HaulStep.Lift:
                        Stop();
                        m_HaulUntil = now + Traits.LiftTime;
                        break;
                    case HaulStep.Carry:
                        if (!body.PickUpServer(this)) { EndHaul(); return false; }
                        m_HaulTo = HaulPlace(body);
                        MoveTo(m_HaulTo, Traits.CarrySpeed);
                        break;
                    case HaulStep.Put:
                        Stop();
                        m_HaulUntil = now + Traits.LiftTime * 0.6f;
                        break;
                    case HaulStep.None:
                        if (m_Haul == HaulStep.Put && held) body.ImprisonServer(HaulRules.PlaceOf(Kind), m_HaulTo);
                        EndHaul();
                        return false;
                }
                m_Haul = next;
            }
            switch (m_Haul)
            {
                case HaulStep.Fetch: MoveTo(body.transform.position, Traits.InvestigateSpeed); break;
                case HaulStep.Lift: Stop(); Face(body.transform.position, dt); break;
                case HaulStep.Carry: Move(Traits.CarrySpeed); break;
                case HaulStep.Put: Stop(); break;
            }
            return true;
        }

        void EndHaul()
        {
            if (m_Hauled != null && m_Hauled.Fetcher == this) m_Hauled.Fetcher = null;
            m_Hauled = null;
            m_Haul = HaulStep.None;
            PatrolToNextPoint();
        }

        /// <summary>Server: stopped (hacked): the body on its back falls where it stands.</summary>
        void DropHauledServer()
        {
            if (m_Haul == HaulStep.None) return;
            if (m_Hauled != null && m_Hauled.Captive == CaptiveKind.Carried && m_Hauled.CaptorId == NetId) m_Hauled.DropServer();
            if (m_Hauled != null && m_Hauled.Fetcher == this) m_Hauled.Fetcher = null;
            m_Hauled = null;
            m_Haul = HaulStep.None;
        }
    }
}
