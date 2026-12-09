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
        public bool Fixed;           // lobby, stair hall: never merged or shaped away
        public bool Typed;           // a room of the program: its type is decided (AssignTypes leaves it)
        public bool Required;        // the program must have it
        public int Hall = -1;        // index of the stair hall on this floor
        public readonly List<Vector2Int> Cells = new();
        public readonly List<RectInt> Rects = new();
        public int Levels = 1;
        public int Flat = -1;        // the apartment block: which flat the room belongs to
        public int Cluster = -1;     // a building of blocks: the cluster (a private hall and its rooms) the room belongs to
        public bool Court;           // a building round a court: the court (it rises through the floors, galleries round it)
        public RegionPiece Piece;          // a building of blocks: what part of its block the room is
    }
}
