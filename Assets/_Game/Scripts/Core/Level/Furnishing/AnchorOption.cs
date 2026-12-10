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
        /// <summary>
        /// A pharmacy (<see cref="PharmacyLayout"/>): the locked dispensing machine; the back wall — shelving units side by
        /// side with the dispensing counter before them (three, two, one unit); the stock room's rows of steel shelving
        /// out from a wall (<see cref="ClinicRooms.StockRowShapes"/>, biggest first).
        /// </summary>
        public const int Dispenser = 0, PharmacyBack = 1, StockRows = 4;
        /// <summary>
        /// The intensive care (<see cref="IcuLayout"/>), a bed at a time: the single room's bed with its kit; an open bay's bed
        /// in its curtain with a ventilator, or with a dialysis machine; a glass cubicle; the counter with its sink, the nurse's
        /// computer on wheels, a linen cupboard.
        /// </summary>
        public const int IcuBay = 0, IcuBayVent = 1, IcuBayPlain = 2, IcuCubicle = 3, IcuCounter = 7, IcuDesk = 8, IcuCupboards = 9;
        /// <summary>The first of the signature pieces (<see cref="Signature"/>; after every themed room's own runs).</summary>
        public const int Signature = 10;
    }
}
