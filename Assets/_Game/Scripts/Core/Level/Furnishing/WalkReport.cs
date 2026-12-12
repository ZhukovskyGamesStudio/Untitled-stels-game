using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What the last walkability check took out (for tests, logs and the space audit), per thread.
    /// </summary>
    public static class WalkReport
    {
        /// <summary>
        /// The safety net under all the rules above: a walker 0.8 m wide (a robot) must get from the hatch to the middle of
        /// every room. Checked on a 0.25 m grid of each floor: the rooms' floors minus a band along the solid walls and
        /// around the furniture, linked through doorways and open passages and between floors by the stairs. Where rooms
        /// stay out of reach, the furniture groups that wall them off go (with their loot), until everything is reachable.
        /// </summary>
        /// <summary>Furniture groups the last walkability check took out (for tests and logs).</summary>
        /// (Per thread: the next house is generated in the background during the drive while the main thread may generate a preview.)
        public static int LastRemoved { get => s_LastRemoved; internal set => s_LastRemoved = value; }

        public static int LastDroppedItems { get => s_LastDropped; internal set => s_LastDropped = value; }

        public static List<string> LastNotes => s_LastNotes ??= new List<string>();

        /// <summary>The pieces the last walkability check took out (for the space audit and tests).</summary>
        public static List<(PropKind kind, Vector3 pos)> LastCut => s_LastCut ??= new List<(PropKind, Vector3)>();

        [System.ThreadStatic]
        static int s_LastRemoved, s_LastDropped;

        [System.ThreadStatic]
        static List<string> s_LastNotes;

        [System.ThreadStatic]
        static List<(PropKind, Vector3)> s_LastCut;
    }
}
