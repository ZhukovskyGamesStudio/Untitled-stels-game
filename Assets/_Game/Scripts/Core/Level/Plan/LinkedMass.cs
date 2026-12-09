using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// A house of separate blocks joined by corridors (the rooms test, and some houses of the game: see
    /// <see cref="BuildingSettings.LinkedChance"/>). Made in the order an architect sketches it:
    /// first the links — which blocks join, and whether through a corridor or wall to wall; then the length of every
    /// corridor; then the blocks are placed so that every link holds (a corridor's blocks exactly its length apart,
    /// facing each other across it); last the corridors themselves, in the gaps. Outside the blocks and corridors is
    /// the yard, so a corridor reads as a corridor: a narrow passage with outside on both sides. Metres, x/z ≥ 0.
    /// </summary>
    public sealed class LinkedMass
    {
        public readonly List<RectInt> Blocks = new();
        public readonly List<RectInt> Corridors = new();
        /// <summary>Block a, block b, the corridor between them (−1: wall to wall).</summary>
        public readonly List<(int a, int b, int corridor)> Links = new();
        /// <summary>Block 0 is the lobby; these are the stair halls (one per pair of floors).</summary>
        public readonly List<int> Halls = new();
    }
}
