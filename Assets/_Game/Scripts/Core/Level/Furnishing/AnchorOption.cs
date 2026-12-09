using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The options of <see cref="RoomFurnishing.Anchor"/> by name: the one contract between the callers of <see cref="Anchor(PlanRoom, int, int, bool, float)"/>
    /// and its cases. Per room type, a run of options from the biggest to ever smaller ones; a room with several groups
    /// (a restroom's stalls, basins, urinals; a charging room's docks and generator) has a run for each.
    /// </summary>
    internal static class AnchorOption
    {
        /// <summary>Any themed room's own piece: the biggest, then smaller ones (<see cref="Count"/> of them).</summary>
        public const int Biggest = 0, Smaller = 1, Smallest = 2, Count = 3;
        /// <summary>A restroom: three runs of three — the stalls, the basins under their mirrors, the urinals.</summary>
        public const int Stalls = 0, Basins = 3, Urinals = 6;
        /// <summary>The robots' charging room: a pair of docks, one dock, the generator, the remnant the humans left.</summary>
        public const int DockPair = 0, Dock = 1, Generator = 2, Remnant = 3;
        /// <summary>The control room: two terminals side by side, one, the video wall.</summary>
        public const int TwoTerminals = 0, OneTerminal = 1, VideoWall = 2;
        /// <summary>A lobby: the waiting seats (two rows, one), the mailboxes on the wall.</summary>
        public const int Seats = 0, Mailboxes = 2;
        /// <summary>A flat's bathroom: the bath, then the toilet with the basin.</summary>
        public const int Bath = 0, ToiletBasin = 1;
        /// <summary>A hospital's staff lounge in the workshop zone: the plain desk a camera terminal needs (TerminalPlan.Place).</summary>
        public const int StaffDesk = 0;
        /// <summary>A morgue: the steel counter with its sink (after the fridges' three options).</summary>
        public const int MorgueCounter = 3;
        /// <summary>A hospital's lab (<see cref="LabLayout"/>): its own pair of pieces against a wall, then the one (after the three generic options).</summary>
        public const int LabPair = 3, LabOne = 4;
        /// <summary>A hospital's lab: its rows of bench modules out from a wall (<see cref="LabRowShapes"/>, biggest first).</summary>
        public const int LabRows = 5;
        /// <summary>The first of the signature pieces (<see cref="Signature"/>; after every themed room's own runs).</summary>
        public const int Signature = 10;
    }
}
