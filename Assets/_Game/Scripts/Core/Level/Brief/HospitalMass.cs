using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A shape a hospital's building may take (pure; Docs/ProgramFirstGenerator.md, "Massing"): how many wings, which of them
    /// stand forward of the street wing (between it and the street, short: the main door beside them is in a forecourt) and
    /// how many rows of inner rooms each has (0: one corridor; 1 or 2: a loop of two corridors round them). The seed picks
    /// among the shapes the house's rooms fit without waste (<see cref="HospitalBuilding.Plan"/>).
    /// </summary>
    internal sealed class HospitalMass
    {
        public string Name { get; private set; }
        /// <summary>Each wing's rows of inner rooms (<see cref="BuildingWing.CoreRows"/>), the street wing first.</summary>
        public int[] Rows { get; private set; }
        /// <summary>Which wings stand forward of the street wing.</summary>
        public bool[] Forward { get; private set; }

        /// <summary>How likely the seed picks it among the shapes that fit (the ones that seldom fit more), for a clinic or a hospital; 0: not one of its shapes.</summary>
        public int Weight(bool clinic) => clinic ? m_Clinic : m_Hospital;
        int m_Clinic, m_Hospital;

        /// <summary>Its court is closed about where the longer wing back ends (<see cref="StreetWingSettings.QuadTo"/> at most), not part of the way along them.</summary>
        public bool Quad => Name == "quad";

        /// <summary>Two wings forward, the lobby between them.</summary>
        public bool Embraces => Wings > 2 && Forward[1] && Forward[2];

        public int Wings => Rows.Length;

        /// <summary>Has it corridors that go round: a loop wing, or two wings back joined over the court.</summary>
        public bool Round => Backs >= 2 || System.Array.Exists(Rows, r => r > 0);

        /// <summary>How many wings stand back from the street wing.</summary>
        public int Backs
        {
            get
            {
                int n = 0;
                for (int w = 1; w < Wings; w++) if (!Forward[w]) n++;
                return n;
            }
        }

        /// <summary>
        /// The shapes' names, how likely each is picked for a dental or eye clinic (small, compact houses of their own) and
        /// for a hospital (0: never), and which of their wings after the street wing stand forward.
        /// </summary>
        static readonly (string name, int clinic, int hospital, bool[] forward)[] Shapes =
        {
            ("block", 3, 0, new bool[0]),                    // the street wing alone
            ("ell", 2, 2, new[] { false }),                  // one back at its far end
            ("tee", 2, 2, new[] { false }),                  // one back somewhere in its middle
            ("jay", 4, 5, new[] { true }),                   // one forward at its far end
            ("u", 4, 5, new[] { false, false }),             // two back, at its start and end (a corridor joins them over the court)
            ("quad", 8, 9, new[] { false, false }),          // the same, joined about at their far ends: a deep yard closed all round
            ("f", 0, 5, new[] { false, false }),             // two back, in its middle and at its end
            ("zed", 0, 3, new[] { true, false }),            // one forward at its far end, one back at its start
            ("cross", 0, 3, new[] { true, false }),          // one forward and one back, about across from each other
            ("embrace", 0, 4, new[] { true, true }),         // two forward, at its start and end: the lobby between them, behind a forecourt
            ("aitch", 0, 8, new[] { true, false, false }),   // one forward at its far end, two back at its start and end
            ("wye", 0, 12, new[] { true, true, false }),      // two forward round the forecourt, one back in the middle
        };

        /// <summary>By the number of wings: the rows of inner rooms its wings may have together.</summary>
        static readonly int[][][] Layouts =
        {
            new[] { new[] { 1 }, new[] { 2 } },
            new[] { new[] { 0, 0 }, new[] { 1, 0 }, new[] { 0, 1 }, new[] { 1, 1 }, new[] { 2, 0 }, new[] { 0, 2 } },
            new[] { new[] { 0, 0, 0 }, new[] { 1, 0, 0 }, new[] { 0, 0, 1 }, new[] { 0, 1, 0 } },
            new[] { new[] { 0, 0, 0, 0 }, new[] { 1, 0, 0, 0 } },
        };

        /// <summary>Every shape with every layout of its wings (a wing forward is too short for a loop).</summary>
        public static IReadOnlyList<HospitalMass> All => s_All;
        static readonly List<HospitalMass> s_All = Every();

        static List<HospitalMass> Every()
        {
            var all = new List<HospitalMass>();
            foreach (var (name, clinic, hospital, after) in Shapes)
            {
                var forward = new bool[after.Length + 1];
                after.CopyTo(forward, 1);
                foreach (var rows in Layouts[after.Length])
                {
                    bool fits = true;
                    for (int w = 0; w < rows.Length; w++) if (forward[w] && rows[w] > 0) fits = false;
                    if (fits) all.Add(new HospitalMass { Name = name, m_Clinic = clinic, m_Hospital = hospital, Rows = rows, Forward = forward });
                }
            }
            return all;
        }

        /// <summary>
        /// Where the wings stand along the street wing (cells; index 0 unused). Back ones start past <paramref name="first"/> (its
        /// stair and lift cores), forward ones past <paramref name="front"/> (the lobby), all end by <paramref name="end"/> (its
        /// far stairs), with <paramref name="gap"/> of open ground between two back ones.
        /// </summary>
        public int[] Places(int[] widths, int first, int front, int end, int gap, System.Random rng)
        {
            var at = new int[Wings];
            int Last(int w) => end - widths[w];
            // (somewhere in the middle, not at an end that would make it another shape)
            int Middle(int w, int from) => Mathf.RoundToInt(Mathf.Lerp(from, Last(w), 0.3f + 0.4f * (float)rng.NextDouble()));
            switch (Name)
            {
                case "block": break;
                case "ell" or "jay": at[1] = Last(1); break;
                case "tee": at[1] = Middle(1, first); break;
                case "u" or "quad": at[1] = first; at[2] = Last(2); break;
                case "f":
                    at[2] = Last(2);
                    at[1] = Mathf.Clamp(Middle(1, first), first, at[2] - gap - widths[1]);
                    break;
                case "embrace": at[1] = 0; at[2] = Last(2); break;
                case "wye": at[1] = 0; at[2] = Last(2); at[3] = Middle(3, first); break;
                case "zed": at[1] = Last(1); at[2] = first; break;
                case "cross":
                    at[1] = Middle(1, front);
                    at[2] = Mathf.Clamp(at[1] + (widths[1] - widths[2]) / 2, first, Last(2));
                    break;
                default: at[1] = Last(1); at[2] = first; at[3] = Last(3); break; // "aitch"
            }
            return at;
        }

        /// <summary>
        /// Where the lobby (<paramref name="lobby"/> long) may stand in the front's middle, cells along the street wing: about
        /// halfway between its ends or the wings forward of it, <paramref name="beside"/> kept from a wing's corner and room
        /// for a room left on both its sides; 0: there is no such place (always one in a shape that <see cref="Embraces"/>).
        /// </summary>
        public int LobbyAt(int[] at, int[] widths, int lobby, int beside, int end, Vector2 spread, System.Random rng)
        {
            int from = 0, to = end;
            for (int w = 1; w < Wings; w++)
            {
                if (!Forward[w]) continue;
                if (at[w] == 0) from = widths[w];
                else to = Mathf.Min(to, at[w]);
            }
            int spare = to - from - lobby - 2 * beside;
            if (spare < 0) return Embraces ? from + beside : 0;
            return from + beside + Mathf.RoundToInt(spare * Mathf.Lerp(spread.x, spread.y, (float)rng.NextDouble()));
        }

        /// <summary>The least the street wing is long, cells: its cores, the wings either side of it and the ground between them, its far stairs.</summary>
        public int Least(int[] widths, int first, int front, int beside, int gap, int stairs)
        {
            int back = first + Mathf.Max(0, Backs - 1) * gap;
            for (int w = 1; w < Wings; w++)
                if (Forward[w]) front += widths[w];
                else back += widths[w];
            if (Embraces) front += beside; // (a room's width on the lobby's other side too)
            return Mathf.Max(back, front) + stairs;
        }
    }
}
