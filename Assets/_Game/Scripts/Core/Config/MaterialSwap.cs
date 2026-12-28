using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// The light of one kind of house's ceiling lamps: their colour temperature and the tint of their tubes, and the rooms
    /// whose lamps are another kind (a warm ward in a cool hospital, the sodium hall of a warehouse). Picture only: the lamps
    /// keep their brightness, robots see the same (<see cref="RoomLighting.Unified"/>). Values follow real practice
    /// (research_notes/per-house-look.md: EN 12464-1, vendor guides).
    /// </summary>
    [Serializable]
    public class HouseLight
    {
        [Tooltip("Colour temperature of the house's lamps, kelvin (0: the game's one lamp white, Perception → LampWhite)")]
        [SerializeField] internal float Kelvin;
        [Tooltip("Off the white toward green (+) or magenta (−), Duv × 1000: old fluorescent tubes +3…+6; past ±10 it reads as a grade, not a lamp")]
        public float Tint;
        [Tooltip("Rooms whose lamps are another kind than the house's")]
        public RoomLamp[] Rooms = new RoomLamp[0];
        [Tooltip("The colour temperature the eye is adapted to inside this house, kelvin: tubes of it draw white, warmer rooms warm, colder ones blue. 0: the game's (Perception → LampAdapted). A house lit by tubes colder than the game's (a hospital's, 5000 K against 4500, until 2026-12-22) drew every lamp short of red, and its wood and cream grey")]
        [SerializeField] internal float Adapted;

        /// <summary>The colour temperature the eye is adapted to in this house: its own, or <paramref name="games"/> where it names none.</summary>
        public float AdaptedOr(float games) => Adapted > 0f ? Adapted : games;

        /// <summary>The kelvin and tint (Duv × 1000) of the lamps of <paramref name="room"/> in this house (kelvin 0: no say).</summary>
        public (float kelvin, float tint) Of(RoomType room)
        {
            if (Rooms != null)
                foreach (var r in Rooms)
                    if (r.Room == room && r.Kelvin > 0f) return (r.Kelvin, r.Tint);
            return (Kelvin, Tint);
        }
    }

    /// <summary>The lamps of one kind of room in a house: their colour temperature and tint.</summary>
    [Serializable]
    public struct RoomLamp
    {
        public RoomType Room;
        [Tooltip("Kelvin")] [SerializeField] internal float Kelvin;
        [Tooltip("Duv × 1000 (+ green, − magenta)")] public float Tint;
    }

    /// <summary>One material for another.</summary>
    [Serializable]
    public struct MaterialSwap
    {
        [Tooltip("The material the models carry (Art/Materials)")] public Material From;
        public Material To;
    }
}
