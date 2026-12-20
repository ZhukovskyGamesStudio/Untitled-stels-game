using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// One rectangle of a wing (<see cref="WingPlan"/>), in plan cells (<see cref="HousePlan.Res"/>): x along the wing, z across
    /// it, the front side (0) at z = 0, the back side (1) beyond the corridor.
    /// </summary>
    public sealed class WingSpace
    {
        public WingSpaceKind Kind { get; internal set; }
        public RectInt Rect { get; internal set; }
        /// <summary>0 the front side, 1 the back side.</summary>
        public int Side { get; internal set; }
        /// <summary>The brief's room, for <see cref="WingSpaceKind.Room"/>.</summary>
        public BriefRoom Room { get; internal set; }
        /// <summary>The department whose stretch it lies in (none for the cores, the lobby and spare).</summary>
        public BriefDepartment Department { get; internal set; }

        /// <summary>Floor area, m².</summary>
        public float Area => Rect.width * Rect.height * HousePlan.Res * HousePlan.Res;

        public override string ToString() => $"{Kind} {(Room != null ? Room.Type.ToString() : "")} side {Side} {Rect} {Area:0} m²";
    }
}
