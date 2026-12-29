using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>A kind of room with a floor of its own in a style (<see cref="StyleGeometry.RoomFloors"/>).</summary>
    [Serializable]
    public struct RoomFloor
    {
        public Stealth.Level.RoomType Room;
        public Material Material;
        [Tooltip("Metres covered by one repeat of its texture")] public float Tile;
    }

    /// <summary>
    /// A kind of room dressed its own way in a style (<see cref="StyleGeometry.RoomLooks"/>): tiles up to some height in the
    /// restrooms and the kitchen, padding in the gym, paint instead of the style's wallpaper, a plain or acoustic ceiling.
    /// </summary>
    [Serializable]
    public struct RoomLook
    {
        public Stealth.Level.RoomType Room;
        [Tooltip("The walls' finish (null = the style's)")] public Material Wall;
        [Tooltip("Metres covered by one repeat of its texture")] public float WallTile;
        [Tooltip("From the floor up to LowerHeight: tiles, padding (null = none)")] public Material Lower;
        public float LowerTile;
        [SerializeField] internal float LowerHeight;
        [Tooltip("No panels and chair rail of the style (and no skirting under tiles): plain walls")] [SerializeField] internal bool Plain;
        [Tooltip("A ceiling of its own (null = the style's); the style's beams or coffers are left out there")] public Material Ceiling;
        public float CeilingTile;
    }

    /// <summary>One of the accents a house may have (<see cref="HouseLook.Accents"/>): its guard band and its rails.</summary>
    [Serializable]
    public struct HouseAccent
    {
        [Tooltip("In place of the first accent's band, wherever a room's look has it")] public Material Band;
        [Tooltip("Metres covered by one repeat of its texture")] public float BandTile;
        [Tooltip("The rails on the bands and the corridors' handrail")] public Material Rail;
    }
}
