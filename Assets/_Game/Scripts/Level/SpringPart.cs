using System;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A part a hand moves and that comes back by itself: a door's lever, a key's cap. Whoever's hand is on it says how far
    /// it is moved every frame (<see cref="Hold"/>); nobody's hand on it, it springs back (<see cref="HandWorkRules.SpringTime"/>,
    /// or its own time: a desk's chair rolls back, <see cref="DeskChair"/>).
    /// The owner calls <see cref="Stop"/> in its OnDisable.
    /// </summary>
    public sealed class SpringPart
    {
        readonly Action<float> m_Show;
        readonly WhileMoving m_Moves;
        readonly float m_BackIn;
        float m_Now;
        int m_HeldAt = -1;

        /// <param name="show">Shows the part moved 0…1 of its way.</param>
        /// <param name="backIn">Let go all the way out, it is back in this long, seconds.</param>
        public SpringPart(MonoBehaviour owner, Action<float> show, float backIn = HandWorkRules.SpringTime)
        {
            m_Show = show;
            m_BackIn = backIn;
            m_Moves = new WhileMoving(owner, Back);
        }

        /// <summary>A hand on it this frame: moved this far.</summary>
        public void Hold(float amount)
        {
            m_HeldAt = Time.frameCount;
            Set(amount);
            if (m_Now > 0f) m_Moves.Wake();
        }

        /// <summary>One frame of it: held a moment ago it stays, let go it comes back; false — it is back.</summary>
        bool Back()
        {
            if (Time.frameCount - m_HeldAt > 1) Set(Mathf.MoveTowards(m_Now, 0f, Time.deltaTime / m_BackIn));
            return m_Now > 0f;
        }

        void Set(float amount)
        {
            if (amount == m_Now) return;
            m_Now = amount;
            m_Show(amount);
        }

        /// <summary>Its owner is switched off: back at once.</summary>
        public void Stop()
        {
            m_Moves.Stop();
            Set(0f);
        }
    }
}
