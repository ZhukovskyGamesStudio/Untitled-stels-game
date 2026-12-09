using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Counts of the heavy things that happened in each of the last frames (dev tooling for the perf scenarios: the shadow
    /// cache's faces drawn anew and why, lamps let into or out of the shadow budget, sharp maps changing hands, probe faces):
    /// a long frame's report says what came just before it. Costs a few additions a frame; nothing reads it in the game.
    /// </summary>
    public static class FrameEvents
    {
        const int Kept = 8;
        static readonly int[] s_Frame = new int[Kept];
        static readonly Dictionary<string, int>[] s_Counts = new Dictionary<string, int>[Kept];

        /// <summary>Adds <paramref name="n"/> to what this frame counts under <paramref name="what"/>.</summary>
        public static void Add(string what, int n = 1)
        {
            if (n == 0) return;
            int f = Time.frameCount, slot = f % Kept;
            var counts = s_Counts[slot] ??= new Dictionary<string, int>();
            if (s_Frame[slot] != f) { s_Frame[slot] = f; counts.Clear(); }
            counts[what] = (counts.TryGetValue(what, out var c) ? c : 0) + n;
            s_Total[what] = (s_Total.TryGetValue(what, out var t) ? t : 0) + n;
        }

        static readonly Dictionary<string, int> s_Total = new();

        /// <summary>Everything counted since <see cref="ClearTotals"/>, e.g. "cache new 412, lamp in 96".</summary>
        public static string Totals()
        {
            var sb = new StringBuilder();
            foreach (var (k, v) in s_Total) { if (sb.Length > 0) sb.Append(", "); sb.Append(k).Append(' ').Append(v); }
            return sb.ToString();
        }

        public static void ClearTotals() => s_Total.Clear();

        /// <summary>The last <paramref name="frames"/> frames' counts, oldest first ("f-2: cache new 6, ..."), or "".</summary>
        public static string Recent(int frames = 4)
        {
            var sb = new StringBuilder();
            int now = Time.frameCount;
            for (int f = now - frames + 1; f <= now; f++)
            {
                int slot = ((f % Kept) + Kept) % Kept;
                var counts = s_Counts[slot];
                if (counts == null || s_Frame[slot] != f || counts.Count == 0) continue;
                if (sb.Length > 0) sb.Append("; ");
                sb.Append("f").Append(f - now).Append(':');
                foreach (var (k, v) in counts) sb.Append(' ').Append(k).Append(' ').Append(v);
            }
            return sb.ToString();
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Total.Clear();
        }
    }
}
