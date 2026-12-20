using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What a player may use with E from where they stand: the house's usable things about them, gathered anew only after
    /// a step (or when one came or went), and each frame the one of these in reach and under the crosshair. A house has
    /// hundreds of them; where each one's handle is was asked of the engine every frame, the far wing's drawers too.
    /// </summary>
    public sealed class HandsReach
    {
        /// <summary>How far the player goes on one gathering, metres.</summary>
        const float Step = 0.5f;
        /// <summary>How far beyond its own reach a thing is already kept in mind, metres: the step, and whatever moves by itself (the raccoon, the car).</summary>
        const float Margin = 2f;
        /// <summary>A gathering lasts this long at most, seconds (things that move by themselves).</summary>
        const float Kept = 0.2f;

        readonly PlayerController m_Player;
        readonly System.Func<Interactable, bool> m_Takes;
        readonly List<Interactable> m_About = new();
        Vector3 m_At;
        float m_Until = -1f;
        int m_Of = -1;

        internal HandsReach(PlayerController player)
        {
            m_Player = player;
            m_Takes = i => i.FromSeat == (m_Player.SeatIndex >= 0) && i.Usable(m_Player);
        }

        /// <summary>
        /// The one in reach of the player (same floor, nothing between the hands and it) and, with <paramref name="aim"/>,
        /// under the crosshair; nearest first; null if none.
        /// </summary>
        public Interactable Nearest(Vector3 hands, Aim? aim)
        {
            var at = m_Player.transform.position;
            if (m_Of != Interactable.Changes || Time.time >= m_Until || (at - m_At).sqrMagnitude >= Step * Step) Gather(at);
            return ReachSearch.Nearest(m_About, at, hands, float.PositiveInfinity, aim, m_Takes);
        }

        void Gather(Vector3 at)
        {
            (m_Of, m_At, m_Until) = (Interactable.Changes, at, Time.time + Kept);
            m_About.Clear();
            foreach (var thing in Interactable.All)
            {
                if (thing == null) continue;
                var to = thing.Point - at;
                if (Mathf.Abs(to.y - ReachSearch.Middle) > ReachSearch.Band + Margin) continue;
                to.y = 0f;
                float far = thing.Reach + Margin;
                if (to.sqrMagnitude <= far * far) m_About.Add(thing);
            }
        }
    }
}
