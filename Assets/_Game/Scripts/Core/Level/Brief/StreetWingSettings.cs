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
        [SerializeField] internal float MinRoomWidth = 3f;
        [Tooltip("A stair core's length along the wing, m: across a wing's far end (its two stairs at its two ends, used floor by floor in turn); the street wing's start core on the back side is twice as long (its two stairs side by side).")]
        [SerializeField] internal float StairWidth = 4f;
        [Tooltip("A lift core's length along the wing, m (the visitors' beside the start's stairs or across the corridor from a lobby in the front's middle, the beds' at the start of the first wing off the street wing).")]
        [SerializeField] internal float LiftWidth = 3f;
        [Tooltip("The longest a wing should be, m: the seed picks among the shapes that keep to it.")]
        [SerializeField] internal float MaxWingLength = 66f;
        [Tooltip("Open ground between two wings back from the street wing, m (the light court's width when it lies there).")]
        [SerializeField] internal float WingGap = 8f;
        [Tooltip("Where the corridor joining two wings back from the street wing crosses the ground between them, m back from it (the court lies before it).")]
        [SerializeField] internal float BridgeFrom = 13f;
        [Tooltip("The shortest a wing back from the street wing is, m.")]
        [SerializeField] internal float MinWingLength = 20f;
        [Tooltip("The widest a filler room is along its corridor, m (a longer stretch to spare takes several).")]
        [SerializeField] internal float FillerWidth = 6f;
        [Tooltip("The narrowest a filler room should be, m: a shorter gap is taken by the rooms beside it.")]
        [SerializeField] internal float FillerLeast = 4.5f;
        [Tooltip("How far past its biggest a room may grow into spare length beside it, before a filler room is put there (1.35: 35 % more).")]
        [SerializeField] internal float Overgrow = 1.35f;

        [Tooltip("In a loop wing (two corridors round a core of inner rooms) a corridor crosses the core every so many metres.")]
        [SerializeField] internal float LoopCross = 24f;
        [Tooltip("The longest a wing forward of the street wing is, m (the main door beside it is in a forecourt).")]
        [SerializeField] internal float ForwardLength = 32f;
        [Tooltip("How much more floor (all floors together) than the tightest shape a shape the seed picks may take (1.25: 25 % more).")]
        [SerializeField] internal float ShapeWaste = 1.25f;

        [Tooltip("Where a lobby in the front's middle stands in the stretch free for it: from this share of the spare length (x) to this (y); 0.5 is the very middle.")]
        [SerializeField] internal Vector2 LobbySpread = new(0.35f, 0.65f);

        [Tooltip("The farthest back from the street wing the corridor that closes a quad's yard runs, m (past it the longer wing goes on alone).")]
        [SerializeField] internal float QuadTo = 26f;

        [Tooltip("How often the lobby is at the front's corner (x), in the front's middle (y), at the wing's narrow end with the street along it (z). A shape with two wings forward always has it in the middle.")]
        [SerializeField] internal Vector3 Entrances = new(0.3f, 0.45f, 0.25f);

        [Tooltip("The most of any floor that may be left to filler rooms in a shape the seed picks (0.33: a third).")]
        [SerializeField] internal float MostFill = 0.33f;

        /// <summary>A side's depth for rooms of this class, plan cells.</summary>
        internal int Cells(DepthClass depth)
        {
            float m = depth == DepthClass.Deep ? Depths.z : depth == DepthClass.Standard ? Depths.y : Depths.x;
            return Mathf.CeilToInt(m / HousePlan.Res - 0.001f);
        }
    }
}
