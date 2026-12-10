using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>Where the shop's parts are, in cells.</summary>
    internal sealed class GarageLayout
    {
        public RectInt Hall { get; init; }
        public RectInt Back { get; init; }
        public RectInt Block { get; init; }
        public bool BlockLeft { get; init; }
        public int Bays { get; init; }
    }
}
