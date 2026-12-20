using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// One floor of a hospital laid out as a single street wing from its brief (Docs/ProgramFirstGenerator.md, stage 2;
    /// <see cref="StreetWing.Plan"/>): one main corridor along the wing, a front and a back side of rooms at one depth each, the
    /// departments' stretches in the brief's order, stair cores at both ends.
    /// </summary>
    public sealed class WingPlan
    {
        public int Floor { get; internal set; }
        /// <summary>The wing's length, cells.</summary>
        public int Length { get; internal set; }
        /// <summary>The front side's depth, the corridor's width and the back side's depth, cells.</summary>
        public int FrontDepth { get; internal set; }
        public int CorridorWidth { get; internal set; }
        public int BackDepth { get; internal set; }
        public List<WingSpace> Spaces { get; } = new();

        /// <summary>The whole wing's width across, cells.</summary>
        public int Width => FrontDepth + CorridorWidth + BackDepth;

        /// <summary>The far stair core's length along the wing, cells (it spans the whole width).</summary>
        public int EndStairs { get; internal set; }

        /// <summary>The corridor's rectangle, cells: from the wing's start to the far stair core.</summary>
        public RectInt Corridor => new(0, FrontDepth, Length - EndStairs, CorridorWidth);

        /// <summary>The share of the wing's length a side leaves as spare, over both sides.</summary>
        public float SpareShare
        {
            get
            {
                int spare = 0;
                foreach (var s in Spaces) if (s.Kind == WingSpaceKind.Spare) spare += s.Rect.width;
                return Length > 0 ? spare / (2f * Length) : 0f;
            }
        }
    }
}
