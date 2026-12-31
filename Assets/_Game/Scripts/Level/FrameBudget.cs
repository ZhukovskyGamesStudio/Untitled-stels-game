using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The share of a frame the piece-by-piece jobs get (a house going up or coming down on the drive, the style put on it,
    /// its light read): a fixed number of milliseconds, all such jobs of a frame together. A job is steps
    /// (<see cref="IEnumerator"/>) run by <see cref="Run"/>, as many a frame as fit: small pieces fill the frame's share, and
    /// a step asks <see cref="Over"/> between its own pieces and yields when it is true. A step that waits for something
    /// (a load, a worker thread, destroyed things to be gone) says <see cref="EndFrame"/> before it yields. Run through in
    /// one go without <see cref="Run"/> (a house built at once, the tests), a job never sees the budget spent.
    /// </summary>
    public static class FrameBudget
    {
        /// <summary>Milliseconds of a frame such work may take: with the game going on around it (the drive), and behind the loading screen.</summary>
        internal const double Playing = 6.0, Behind = 40.0;

        /// <summary>The loading screen covers it: bigger pieces, the screen only has to keep moving (GameManager sets it every frame).</summary>
        public static bool Covered { get; set; }

        /// <summary>What the stepped work is doing now (the loading bar, a development build's log of slow steps).</summary>
        public static Game.HouseStep Step { get; private set; }

        static float s_Since;

        /// <summary>The stepped work comes to its next step.</summary>
        public static void Begin(Game.HouseStep step)
        {
            Step = step;
            s_Since = Time.realtimeSinceStartup;
        }

        /// <summary>Seconds in this step.</summary>
        public static float Seconds => Time.realtimeSinceStartup - s_Since;

        static readonly Stopwatch s_Watch = new();
        static int s_Frame = -1;
        static double s_Used; // ms the jobs before this one took this frame
        static bool s_Running, s_Ended;

        /// <summary>
        /// This frame's piece of a job: at least one step, then more while the frame's share lasts. False once the job is over.
        /// </summary>
        public static bool Run(IEnumerator steps)
        {
            if (s_Running) return steps.MoveNext(); // (a job inside a job: the outer one's clock)
            int frame = Time.frameCount;
            if (frame != s_Frame)
            {
                s_Frame = frame;
                s_Used = 0.0;
            }
            s_Running = true;
            s_Ended = false;
            s_Watch.Restart();
            try
            {
                do
                    if (!steps.MoveNext()) return false;
                while (!Over);
                return true;
            }
            finally
            {
                s_Used += s_Watch.Elapsed.TotalMilliseconds;
                s_Running = false;
            }
        }

        /// <summary>A job of <see cref="Run"/> is at its steps now: what it does may be spread over frames.</summary>
        public static bool Running => s_Running;

        /// <summary>The running job does nothing more this frame: it waits for something the next frames bring.</summary>
        public static void EndFrame() => s_Ended = true;

        /// <summary>
        /// Waits for work on a worker thread: a frame at a time in a job of <see cref="Run"/>, else at once (a house built in
        /// one go). What went wrong there is thrown here.
        /// </summary>
        public static IEnumerable<bool> Await(Task work)
        {
            while (s_Running && !work.IsCompleted)
            {
                EndFrame();
                yield return true;
            }
            work.GetAwaiter().GetResult();
        }

        /// <summary>This frame's share is used up (never outside <see cref="Run"/>).</summary>
        public static bool Over => s_Running && (s_Ended || s_Used + s_Watch.Elapsed.TotalMilliseconds > (Covered ? Behind : Playing));

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            Step = default;
            s_Since = 0f;
            Covered = false;
            s_Frame = -1;
            s_Used = 0.0;
            s_Running = s_Ended = false;
        }
    }
}
