using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Tuning of a hospital's building of street wings (<see cref="HospitalBuilding"/>; the code's defaults until the building goes into the generator, then a field of <see cref="HospitalBriefSettings"/>).</summary>
    [System.Serializable]
    public class StreetWingSettings
    {
        [Tooltip("The main corridor's width, m (today's hospital main corridor: 3).")]
        [SerializeField] internal float CorridorWidth = 3f;
        [Tooltip("A side's depth from the corridor by its rooms' depth class, m: shallow (stores, offices, consulting rooms), standard (bedrooms, labs), deep (theatres, imaging, the morgue).")]
        [SerializeField] internal Vector3 Depths = new(5f, 6.5f, 9f);
        [Tooltip("The narrowest a room is along the corridor, m (a door and a bit of wall either side).")]
        [SerializeField] internal float MinRoomWidth = 2.5f;
        [Tooltip("A stair core's length along the wing, m: across a wing's far end (its two stairs at its two ends, used floor by floor in turn); the street wing's start core on the back side, across the corridor from the lobby, is twice as long (its two stairs side by side).")]
        [SerializeField] internal float StairWidth = 4f;
        [Tooltip("A lift core's length along the wing, m (the visitors' beside the start's stairs, the beds' at the start of the first wing back).")]
        [SerializeField] internal float LiftWidth = 3f;
        [Tooltip("The longest a wing should be, m: a floor's departments longer than this take another wing back from the street wing (up to three).")]
        [SerializeField] internal float MaxWingLength = 55f;
        [Tooltip("Open ground between two wings back from the street wing, m (the light court's width when it lies there).")]
        [SerializeField] internal float WingGap = 12f;
        [Tooltip("The shortest a wing back from the street wing is, m.")]
        [SerializeField] internal float MinWingLength = 20f;
        [Tooltip("The widest a filler room is along its corridor, m (a longer stretch to spare takes several).")]
        [SerializeField] internal float FillerWidth = 6f;

        /// <summary>A side's depth for rooms of this class, plan cells.</summary>
        internal int Cells(DepthClass depth)
        {
            float m = depth == DepthClass.Deep ? Depths.z : depth == DepthClass.Standard ? Depths.y : Depths.x;
            return Mathf.CeilToInt(m / HousePlan.Res - 0.001f);
        }
    }
}
