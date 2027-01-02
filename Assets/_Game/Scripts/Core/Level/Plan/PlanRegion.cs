using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    internal sealed class PlanRegion
    {
        public RoomType Type;
        public RoomShape Shape;
        public bool Fixed { get; init; } // lobby, stair hall: never merged or shaped away
        internal bool Typed;           // a room of the program: its type is decided (AssignTypes leaves it)
        internal bool Required;        // the program must have it
        public int Hall { get; init; } = -1; // index of the stair hall on this floor
        public readonly List<Vector2Int> Cells = new();
        public readonly List<RectInt> Rects = new();
        public int Levels = 1;
        public int Flat { get; init; } = -1; // the apartment block: which flat the room belongs to
        public int Cluster { get; set; } = -1; // a building of blocks: the cluster (a private hall and its rooms) the room belongs to
        public bool Court { get; init; } // a building round a court: the court (it rises through the floors, galleries round it)
        public RegionPiece Piece { get; set; } // a building of blocks: what part of its block the room is
        internal FinalRole Role { get; init; } // the final house: what the room is for
        public HospitalUnit Unit; // a hospital: the department of its part of the floor (BlockRoomTypes.TypeHospital)
        public Landmark Landmark; // a hospital: the floor's landmark on its main corridor (BlockRoomTypes.TypeHospital)
    }
}
