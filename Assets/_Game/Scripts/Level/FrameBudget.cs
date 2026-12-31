using System.Diagnostics;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How much of a frame a piece-by-piece job (a house going up or coming down on the drive, the style put on it) may
    /// take before it waits for the next frame: steps ask <see cref="Over"/> and yield when it is true. Outside play mode
    /// (tests, the editor) the steps run through in one go anyway.
    /// </summary>
    public static class FrameBudget
    {
        /// <summary>Milliseconds of a frame such work may take: with the game going on around it (the drive), and behind the loading screen.</summary>
        const double Playing = 6.0, Behind = 40.0;

        /// <summary>The loading screen covers it: bigger pieces, the screen only has to keep moving (GameMoves sets it every frame).</summary>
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

        static readonly Stopwatch s_Watch = Stopwatch.StartNew();
        static int s_Frame = -1;

        /// <summary>This frame's share is used up (the clock starts at the first question of a frame).</summary>
        public static bool Over
        {
            get
            {
                int frame = Time.frameCount;
                if (frame != s_Frame)
                {
                    s_Frame = frame;
                    s_Watch.Restart();
                    return false;
                }
                return s_Watch.Elapsed.TotalMilliseconds > (Covered ? Behind : Playing);
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Step = default;
            s_Since = 0f;
            Covered = false;
            s_Frame = -1;
        }
    }
}
