using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>How much a line matters to the player who hears it: a murmur or taunt; what became of something; «it has seen you».</summary>
    public enum LineWeight : byte { Aside, News, Warning }

    /// <summary>
    /// Who may speak now, as this peer's player hears it (pure, unit tested): robots that spot someone together said their
    /// lines all at once, and none could be made out (play of 2026-12-15). One line at a time; a second only over it when it is
    /// clearly louder (the robot beside you over one far off) or matters more (a warning over a report, either over a murmur);
    /// and nobody repeats the phrase another said a moment ago. A line too quiet to hear takes no turn.
    /// </summary>
    public sealed class VoiceTurns
    {
        /// <summary>Quieter than this nobody hears it: it neither waits nor makes others wait.</summary>
        public const float Audible = 0.03f;
        /// <summary>Never more than this many at once, however loud.</summary>
        public const int Most = 2;

        struct Turn { public object Speaker, Phrase; public float At, Until, Loudness; public LineWeight Weight; }

        readonly List<Turn> m_Turns = new();
        readonly float m_RepeatGap, m_Louder;

        /// <param name="repeatGap">Seconds in which the same phrase is not said again by another.</param>
        /// <param name="louder">How many times louder a line must be to go over one being said.</param>
        public VoiceTurns(float repeatGap, float louder) => (m_RepeatGap, m_Louder) = (repeatGap, louder);

        /// <summary>A line this loud at the listener's ears may begin now.</summary>
        public bool MayStart(float now, object speaker, object phrase, float loudness, LineWeight weight)
        {
            if (loudness < Audible) return true;
            int talking = 0;
            foreach (var t in m_Turns)
            {
                if (ReferenceEquals(t.Speaker, speaker)) continue; // (its own lines follow each other by themselves)
                bool louder = loudness >= t.Loudness * m_Louder;
                if (now < t.Until)
                {
                    if (!louder && weight <= t.Weight) return false;
                    talking++;
                }
                if (!louder && ReferenceEquals(t.Phrase, phrase) && now < t.At + m_RepeatGap) return false;
            }
            return talking < Most;
        }

        /// <summary>A line began: it has the turn for its length.</summary>
        public void Start(float now, object speaker, object phrase, float length, float loudness, LineWeight weight)
        {
            for (int i = m_Turns.Count - 1; i >= 0; i--)
                if (now >= m_Turns[i].Until && now >= m_Turns[i].At + m_RepeatGap) m_Turns.RemoveAt(i);
            if (loudness < Audible) return;
            m_Turns.Add(new Turn { Speaker = speaker, Phrase = phrase, At = now, Until = now + length, Loudness = loudness, Weight = weight });
        }

        /// <summary>Its line was cut short (hacked, or it says another): the turn is free.</summary>
        public void Stop(float now, object speaker)
        {
            for (int i = 0; i < m_Turns.Count; i++)
            {
                var t = m_Turns[i];
                if (!ReferenceEquals(t.Speaker, speaker) || t.Until <= now) continue;
                t.Until = now;
                m_Turns[i] = t;
            }
        }

        /// <summary>How loud the loudest line being said now is (0: nobody speaks).</summary>
        public float Loudest(float now)
        {
            float loudest = 0f;
            foreach (var t in m_Turns) if (now < t.Until) loudest = Mathf.Max(loudest, t.Loudness);
            return loudest;
        }

        public void Clear() => m_Turns.Clear();
    }
}
