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

        /// <summary>
        /// On: every anchor that stood nowhere leaves a line in <see cref="Refused"/> — the room, the options asked, and how
        /// many of the spots tried each check refused (the room audit's "why has this room no couch"). Off in the game.
        /// </summary>
        public static bool TraceRefusals { get => s_Trace; set => s_Trace = value; }

        /// <summary>The anchors that stood nowhere since the list was last cleared (filled only under <see cref="TraceRefusals"/>).</summary>
        public static List<string> Refused => s_Refused ??= new List<string>();

        /// <summary>A placement check's "no" with its reason: counted while an anchor is traced, always false.</summary>
        internal static bool No(string why)
        {
            if (!s_Trace) return false;
            s_Why ??= new Dictionary<string, int>();
            s_Why[why] = (s_Why.TryGetValue(why, out int n) ? n : 0) + 1;
            return false;
        }

        /// <summary>An anchor starts its tries: the reasons are counted from here.</summary>
        internal static void BeginAnchor() { if (s_Trace) s_Why?.Clear(); }

        /// <summary>The anchor stood nowhere: its line, the commonest reason first.</summary>
        internal static void RefuseAnchor(string what)
        {
            if (!s_Trace) return;
            var parts = new List<string>();
            if (s_Why != null) { var by = new List<KeyValuePair<string, int>>(s_Why); by.Sort((x, y) => y.Value.CompareTo(x.Value)); foreach (var kv in by) parts.Add($"{kv.Key} {kv.Value}"); }
            Refused.Add($"{what}: {(parts.Count > 0 ? string.Join(", ", parts) : "no spot tried")}");
        }

        [System.ThreadStatic]
        static bool s_Trace;

        [System.ThreadStatic]
        static List<string> s_Refused;

        [System.ThreadStatic]
        static Dictionary<string, int> s_Why;

        [System.ThreadStatic]
        static List<(PropKind, Vector3)> s_LastCut;
    }
}
