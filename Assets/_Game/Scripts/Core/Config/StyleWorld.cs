using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>The air: ambient light and the fog (the gas keeps its density — it is gameplay).</summary>
    [Serializable]
    public class StyleWorld
    {
        [Tooltip("Ambient light (black = night, only the lamps light)")] public Color Ambient = Color.black;
        public Color IndoorFog = new(0.012f, 0.014f, 0.02f);
        public float IndoorFogDensity = 0.03f;
        public Color GasFog = new(0.33f, 0.37f, 0.3f);
        [Tooltip("How bright lamps look (1 = as they are). Visual only: robots still see the real light")]
        public float LightScale = 1f;
        [Tooltip("Unused since 2026-12-12: a ceiling lamp's face is as bright as the light it gives (LightMath.FaceGlow)")]
        public float LampGlow = 1f;
        [Tooltip("The soft look of a ceiling lamp (0 = none: a flat glowing panel): a hot middle on each diffuser fading to its edges, and a pool of light on the ceiling round the fixture, fading out. 1 = full. Visual only (no light is cast)")]
        public float CeilingGlow;
        [Tooltip("A ceiling lamp gathers its light under itself (0 = it shines as much sideways as down: an even room; 1 = a pool of light under each lamp, the walls and the corners between lamps dimmer). Visual only: robots still see the real, even light — keep LightScale so that what is under a lamp is not much brighter than it is for them")]
        public float LampPool;
        [Range(0, 1), Tooltip("How worn the rooms' finishes are — walls, floors, ceilings, trims of the style kit: marks where hands reach, scuffs, dirt in the corners (0 = clean, as a drawn style keeps them; 1 = as a kept house). Visual only")]
        public float FinishWear;
        [Range(0f, 0.15f), Tooltip("No two pieces of furniture alike: each piece a little lighter or darker (the darker a little warmer), up to this share of its lightness (0 = all alike). Visual only")]
        public float PieceVary = 0.04f;
        [Tooltip("A faint light round the player's own eyes, its strength (0 = none): what is right before the player — the inside of a drawer, a corner in his own shadow — is never pitch black. Only its owner sees it; robots do not (visual only)")]
        public float EyeGlow;
        [Tooltip("How far the light round the eyes reaches, metres")]
        public float EyeGlowRange = 2.2f;
        [Tooltip("Under the ground (the sewer, the basement) the lamps look this many times brighter than LightScale makes them: a style with a low exposure for its rooms keeps its tunnels lit. Visual only")]
        public float UndergroundLights = 1f;

        [Header("Outside (visual only: the gas in the air still hurts where it did)")]
        [Tooltip("The world outside: a latitude-longitude panorama imported as a cubemap, seen above the gas (doors, windows). Empty = no sky")]
        public Cubemap Sky;
        [Tooltip("How bright the sky looks")] public float SkyExposure = 1f;
        [Tooltip("How thick the gas looks where it is full, per metre (0.03: half gone ~25 m into it; 1.6: nothing seen 2 m into it)")]
        public float GasDensity = 0.14f;
        [Tooltip("How far the sky panorama is, metres: the gas between the eye and it veils it (shorter = the world outside shows more)")]
        public float SkyDistance = 70f;
        [Tooltip("Metres from the outer walls over which the gas thickens from none to full (it looks pushed away from the house)")]
        public float GasClear = 10f;
        [Tooltip("Height above the ground the gas stays full, metres")] public float GasLayer = 8f;
        [Tooltip("Above that it thins out over this many metres (exponentially): the sky shows overhead and from upper floors")]
        public float GasFalloff = 4f;

        [Header("The sky by the time the house is visited at (HouseWeather; visual only)")]
        public StyleSky Night = StyleSky.OfNight();
        public StyleSky Day = StyleSky.OfDay();

        /// <summary>What stands over the house at <paramref name="time"/>.</summary>
        public StyleSky SkyAt(Stealth.Level.DayTime time) => time == Stealth.Level.DayTime.Day ? Day : Night;

        public StyleWorld Clone() => (StyleWorld)MemberwiseClone();
    }
}
