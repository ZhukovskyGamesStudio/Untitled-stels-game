using System;
using Stealth.Enemies;

namespace Stealth.Audio
{
    /// <summary>
    /// A line of a robot that has lines of its own (a <c>RobotLineSet</c>: the renegade nurse) instead of the guards'
    /// «Intruder detected»: she notices a patient, goes after one, loses one, puts one down, drags one away, lays one in
    /// a bed, turns on a servant robot, and murmurs on her rounds.
    /// </summary>
    public enum RobotLine : byte { None, Spotted, Chase, Lost, Downed, Dragging, Bedded, Foe, Rounds }

    /// <summary>What a talking robot is doing as every peer sees it (its replicated state, the body it drags, its quarrel).</summary>
    public struct RobotDoing
    {
        public RobotState State;
        /// <summary>It is after a servant robot (<c>RobotController.ArmedShown</c>).</summary>
        public bool Armed;
        /// <summary>A knocked-out player is in its hand.</summary>
        public bool Dragging;
        public bool Hacked;
    }

    /// <summary>When a robot with lines of its own speaks, and which take (pure; the sound director plays it).</summary>
    public static class RobotLineRules
    {
        public const int LineCount = 9;

        /// <summary>
        /// The line a change of what it does calls for: taking a body up and putting it down come first (and while it
        /// drags one it says nothing else), then the start of a quarrel with a servant (the patient talk is not for
        /// robots: nothing else while that lasts), then the guards' moments (<see cref="AudioRules.Voice(RobotState, RobotState)"/>)
        /// in her words. A hacked robot is silent.
        /// </summary>
        public static RobotLine Line(RobotDoing was, RobotDoing now)
        {
            if (now.Hacked) return RobotLine.None;
            if (now.Dragging != was.Dragging) return now.Dragging ? RobotLine.Dragging : RobotLine.Bedded;
            if (now.Dragging) return RobotLine.None;
            if (now.Armed && !was.Armed) return RobotLine.Foe;
            if (now.Armed || was.Armed) return RobotLine.None;
            return AudioRules.Voice(was.State, now.State) switch
            {
                RobotVoice.Spotted => RobotLine.Spotted,
                RobotVoice.Chase => RobotLine.Chase,
                RobotVoice.Lost => RobotLine.Lost,
                RobotVoice.Eliminated => RobotLine.Downed,
                _ => RobotLine.None,
            };
        }

        /// <summary>
        /// The line it says again now and then while it keeps doing what it does (none: it stays quiet between its moments):
        /// a murmur on a quiet round, a taunt while it chases a patient, a threat while it fights a servant robot (the user,
        /// 2026-12-15: «while she is chasing or fighting she says some lines from time to time»). Nothing while it drags
        /// a body or is hacked.
        /// </summary>
        public static RobotLine Aside(RobotDoing now)
        {
            if (now.Hacked || now.Dragging) return RobotLine.None;
            if (now.Armed) return RobotLine.Foe;
            return now.State switch
            {
                RobotState.Patrol => RobotLine.Rounds,
                RobotState.Chase => RobotLine.Chase,
                _ => RobotLine.None,
            };
        }

        /// <summary>An aside of the heat of a chase or a fight comes more often than a murmur on a quiet round.</summary>
        public static bool Heated(RobotLine aside) => aside is RobotLine.Chase or RobotLine.Foe;

        /// <summary>
        /// Which of <paramref name="count"/> takes to play for a roll in [0, 1): never the <paramref name="last"/> one again
        /// when there is another (-1: no last). -1 when there are none.
        /// </summary>
        public static int Pick(int count, int last, float roll)
        {
            if (count <= 0) return -1;
            bool skip = last >= 0 && last < count && count > 1;
            int n = skip ? count - 1 : count;
            int k = Math.Min(n - 1, Math.Max(0, (int)(roll * n)));
            return skip && k >= last ? k + 1 : k;
        }
    }
}
