using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// How a building of blocks is laid out. Every kind of house has a scheme of its own — its own masses, its own way
    /// of cutting blocks, its own corridors — so two kinds are never one plan with other numbers.
    /// Streets (the hospital): corridors that wander between the blocks, cross and loop; rows of rooms, departments.
    /// Hub (the abandoned station): a hall in the middle, a straight spoke down every arm, hardly a loop.
    /// Racetrack (the office): a ring corridor a room's depth from the facade, cellular rooms outside it, a core inside.
    /// Court (the business centre): an atrium through the floors, a gallery round it, suites between it and the facade.
    /// Grid (the data centre): halls as islands, an aisle on every side of each.
    /// Sheds (the warehouse): a strip of rooms along the front, one corridor behind it, big halls opening into each other.
    /// Axis (the headquarters): a gallery straight on from the lobby, a cross gallery behind it, the plan mirrored.
    /// (The repair shop and the apartment block have plans of their own: PlanGenerator.Garage, PlanGenerator.Apartments.)
    /// </summary>
    internal enum BlockScheme : byte { Streets, Hub, Racetrack, Court, Grid, Sheds, Axis }
}
