using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Tuning of a hospital's street wing (<see cref="StreetWing"/>; the code's defaults until the wing goes into the generator, then a field of <see cref="HospitalBriefSettings"/>).</summary>
    [System.Serializable]
    public class StreetWingSettings
    {
        [Tooltip("The main corridor's width, m (today's hospital main corridor: 3).")]
        [SerializeField] internal float CorridorWidth = 3f;
        [Tooltip("A side's depth from the corridor by its rooms' depth class, m: shallow (stores, offices, consulting rooms), standard (bedrooms, labs), deep (theatres, imaging, the morgue).")]
        [SerializeField] internal Vector3 Depths = new(5f, 6.5f, 9f);
        [Tooltip("The narrowest a room is along the corridor, m (a door and a bit of wall either side).")]
        [SerializeField] internal float MinRoomWidth = 2.5f;
        [Tooltip("A stair core's length along the wing, m (at its start on the back side, across the corridor from the lobby, and across its far end).")]
        [SerializeField] internal float StairWidth = 4f;
        [Tooltip("A lift core's length along the wing, m (beside the start's stairs).")]
        [SerializeField] internal float LiftWidth = 2.5f;

        /// <summary>A side's depth for rooms of this class, plan cells.</summary>
        internal int Cells(DepthClass depth)
        {
            float m = depth == DepthClass.Deep ? Depths.z : depth == DepthClass.Standard ? Depths.y : Depths.x;
            return Mathf.CeilToInt(m / HousePlan.Res - 0.001f);
        }
    }
}
