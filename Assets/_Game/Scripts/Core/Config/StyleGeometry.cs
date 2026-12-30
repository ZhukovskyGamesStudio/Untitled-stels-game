using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>What frames the doorways.</summary>
    // (append only: saved in the styles and the house looks)
    public enum DoorTrim { None, Casing, Pilasters, Arch, SteelFrame }

    /// <summary>Which staircase look a style uses (<see cref="Stealth.Level.StairStyle"/> + 1); Auto — by the model family and the house seed.</summary>
    public enum StairChoice { Auto, Concrete, Wood, Steel, Glass }

    /// <summary>What hangs under the ceiling.</summary>
    // (beams, I-beams and coffers, 1–3, are gone: they kept ending in the middle of rooms — playtest; Trays keeps its saved value)
    public enum CeilingKind { None = 0, Trays = 4 }

    /// <summary>
    /// The shape of the world in a style: reshaped models and the architecture added to the house — trims, panels,
    /// columns, beams, pipes, light strips, floor and wall finishes. Decoration only: no colliders, no shadows, robots and
    /// players move and see exactly as without it.
    /// </summary>
    [Serializable]
    public class StyleGeometry
    {
        [Tooltip("Models, their materials and the shape of the architecture kit")] public ModelFamily Family;

        [Header("Walls")]
        public bool Baseboard;
        public bool Crown;
        [Tooltip("Height of the wall panels (0 = none)")] public float WainscotHeight;
        [Tooltip("Height of a chair rail (0 = none)")] public float RailHeight;
        [Tooltip("Pipes along the walls under the ceiling")] public bool Pipes;
        [Tooltip("Glowing slits in the walls every this many metres (0 = none)")] public float StripSpacing;
        [Tooltip("A handrail along the corridors' walls instead of the rail that caps their lower band (a hospital's)")] public bool Handrail;
        public DoorTrim Doors;
        [Tooltip("The look of the staircases and gallery railings (Auto = by the model family and the house seed). Whatever the look, " +
                 "its treads take the floor finish, its solid body the wall finish and its rails and balusters the trim of the style.")]
        public StairChoice Stairs;

        [Header("Ceiling")]
        public CeilingKind Ceiling;

        [Header("Decay (decals scattered over the house from its seed)")]
        [Tooltip("Big chunks on the floors: rust, oil, scorch marks, rubble")] public Material[] FloorDecay = new Material[0];
        [Tooltip("On the walls: leaks, mold, peeled paint, soot (a texture taller than wide hangs from the ceiling)")]
        public Material[] WallDecay = new Material[0];
        [Tooltip("Floor decals per square metre (walls: per metre of wall × 0.6); 0 = none")] public float DecayDensity;
        [Tooltip("Posters on the walls")] public Material[] Posters = new Material[0];
        [Range(0, 1), Tooltip("Chance of a poster on 4 m of wall")] public float PosterChance;
        [Range(0, 3), Tooltip("Marks of use where their causes are: scuffs along the passages, cracks at doorways, leaks under wet rooms, papers (Level.HouseTraces); 1 = a lived-in house, 0 = none")]
        public float Traces;
        [Range(0, 2), Tooltip("Things hung on the walls per 4 m of free wall: framed prints, certificates, signs, thermostats (Level.WallThings picks by room); 0 = bare walls")]
        [SerializeField] internal float ThingChance;

        [Header("Players")]
        [Tooltip("The style's own rigged human (Player/HumanRig); null = the game's (StyleConfig.PlayerHumans)")]
        public GameObject PlayerRig;

        [Header("Materials (null = keep the house as it is)")]
        public Material Floor;
        [Tooltip("Metres covered by one repeat of the floor texture")] public float FloorTile = 1f;
        [Tooltip("Floors of their own in some kinds of rooms (tiles in kitchens and restrooms, rubber in the gym, carpet in the library); the rest keep Floor")]
        public RoomFloor[] RoomFloors = new RoomFloor[0];
        public Material Wall;
        [Tooltip("Metres covered by one repeat of the wall texture")] public float WallTile = 1f;
        [Tooltip("Walls and ceilings of their own in some kinds of rooms (tiles in restrooms and kitchens, padding in the gym…)")]
        public RoomLook[] RoomLooks = new RoomLook[0];
        [Tooltip("Baseboards, cornices, rails, casings")] public Material Trim;
        [Tooltip("The rails that cap a room's lower band, and the corridors' handrail (null = Trim)")] public Material Rail;
        [Tooltip("A coved sheet skirting of this material instead of the baseboard (a hospital's vinyl turned up the wall); none: the baseboard")] public Material Cove;
        [Tooltip("The strip in a doorway between two floors (null = the kit's)")] public Material Threshold;
        [Tooltip("The boards of the wall panels")] public Material Panel;
        public Material Column;
        public Material Beam;
        public Material Pipe;
        public Material Glow;
        [Tooltip("Under the ceilings (tiles, boards…)")] public Material CeilingFinish;
        public float CeilingTile = 1.2f;

        /// <summary>The index in <see cref="RoomFloors"/> of a room type's own floor, or −1 (the style's <see cref="Floor"/>).</summary>
        public int RoomFloorOf(Stealth.Level.RoomType room, int pick = 0)
        {
            if (RoomFloors == null) return -1;
            int first = -1, count = 0;
            for (int i = 0; i < RoomFloors.Length; i++)
                if (RoomFloors[i].Room == room && RoomFloors[i].Material != null) { if (count++ == 0) first = i; }
            if (count <= 1) return first;
            // (several floors of a type: the room's number takes one, as it takes one of its looks — the same count of
            // both pairs the k-th floor with the k-th look, a tiled wall with its tiled floor)
            int want = (int)((uint)pick % (uint)count);
            for (int i = 0; i < RoomFloors.Length; i++)
                if (RoomFloors[i].Room == room && RoomFloors[i].Material != null && want-- == 0) return i;
            return first;
        }

        /// <summary>
        /// The index in <see cref="RoomLooks"/> of a room type's own look, or −1. A type listed several times has that many
        /// looks to choose from: <paramref name="pick"/> (a number of the room, from the house seed) takes one — every wall
        /// of one room asks with the same number.
        /// </summary>
        public int RoomLookOf(Stealth.Level.RoomType room, int pick = 0)
        {
            if (RoomLooks == null) return -1;
            int first = -1, count = 0;
            for (int i = 0; i < RoomLooks.Length; i++)
                if (RoomLooks[i].Room == room) { if (count++ == 0) first = i; }
            if (count <= 1) return first;
            int want = (int)((uint)pick % (uint)count);
            for (int i = 0; i < RoomLooks.Length; i++)
                if (RoomLooks[i].Room == room && want-- == 0) return i;
            return first;
        }

        /// <summary>A copy (the arrays shared until replaced): a house dresses itself on top of the style (<see cref="HouseLook"/>).</summary>
        public StyleGeometry Clone() => (StyleGeometry)MemberwiseClone();

        public bool HasArchitecture => CeilingFinish != null || Baseboard || Crown || WainscotHeight > 0f || RailHeight > 0f || Pipes || StripSpacing > 0f ||
                                       Doors != DoorTrim.None || Ceiling != CeilingKind.None || Floor != null || Wall != null ||
                                       (DecayDensity > 0f && (FloorDecay.Length > 0 || WallDecay.Length > 0)) || (PosterChance > 0f && Posters.Length > 0);
    }
}
