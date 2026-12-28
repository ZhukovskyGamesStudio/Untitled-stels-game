using Stealth.Game;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The player in the chair at a console's keyboard. The owner's body is taken over to the chair as it sits down at the
    /// terminal, rolls up to the keys with it, and goes the same way back when it leaves the terminal
    /// (<see cref="DeskWay"/>; its own keys take over as soon as it is clear of the chair); knocked out or caught there, it
    /// is back at once. Every peer sees it sit by its pose (<see cref="BodyPose.Sit"/>) and the chair go with it
    /// (<see cref="DeskChair"/>). A console without a chair, or with somebody at its keys, is typed at standing.
    /// </summary>
    public sealed class PlayerDeskSeat
    {
        readonly PlayerController m_Player;

        public PlayerDeskSeat(PlayerController player) => m_Player = player;

        SecurityTerminal m_At;           // the terminal the chair was looked for at (once each time one works at it)
        DeskChair m_Chair;               // the one it goes to, sits on or gets up from; none: nothing of this
        DeskWay m_Way;
        Vector3 m_Stood, m_Put;          // where it stood before; where it was put last
        float m_Time, m_Pace;            // along the way, seconds; how fast that runs
        bool m_GivesWay;                 // somebody else has the chair: up again

        /// <summary>Owner: the chair has the body — it neither walks nor falls.</summary>
        internal bool Holds { get; private set; }

        /// <summary>Owner: down on the seat (on the way to it and up from it the body stands).</summary>
        internal bool Sits { get; private set; }

        /// <summary>Owner, before the motor: down on the chair and up from it. <paramref name="walks"/>: the player's own keys ask to go somewhere.</summary>
        internal void UpdateOwner(bool walks, float dt)
        {
            var terminal = m_Player.UsingTerminal;
            bool free = m_Player.Free && m_Player.SeatIndex < 0;
            if (terminal == null) m_At = null;
            if (!Holds && (terminal == null || terminal == m_At || !free || !SitsDown(terminal))) return;
            // (put somewhere else meanwhile — carried off, brought back, another house: the chair is behind)
            if ((m_Player.transform.position - m_Put).sqrMagnitude > Elsewhere * Elsewhere || m_Chair == null) { Leave(); return; }
            if (!free) { Put(m_Stood); Leave(); m_At = null; return; } // (free again and still at the terminal: down on it anew)
            m_GivesWay |= OutOfTurn();
            bool back = m_GivesWay || terminal == null || terminal != m_At;
            m_Time = DeskSeatRules.Along(m_Time, ref m_Pace, back, m_Way.Whole, dt);
            Sits = m_Way.Sits(m_Time, back);
            Put(m_Way.At(m_Time));
            if (!back) m_Player.transform.rotation = Quaternion.RotateTowards(m_Player.transform.rotation, m_Chair.Facing, TurnSpeed * dt);
            else if (m_Time <= 0f || (walks && !Sits && StandsClear())) Leave();
        }

        /// <summary>At a terminal: over to its chair, if it has a free one. In the air, or on something, one comes down first, and whoever gets up from it is let go (asked again until then).</summary>
        bool SitsDown(SecurityTerminal terminal)
        {
            m_Chair = terminal.HasKeys ? DeskChair.Of(terminal.Index) : null;
            if (m_Chair == null || Taken(terminal.Index)) { m_Chair = null; m_At = terminal; return false; }
            var from = m_Player.transform.position;
            if (!m_Player.Motor.Grounded || Mathf.Abs(from.y - m_Chair.Seat.y) > DeskSeatRules.SameFloor || SatOn(m_Chair)) { m_Chair = null; return false; }
            m_At = terminal;
            m_Stood = m_Put = from;
            var seat = OnFloor(m_Chair.Seat);
            var facing = m_Chair.Facing * Vector3.forward;
            float side = DeskSeatRules.SideOf(from, seat, facing);
            if (Blocked(DeskSeatRules.Beside(seat, facing, side)) && !Blocked(DeskSeatRules.Beside(seat, facing, -side))) side = -side;
            m_Way = new DeskWay(from, seat, facing, OnFloor(m_Chair.SeatUp), side);
            m_Time = m_Pace = 0f;
            m_GivesWay = false;
            Holds = true;
            return true;
        }

        void Leave()
        {
            Holds = Sits = false;
            m_Chair = null;
        }

        /// <summary>The body's place on a seat: over the floor by its skin, as a standing one's.</summary>
        Vector3 OnFloor(Vector3 seat) => seat + Vector3.up * m_Player.Controller.skinWidth;

        /// <summary>The body put there past the furniture (the chair and the desk are in its way: a walk would stop at them).</summary>
        void Put(Vector3 at)
        {
            m_Put = at;
            if ((m_Player.transform.position - at).sqrMagnitude < 1e-8f) return;
            bool on = m_Player.Controller.enabled;
            m_Player.Controller.enabled = false;
            m_Player.transform.position = at;
            m_Player.Controller.enabled = on;
        }

        const int Things = LevelMetrics.BodyMask & ~LevelMetrics.MovingMask;

        /// <summary>Something stands there at the body's middle.</summary>
        static bool Blocked(Vector3 floor) => Physics.CheckSphere(floor + Vector3.up * 0.9f, PlayerController.BodyRadius * 0.8f, Things, QueryTriggerInteraction.Ignore);

        /// <summary>The body on its way up from the chair stands free: nothing of the furniture in it.</summary>
        bool StandsClear()
        {
            var at = m_Player.transform.position;
            float r = PlayerController.BodyRadius;
            return !Physics.CheckCapsule(at + Vector3.up * (r + 0.1f), at + Vector3.up * (PlayerController.StandHeight - r), r, Things, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Somebody else is at that console's keys (or on the way to its chair: their hands are said to be on them from the first).</summary>
        bool Taken(int console)
        {
            foreach (var p in PlayerController.All)
                if (p != m_Player && p.HandWork.KeysAt == console) return true;
            return false;
        }

        /// <summary>Somebody is still on it, their hands off the keys already: getting up.</summary>
        bool SatOn(DeskChair chair)
        {
            foreach (var p in PlayerController.All)
                if (p != m_Player && p.DeskSeat.m_Under == chair) return true;
            return false;
        }

        /// <summary>Two sat down on one chair before they heard of each other: the one who joined later gets up.</summary>
        bool OutOfTurn()
        {
            if (m_At == null) return false;
            foreach (var p in PlayerController.All)
                if (p != m_Player && p.Pose == BodyPose.Sit && p.HandWork.KeysAt == m_At.Index && p.ClientId < m_Player.ClientId) return true;
            return false;
        }

        /// <summary>Every peer: the top of the seat this one sits on, over the floor, metres.</summary>
        internal float SeatTop { get; private set; } = 0.5f;

        DeskChair m_Under;               // every peer: the chair this one sits on

        /// <summary>Every peer, each frame: the chair goes with who sits on it (their hands say at which console; they are off the keys as they get up).</summary>
        internal void Show()
        {
            if (m_Player.Pose != BodyPose.Sit || m_Player.Downed) { m_Under = null; return; }
            if (m_Player.HandWork.KeysAt >= 0) m_Under = DeskChair.Of(m_Player.HandWork.KeysAt);
            if (m_Under == null) return;
            SeatTop = m_Under.SeatTop;
            m_Under.Carry(m_Player.transform.position);
        }

        /// <summary>A body moved this far by something else is off the chair, metres; how fast one turns to the desk, degrees a second.</summary>
        const float Elsewhere = 0.5f, TurnSpeed = 420f;
    }
}
