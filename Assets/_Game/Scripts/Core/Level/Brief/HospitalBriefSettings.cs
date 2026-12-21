using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Tuning of a hospital's brief (Data/Config/Level → Building → Hospital Brief; Docs/ProgramFirstGenerator.md): how often
    /// each size comes, what each size holds, the rooms' real sizes and the scale the game draws them at.
    /// </summary>
    [System.Serializable]
    public class HospitalBriefSettings
    {
        [Tooltip("How often a small, a medium and a large hospital comes (weights, in this order).")]
        [SerializeField] internal int[] SizeWeights = { 1, 2, 1 };
        [Tooltip("Every hospital this size, for playtests: −1 rolled by the weights, 0 small, 1 medium, 2 large.")]
        [SerializeField] internal int ForcedSize = -1;
        [Tooltip("The game's rooms over the real ones (area): room for the furniture, for players and robots moving through (user, 2026-12-20: 1.5).")]
        [SerializeField] internal float RoomScale = 1.5f;
        [Tooltip("Share of a floor that is corridors, stair and lift cores and walls, not rooms (real hospitals: a third or more).")]
        [Range(0.15f, 0.5f)] [SerializeField] internal float CirculationShare = 0.43f;
        [Tooltip("Share of a core department's floor area that is red: its inner rooms; the rooms where it meets the others stay workshop (user, 2026-12-20: 70–80%).")]
        [SerializeField] internal Vector2 CoreShare = new(0.7f, 0.8f);
        [Tooltip("The top floor's rooms over a full floor's (3 floors and more): a smaller top floor with roof terraces round it (user, 2026-12-20).")]
        [Range(0.3f, 1f)] [SerializeField] internal float TopFloorShare = 0.75f;
        [Tooltip("Chance a hospital has a light court through its floors.")]
        [Range(0f, 1f)] [SerializeField] internal float CourtChance = 0.6f;
        [Tooltip("What each size holds: floors, departments, the building's floor area (all floors, corridors too), bedrooms of a ward, beds of intensive care.")]
        [SerializeField] internal HospitalSizeSpec[] Sizes = HospitalSizeSpec.Defaults();
        [Tooltip("The rooms' real floor areas (m²: smallest, usual, biggest), the least their furniture needs at game scale, their depth from the corridor and what their place must give.")]
        [SerializeField] internal RealRoomSize[] Rooms = RealRoomSize.Defaults();
        [Tooltip("A floor's landmark (café, waiting hall): real floor area, m² (smallest, usual, biggest; times the room scale). Today's plans give them 28–86 m², about 52.")]
        [SerializeField] internal Vector3 LandmarkArea = new(24f, 36f, 56f);
        [Tooltip("The light court on the ground floor: real floor area, m² (smallest, usual, biggest; times the room scale). Today's plans give it 48–120 m², about 72.")]
        [SerializeField] internal Vector3 CourtArea = new(36f, 50f, 80f);

        [Tooltip("The main job's room (a vault, or the hostage's cage in its middle) in the first core: real floor area, m² (smallest, usual, biggest; times the room scale). A vault is at most 45 m² (FeatureSettings.VaultArea); on a wing's deep side (9 m) under 33 m² is too narrow for its door.")]
        [SerializeField] internal Vector3 MainJobArea = new(22f, 23f, 26f);
        [Tooltip("The robots' charging room in each core: real floor area, m² (smallest, usual, biggest; times the room scale). The robots take no room under 24 m² (ChargingSettings.MinArea).")]
        [SerializeField] internal Vector3 ChargingArea = new(17f, 20f, 28f);

        [Tooltip("The locked storage room: real floor area, m² (smallest, usual, biggest; times the room scale) — wide enough across a deep side of a wing (RoomRules: no strip), at most 40 m² in the game.")]
        [SerializeField] internal Vector3 StorageArea = new(20f, 22f, 26f);

        /// <summary>What a hospital of this size holds (the first listed for a size not in the table).</summary>
        internal HospitalSizeSpec SpecOf(HospitalSize size)
        {
            foreach (var s in Sizes) if (s.Size == size) return s;
            return Sizes.Length > 0 ? Sizes[0] : HospitalSizeSpec.Defaults()[1];
        }

        /// <summary>A room type's real size and needs (a small office's for a type not in the table).</summary>
        internal RealRoomSize RoomOf(RoomType type)
        {
            foreach (var r in Rooms) if (r.Type == type) return r;
            return new RealRoomSize(type, 9f, 11f, 15f, 0f, DepthClass.Shallow, RoomNeeds.None);
        }
    }

    /// <summary>What a hospital of one size holds (<see cref="HospitalBriefSettings"/>).</summary>
    [System.Serializable]
    public struct HospitalSizeSpec
    {
        [Tooltip("The size this line is for.")]
        [SerializeField] internal HospitalSize Size;
        [Tooltip("Floors, the ground floor counted (2 at least).")]
        [SerializeField] internal int Floors;
        [Tooltip("Departments, at least and at most.")]
        [SerializeField] internal Vector2Int Departments;
        [Tooltip("The building's floor area, all floors with their corridors, m²: at least and at most.")]
        [SerializeField] internal Vector2 Area;
        [Tooltip("Bedrooms of a ward.")]
        [SerializeField] internal int WardRooms;
        [Tooltip("Beds (single rooms) of intensive care.")]
        [SerializeField] internal int IcuRooms;

        public HospitalSizeSpec(HospitalSize size, int floors, Vector2Int departments, Vector2 area, int wardRooms, int icuRooms)
        {
            Size = size;
            Floors = floors;
            Departments = departments;
            Area = area;
            WardRooms = wardRooms;
            IcuRooms = icuRooms;
        }

        /// <summary>The user's first guess (2026-12-20), to be tuned by playtests.</summary>
        public static HospitalSizeSpec[] Defaults() => new HospitalSizeSpec[]
        {
            new(HospitalSize.Small, 2, new Vector2Int(5, 7), new Vector2(2500f, 3500f), 8, 4),
            new(HospitalSize.Medium, 3, new Vector2Int(8, 10), new Vector2(4000f, 5000f), 10, 6),
            new(HospitalSize.Large, 4, new Vector2Int(11, 13), new Vector2(5500f, 7000f), 12, 8),
        };
    }

    /// <summary>One room type's real size and needs (<see cref="HospitalBriefSettings"/>).</summary>
    [System.Serializable]
    public struct RealRoomSize
    {
        [Tooltip("The room type this line is for.")]
        [SerializeField] internal RoomType Type;
        [Tooltip("Real floor area, m²: smallest, usual, biggest (times the room scale in the game).")]
        [SerializeField] internal Vector3 Real;
        [Tooltip("The least its furniture needs in the game, m² (the pharmacy's stock layout: 36); 0 = the room type's own smallest.")]
        [SerializeField] internal float FurnishMin;
        [Tooltip("How deep from its corridor: shallow 4–5 m, standard 6–7, deep 8–10.")]
        [SerializeField] internal DepthClass Depth;
        [Tooltip("What its place must give it: a window, none, a second door, on the public walk, staff only, optional.")]
        [SerializeField] internal RoomNeeds Needs;

        public RealRoomSize(RoomType type, float min, float usual, float max, float furnishMin, DepthClass depth, RoomNeeds needs)
        {
            Type = type;
            Real = new Vector3(min, usual, max);
            FurnishMin = furnishMin;
            Depth = depth;
            Needs = needs;
        }

        /// <summary>
        /// Real sizes from Docs/HospitalResearch.md (consulting 13 m², treatment 10–14, a two-bed bedroom 28 with its 5 m² washroom
        /// counted in, a theatre 42–55, intensive care 18–24 a bed); the least for furniture from the furnishing work (the
        /// pharmacy 36, a theatre 38).
        /// </summary>
        public static RealRoomSize[] Defaults() => new RealRoomSize[]
        {
            new(RoomType.Infirmary, 12f, 14f, 18f, 0f, DepthClass.Shallow, RoomNeeds.Window),
            new(RoomType.Ward, 24f, 30f, 34f, 0f, DepthClass.Standard, RoomNeeds.Window),
            new(RoomType.NurseStation, 10f, 12f, 16f, 0f, DepthClass.Shallow, RoomNeeds.Public),
            new(RoomType.CleanUtility, 9f, 11f, 14f, 0f, DepthClass.Shallow, RoomNeeds.NoWindow | RoomNeeds.Staff),
            new(RoomType.DirtyUtility, 8f, 9f, 12f, 0f, DepthClass.Shallow, RoomNeeds.NoWindow | RoomNeeds.Staff),
            new(RoomType.Restroom, 5f, 6f, 10f, 0f, DepthClass.Shallow, RoomNeeds.NoWindow),
            new(RoomType.Pharmacy, 20f, 26f, 40f, 36f, DepthClass.Standard, RoomNeeds.NoWindow),
            new(RoomType.Imaging, 25f, 32f, 45f, 0f, DepthClass.Deep, RoomNeeds.NoWindow),
            new(RoomType.Lab, 20f, 30f, 45f, 0f, DepthClass.Standard, RoomNeeds.Window),
            new(RoomType.Morgue, 25f, 35f, 55f, 0f, DepthClass.Deep, RoomNeeds.NoWindow | RoomNeeds.SecondDoor),
            new(RoomType.Archive, 15f, 25f, 40f, 0f, DepthClass.Standard, RoomNeeds.NoWindow | RoomNeeds.Staff),
            new(RoomType.LockerRoom, 12f, 16f, 25f, 0f, DepthClass.Shallow, RoomNeeds.NoWindow | RoomNeeds.Staff),
            new(RoomType.Lounge, 15f, 20f, 30f, 0f, DepthClass.Standard, RoomNeeds.Window),
            new(RoomType.Kitchen, 8f, 10f, 14f, 0f, DepthClass.Shallow, RoomNeeds.Staff),
            new(RoomType.Office, 9f, 11f, 15f, 0f, DepthClass.Shallow, RoomNeeds.Window),
            new(RoomType.Meeting, 14f, 18f, 25f, 0f, DepthClass.Standard, RoomNeeds.Window),
            new(RoomType.Operating, 42f, 48f, 55f, 38f, DepthClass.Deep, RoomNeeds.NoWindow | RoomNeeds.SecondDoor),
            new(RoomType.IntensiveCare, 18f, 21f, 24f, 0f, DepthClass.Standard, RoomNeeds.Window),
            new(RoomType.Storage, 6f, 10f, 20f, 0f, DepthClass.Shallow, RoomNeeds.NoWindow),
            new(RoomType.Utility, 8f, 10f, 15f, 0f, DepthClass.Shallow, RoomNeeds.NoWindow),
            new(RoomType.ControlRoom, 18f, 22f, 30f, 0f, DepthClass.Standard, RoomNeeds.NoWindow),
            new(RoomType.Prison, 14f, 16f, 20f, 0f, DepthClass.Standard, RoomNeeds.NoWindow), // (floor for four prisoners apart from each other)
        };
    }
}
