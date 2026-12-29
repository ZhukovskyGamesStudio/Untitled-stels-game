using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's building laid out from its brief (Docs/ProgramFirstGenerator.md, stage 3; <see cref="HospitalBuilding.Plan"/>):
    /// its street wings (the floors below the top cover them all, the top floor less, roof terraces past it), and on each floor the brief's rooms, the filler rooms, the corridors, the
    /// lobby, the stair and lift cores and the spare, as rectangles of plan cells; the doors to the street; the court between
    /// two wings when it has one.
    /// </summary>
    public sealed class BuildingPlan
    {
        /// <summary>The shape's name (<see cref="HospitalMass"/>): "block", "ell", "tee", "jay", "u", "quad", "f", "zed", "cross", "embrace", "aitch" or "wye".</summary>
        public string Mass { get; internal set; }
        public List<BuildingWing> Wings { get; } = new();
        /// <summary>Each floor's spaces, the ground floor first.</summary>
        public List<List<WingSpace>> Floors { get; } = new();
        public List<BuildingDoor> Doors { get; } = new();
        /// <summary>Where it is entered from the street.</summary>
        public HospitalEntrance Entrance { get; internal set; }
        /// <summary>How far along the street wing its lobby and the visitors' lift start, cells.</summary>
        public int LobbyAt { get; internal set; }
        internal int LiftAt { get; set; }
        /// <summary>How far back from the street wing the corridor past the court runs, cells (<see cref="Bridge"/>).</summary>
        internal int BridgeAt { get; set; }
        /// <summary>Turned over left to right: the street wing's start at the street's right end.</summary>
        public bool Mirrored { get; internal set; }
        /// <summary>The light court: the open yard between two wings on the ground floor (null: none, or it is a room).</summary>
        public WingSpace Court { get; internal set; }
        /// <summary>The corridor that joins the court's two wings past it, on every floor below the top (empty: no court between wings), cells.</summary>
        public RectInt Bridge { get; internal set; }
        /// <summary>The plan's size, cells.</summary>
        public int NX { get; internal set; }
        public int NZ { get; internal set; }

        public List<WingSpace> Floor(int f) => Floors[f];

        /// <summary>Is the cell inside the footprint of the wings or of the corridor between two (<see cref="Bridge"/>;the ground floor's; on the top floor a terrace is in it too)?</summary>
        public bool Inside(Vector2Int c)
        {
            foreach (var w in Wings) if (w.Bounds.Contains(c)) return true;
            return Bridge.Contains(c);
        }

        /// <summary>The area a floor has under its roof (without the top floor's terraces), m².</summary>
        public float FloorArea(int f)
        {
            float a = 0f;
            foreach (var s in Floors[f])
                if (s.Kind != WingSpaceKind.Terrace && s.Kind != WingSpaceKind.Court) a += s.Area;
            return a;
        }

        /// <summary>Of a floor's area of rooms, filler rooms and spare, the share filler rooms and spare take.</summary>
        public float FillShare(int f)
        {
            float fill = 0f, all = 0f;
            foreach (var s in Floors[f])
            {
                if (s.Kind is WingSpaceKind.Room or WingSpaceKind.Filler or WingSpaceKind.Spare) all += s.Area;
                if (s.Kind is WingSpaceKind.Filler or WingSpaceKind.Spare) fill += s.Area;
            }
            return all > 0f ? fill / all : 0f;
        }
    }
}
