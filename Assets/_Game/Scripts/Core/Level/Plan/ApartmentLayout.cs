using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    internal sealed class ApartmentLayout
    {
        public int Width;                // cells
        public bool SideLeft;            // the back flat is at low x, the stairwell at the high end (else mirrored)
        public int Side;                 // cells: the back flat's width
        public RectInt Landing;          // cells, the same on every floor
        public RectInt FrontBand, BackBand;
        public RectInt Stairwell;        // cells, the same on every floor
        public RectInt Lift;             // cells: the lift's shaft between the back flat and the stairwell (width 0: no lift)
        public int NextFlat;
    }
}
