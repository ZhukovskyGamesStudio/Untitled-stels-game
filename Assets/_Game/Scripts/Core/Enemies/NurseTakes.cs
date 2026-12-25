using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Which of her takes the nurse shows (pure, tested; the takes: Tools/Blender/nurses/acts.py, draws.py, blows.py): hauling a
    /// patient before all, then squaring up to a robot with her mallet, then after a player with her needle — with a start the
    /// moment she notices something as she stands —, then riding her rounds;
    /// waiting, she stands easy and now and then looks her needle over or puts a hand on her hip. Turning on a robot she first
    /// takes the mallet from her belt, done with robots she first puts it back: that hand is the one she hauls with
    /// (<see cref="MalletInHand"/>). One for each nurse, on every peer; times in seconds.
    /// </summary>
    public sealed class NurseTakes
    {
        /// <summary>She rides once she is faster than <see cref="StartsAt"/> and stands once she is slower than <see cref="StopsAt"/>, metres a second (between, a slow roll does not flicker between the two).</summary>
        public const float StartsAt = 0.45f, StopsAt = 0.25f;
        /// <summary>She stands easy this long, and up to so much longer, before she does something else…</summary>
        public const float IdleFor = 7f, IdleMore = 6f;
        /// <summary>…the look at her needle is a whole take, the hand on the hip one round of it (acts.py: 210 and 240 frames).</summary>
        public const float NeedleTime = 7f, HipTime = 8f;
        /// <summary>The start she gives at what she notices is a whole take too (acts.py: 24 frames).</summary>
        public const float NoticeTime = 0.8f;
        /// <summary>Taking the mallet from her belt, and from when on it is the one in her hand that shows (draws.py: until its TAKEN, 0.4, that one hangs just where the other does).</summary>
        public const float DrawTime = 1.3f, TakenAt = 0.35f;
        /// <summary>Putting it back: she lets go of it, and from when on it is the one on her belt that shows (draws.py: from its HOME, 0.76, the two hang in one place).</summary>
        public const float StowTime = 1.2f, LetGoAt = 0.6f, HomeAt = 0.85f;

        static readonly StaffBlow[] s_Needle = { StaffBlow.Jab, StaffBlow.Plunge, StaffBlow.Hook };
        static readonly StaffBlow[] s_Mallet = { StaffBlow.Smash, StaffBlow.Swing, StaffBlow.Scoop };

        readonly int m_Seed;
        int m_Rolls;
        bool m_Rides;
        float m_Waited, m_WaitFor, m_Noticed;
        RobotTake m_Waits;
        StaffBlow m_Last;
        /// <summary>What she is doing with the mallet, Draw or Stow, and for how long; null: neither.</summary>
        RobotTake? m_Handles;
        float m_Handled;
        bool m_Met;

        /// <summary>Her mallet is in her hand, not on her belt.</summary>
        public bool MalletInHand { get; private set; }

        public NurseTakes(int seed)
        {
            m_Seed = seed;
            StandEasy();
        }

        public RobotTake TakeOf(float dt, in RobotMotion motion)
        {
            m_Rides = motion.Speed > (m_Rides ? StopsAt : StartsAt);
            HandleMallet(dt, motion);
            var busy = m_Handles ?? Busy(motion);
            if (motion.State is RobotState.Patrol or RobotState.Investigate) m_Noticed = 0f;
            else if (motion.State == RobotState.Chase || m_Handles != null) m_Noticed = NoticeTime; // (she is after it already, or has her hand full: no start)
            if (busy == null) return Wait(dt);
            StandEasy(); // (back to waiting she begins with that)
            if (busy != RobotTake.Alert || m_Noticed >= NoticeTime) return busy.Value;
            m_Noticed += dt;
            return RobotTake.Notice;
        }

        /// <summary>
        /// The mallet goes where it belongs, from the belt into her hand and back, by a take each. Switched off, she keeps it
        /// where it is; a body to drag finds her hand free, whatever she was at; a peer that finds her fighting (it came later)
        /// finds it in her hand.
        /// </summary>
        void HandleMallet(float dt, in RobotMotion motion)
        {
            if (!m_Met) MalletInHand = motion.Armed;
            m_Met = true;
            if (motion.Off || motion.Drags)
            {
                if (motion.Drags || m_Handles == RobotTake.Stow && m_Handled >= LetGoAt) MalletInHand = false;
                m_Handles = null;
                return;
            }
            m_Handled += dt;
            switch (m_Handles)
            {
                case RobotTake.Draw:
                    if (m_Handled >= TakenAt) MalletInHand = true; // (off the belt: seen through, whatever comes)
                    if (m_Handled >= DrawTime || !MalletInHand && !motion.Armed) m_Handles = null;
                    break;
                case RobotTake.Stow:
                    if (m_Handled >= HomeAt) MalletInHand = false;
                    if (m_Handled >= StowTime || motion.Armed && (m_Handled < LetGoAt || !MalletInHand)) m_Handles = null; // (another robot: she still has hold of it, or draws it anew)
                    break;
            }
            if (m_Handles != null || motion.Armed == MalletInHand) return;
            m_Handles = motion.Armed ? RobotTake.Draw : RobotTake.Stow;
            m_Handled = dt;
        }

        /// <summary>What she is busy with; null: she stands and waits.</summary>
        RobotTake? Busy(in RobotMotion motion) =>
            motion.Off ? RobotTake.Off
            : motion.Drags ? RobotTake.Drag
            : motion.Armed ? m_Rides ? RobotTake.Rush : RobotTake.Fight
            : motion.State is RobotState.Chase or RobotState.Alerted ? m_Rides ? RobotTake.Chase : RobotTake.Alert
            : m_Rides ? RobotTake.Ride
            : motion.State == RobotState.Suspicious ? RobotTake.Alert
            : null;

        RobotTake Wait(float dt)
        {
            m_Waited += dt;
            if (m_Waited < m_WaitFor) return m_Waits;
            if (m_Waits != RobotTake.Idle) StandEasy();
            else
            {
                m_Waits = Roll(2) == 0 ? RobotTake.Needle : RobotTake.Hip;
                m_WaitFor = m_Waits == RobotTake.Needle ? NeedleTime : HipTime;
                m_Waited = 0f;
            }
            return m_Waits;
        }

        void StandEasy()
        {
            if (m_Waits == RobotTake.Idle && m_WaitFor > 0f && m_Waited <= 0f) return; // (she has not waited yet: nothing to roll anew)
            m_Waits = RobotTake.Idle;
            m_WaitFor = IdleFor + IdleMore * Roll(5) / 4f;
            m_Waited = 0f;
        }

        /// <summary>A blow with the needle is not seen through once she is after a robot: she needs the time to draw her mallet.</summary>
        public static bool Drops(StaffBlow blow, bool armed) => armed && System.Array.IndexOf(s_Needle, blow) >= 0;

        /// <summary>The blow she shows now, at a robot (the mallet, in her hand by now) or a player (the needle): any of the three but the last.</summary>
        public StaffBlow Blow(bool atRobot)
        {
            MalletInHand = atRobot;
            m_Handles = null;
            var blows = atRobot ? s_Mallet : s_Needle;
            int last = System.Array.IndexOf(blows, m_Last);
            int n = Roll(last < 0 ? blows.Length : blows.Length - 1);
            return m_Last = blows[last >= 0 && n >= last ? n + 1 : n];
        }

        int Roll(int sides) => (int)((uint)LevelRandom.Mix(m_Seed, Salt.NurseTakes, ++m_Rolls) % (uint)sides);
    }
}
