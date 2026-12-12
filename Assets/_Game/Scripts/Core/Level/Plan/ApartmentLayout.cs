using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    internal sealed class ApartmentLayout
    {
        public int Width { get; init; } // cells
        public bool SideLeft { get; init; } // the back flat is at low x, the stairwell at the high end (else mirrored)
        public int Side { get; init; } // cells: the back flat's width
        public RectInt Landing { get; init; } // cells, the same on every floor
        public RectInt FrontBand { get; init; }
        public RectInt BackBand { get; init; }
        internal RectInt Stairwell;        // cells, the same on every floor
        public RectInt Lift;             // cells: the lift's shaft between the back flat and the stairwell (width 0: no lift)
        internal int NextFlat;
    }
}
