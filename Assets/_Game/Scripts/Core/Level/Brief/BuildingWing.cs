using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// One street wing of a hospital's building (<see cref="BuildingPlan"/>), in plan cells (<see cref="HousePlan.Res"/>): a
    /// corridor along it with a front side (v from 0) and a back side of rooms, the same on every floor below the top (the top floor's ends at <see cref="TopLength"/>). Positions on it are
    /// u along (from its start) and v across (from its front facade); <see cref="Rect"/> turns them into the plan's cells.
    /// </summary>
    public sealed class BuildingWing
    {
        /// <summary>0: the street wing (along x, its front facade on the street at z = 0); then the wings back from it, left to right.</summary>
        public int Index { get; internal set; }
        /// <summary>The plan cell of the wing's start on its front facade, and the steps along it and across it (front to back).</summary>
        public Vector2Int Origin { get; internal set; }
        public Vector2Int Along { get; internal set; }
        public Vector2Int Across { get; internal set; }
        public int Length { get; internal set; }
        public int FrontDepth { get; internal set; }
        public int CorridorWidth { get; internal set; }
        public int BackDepth { get; internal set; }
        /// <summary>The stair core across the wing's far end, cells along it.</summary>
        public int EndStairs { get; internal set; }
        /// <summary>
        /// How far along the top floor is built over the wing (cells, 0 — not at all): past it a roof terrace up to the far stairs,
        /// which rise onto it; <see cref="Length"/> less <see cref="EndStairs"/> when the top floor covers it all.
        /// </summary>
        public int TopLength { get; internal set; }

        public int Width => FrontDepth + CorridorWidth + BackDepth;

        /// <summary>The plan cells of the rectangle <paramref name="du"/> long from <paramref name="u"/>, <paramref name="dv"/> across from <paramref name="v"/>.</summary>
        public RectInt Rect(int u, int v, int du, int dv)
        {
            var a = Origin + Along * u + Across * v;
            var b = Origin + Along * (u + du) + Across * (v + dv);
            return new RectInt(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
        }

        /// <summary>The whole wing, cells.</summary>
        public RectInt Bounds => Rect(0, 0, Length, Width);

        /// <summary>Its corridor from the start to the far stair core, cells.</summary>
        public RectInt Corridor => Rect(0, FrontDepth, Length - EndStairs, CorridorWidth);
        /// <summary>Its corridor on the top floor: from the start to <see cref="TopLength"/>.</summary>
        public RectInt TopCorridor => Rect(0, FrontDepth, TopLength, CorridorWidth);
        /// <summary>Its roof terrace on the top floor (empty when the top floor covers it all).</summary>
        public RectInt Terrace => Rect(TopLength, 0, Length - EndStairs - TopLength, Width);

        /// <summary>Where a side's rooms start across the wing (0 the front side, 1 the back) and how deep they are.</summary>
        public int SideFrom(int side) => side == 0 ? 0 : FrontDepth + CorridorWidth;
        public int SideDepth(int side) => side == 0 ? FrontDepth : BackDepth;
    }
}
