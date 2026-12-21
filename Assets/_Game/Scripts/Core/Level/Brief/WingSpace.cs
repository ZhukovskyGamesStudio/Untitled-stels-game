using UnityEngine;

namespace Stealth.Level
{
    /// <summary>One rectangle of a hospital's building on one floor (<see cref="BuildingPlan"/>), in plan cells (<see cref="HousePlan.Res"/>).</summary>
    public sealed class WingSpace
    {
        public WingSpaceKind Kind { get; internal set; }
        public RectInt Rect { get; internal set; }
        /// <summary>The wing it lies in (<see cref="BuildingPlan.Wings"/>; −1 for the court and the corridor past it).</summary>
        public int Wing { get; internal set; }
        /// <summary>0 the wing's front side, 1 its back side, 2 and 3 its core's rows (for the corridor and a core across the whole wing: 1).</summary>
        public int Side { get; internal set; }
        /// <summary>The room: the brief's (<see cref="WingSpaceKind.Room"/>, the court), or the plan's own (<see cref="WingSpaceKind.Filler"/>).</summary>
        public BriefRoom Room { get; internal set; }
        /// <summary>The department whose stretch it lies in (the court's is its room's; none for the cores, the corridors, the lobby and spare).</summary>
        public BriefDepartment Department { get; internal set; }

        /// <summary>Floor area, m².</summary>
        public float Area => Rect.width * Rect.height * HousePlan.Res * HousePlan.Res;

        public override string ToString() => $"{Kind} {(Room != null ? Room.Type.ToString() : "")} wing {Wing} side {Side} {Rect} {Area:0} m²";
    }
}
