using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>The building's blocks and corridors (metres for the blocks, plan cells for the corridors).</summary>
    internal sealed class BlockPlan
    {
        public int W, D;
        public bool Station { get; init; }
        /// <summary>An office of any kind: open plans with pods, departments, rows of offices; its rooms' types by the kind's weights.</summary>
        public bool Office { get; init; }
        /// <summary>How it is laid out: its kind of house's own scheme.</summary>
        public BlockScheme Scheme { get; init; }
        /// <summary>Court: the atriums, metres (the building's: every floor keeps them whole, a gallery round each).</summary>
        public List<RectInt> Courts { get; init; } = new();
        public bool[,] Ring;        // [x, z] metre cell: the ring corridor runs round these (a racetrack's core, a court) a metre out
        internal bool[,] Front;       // [x, z] metre cell of the front of house (Sheds: the strip by the lobby; Grid: by the lobby and the stairs)
        internal bool HasLine, HasAxis;
        /// <summary>Grid points, stretch by stretch: the corridor behind the lobby (Sheds, Axis) and the gallery straight on from it (Axis).</summary>
        public readonly List<(Vector2Int a, Vector2Int b)> FrontLines = new(), AxisLines = new();
        internal int AxisMid;
        internal bool MirrorInX;      // the axis runs along z: the plan is mirrored in x
        /// <summary>The biggest block that stays one room, m² (a lab hall at the station, a store at the warehouse; a hospital's rooms are small).</summary>
        public int Hall { get; init; } = 75;
        /// <summary>What a block becomes, as weights (one room, back to back, a cluster, a pinwheel, open plan); null: the hospital's or the station's.</summary>
        public float[] Weights { get; init; }
        /// <summary>The width of a room in a row, metres: one through the building, its rhythm (a double room is two).</summary>
        internal int Module = 5;
        /// <summary>How often a row has a double room (the top floor of a hospital more: its theatres).</summary>
        internal double Doubles = 0.12;
        internal bool[,] In;          // [x, z] metre cell inside the building
        public int[,] Block;        // [x, z] metre cell -> block (−1 outside)
        public readonly List<bool> Reserved = new(); // the lobby's and the stair halls' blocks: never cut, never crossed
        internal int LobbyBlock = -1;   // the lobby's block (an upper floor: the first stair hall's, where its corridors start)
        internal bool Lobby;            // the block is the lobby itself (the ground floor's plan)
        internal HospitalSpine Spine;  // a hospital's main corridor: no block is cut across it (BlockPlanner.Cut)
        public bool[,] Corridor;    // [x, z] plan cell
        internal bool[,] Main;        // [x, z] plan cell of the main way (3 m)
        public int Loops;
        internal int Halls, Unreached;
        /// <summary>Each upper floor's own blocks and corridors (index = floor; [0] is this one): only the stair halls stack.</summary>
        public BlockPlan[] Floors;
        /// <summary>What an upper floor is mostly made of (<see cref="BlockCharacter"/>): rows, clusters, or as it comes.</summary>
        public BlockCharacter Kind;

        /// <summary>The plan of a floor.</summary>
        public BlockPlan On(int floor) => Floors != null && floor < Floors.Length && Floors[floor] != null ? Floors[floor] : this;
    }
}
