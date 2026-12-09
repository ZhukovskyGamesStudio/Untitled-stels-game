using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>Where the shop's parts are, in cells.</summary>
    internal sealed class GarageLayout
    {
        public RectInt Hall, Back, Block;
        public bool BlockLeft;
        public int Bays;
    }
}
