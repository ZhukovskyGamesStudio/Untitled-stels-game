namespace Stealth.Level
{
    /// <summary>
    /// How much work a frame gives the graphics card when a long job goes on under the game (pure, unit tested): more
    /// while the frames stay short, less once they get long. A number fixed for every card was either a freeze on a slow
    /// one or, as it was, most of the drive spent waiting on a fast one (a big house's lamps took 36 s, 2026-12-31).
    /// </summary>
    public sealed class CardShare
    {
        /// <summary>A frame this short of the wanted one takes more work; how much more; the most that one long frame takes away.</summary>
        public const double Room = 0.85, Growth = 1.25, Cut = 0.5;
        /// <summary>
        /// Near the share that made the last long frame (from this part of it on) it grows by this only: with VSync a frame
        /// is short until the share is too much, and then it is twice as long at once.
        /// </summary>
        public const double Near = 0.7, Slow = 1.02;
        /// <summary>Frames after a long one that tell nothing: the card had their work already.</summary>
        public const int Queued = 2;

        readonly long m_Least, m_First, m_Most;
        long m_TooMuch;
        int m_Deaf;

        /// <summary>This frame's work, in the job's own units.</summary>
        public long Now { get; private set; }

        public CardShare(long least, long first, long most)
        {
            m_Least = least;
            m_First = first;
            m_Most = most;
            Restart();
        }

        /// <summary>The job begins: from the first share, nothing known of the card.</summary>
        public void Restart()
        {
            Now = m_First;
            m_TooMuch = long.MaxValue;
            m_Deaf = 0;
        }

        /// <summary>
        /// A frame of the job took <paramref name="ms"/>, where <paramref name="wanted"/> is as long as one may be. The card
        /// shows what it was given a frame or two later.
        /// </summary>
        public void Took(double ms, double wanted)
        {
            if (m_Deaf > 0)
            {
                m_Deaf--;
                return;
            }
            if (ms > wanted)
            {
                m_TooMuch = Now;
                m_Deaf = Queued;
                Now = (long)(Now * System.Math.Max(Cut, wanted / ms));
            }
            else if (ms < wanted * Room)
            {
                if (Now >= m_TooMuch) m_TooMuch = long.MaxValue; // (it was something else that made that frame long)
                Now = (long)(Now * (Now < m_TooMuch * Near ? Growth : Slow));
            }
            Now = System.Math.Min(m_Most, System.Math.Max(m_Least, Now));
        }
    }
}
