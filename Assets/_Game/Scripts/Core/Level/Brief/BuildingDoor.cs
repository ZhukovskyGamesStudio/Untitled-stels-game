using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A door of a hospital's building to the street (<see cref="BuildingPlan.Doors"/>): on the ground floor, in a facade.</summary>
    public struct BuildingDoor
    {
        /// <summary>The plan cell inside the building the door opens from, and the step out of it (a unit step of the raster).</summary>
        public Vector2Int Cell { get; internal set; }
        public Vector2Int Out { get; internal set; }
        public StreetDoor Kind { get; internal set; }
        /// <summary>The space it opens from (<see cref="BuildingPlan.Floor"/> 0).</summary>
        public WingSpace Space { get; internal set; }
    }
}
