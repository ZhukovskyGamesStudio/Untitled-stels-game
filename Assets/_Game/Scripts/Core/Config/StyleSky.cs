using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// The outside at one time of day: the one light in the sky (the scene's directional light — the sun or the moon),
    /// the gas and the panorama above it, and what a window gives its room. A picture only: robots count the light in
    /// the sky as the game set it at either time.
    /// </summary>
    [Serializable]
    public class StyleSky
    {
        [Tooltip("The colour of the light in the sky: the sun through the gas by day, the moon by night")]
        public Color SunColor = Color.white;
        [Tooltip("How much brighter the picture draws the light in the sky than robots count it: its patches on the floor read as light, the player in them is no easier to see")]
        public float SunShown = 1f;
        [Tooltip("The colour of the gas round the house (unlit: as bright as it looks)")]
        public Color GasFog = new(0.33f, 0.37f, 0.3f);
        [Tooltip("The panorama above the gas at this time (empty = the style's Sky)")]
        public Cubemap Sky;
        [Tooltip("How bright the panorama looks at this time, times the style's SkyExposure")]
        public float SkyExposure = 1f;
        [Tooltip("What a window gives its room: the outside behind the blinds, as bright (linear red, green, blue) as it lights a surface standing in the window; black = none. Soft, part of the room bounce light (needs RoomGI): a wall stops it. Robots do not see by it")]
        public Color WindowGlow = Color.black;

        /// <summary>Night: a cold dim moon, dark gas — the lamps of the yard and the rooms are what is seen.</summary>
        public static StyleSky OfNight() => new()
        {
            SunColor = new Color(0.70f, 0.80f, 1f), SunShown = 1.6f, // (cool and desaturated: silvery, not film blue — research_notes/low-sun-moon.md)
            GasFog = new Color(0.040f, 0.055f, 0.038f), SkyExposure = 1f,
            WindowGlow = new Color(0.10f, 0.11f, 0.13f, 1f),
        };

        /// <summary>Day: a low sun through the gas, the gas itself bright, daylight in the windows.</summary>
        public static StyleSky OfDay() => new()
        {
            SunColor = new Color(1f, 0.86f, 0.66f), SunShown = 7f,
            GasFog = new Color(0.32f, 0.44f, 0.29f), SkyExposure = 0.8f,
            WindowGlow = new Color(0.4f, 0.37f, 0.31f, 1f), // (0.84 until 2026-12-12: twice what the sky outside draws at - rooms with a window washed out to white)
        };
    }
}
