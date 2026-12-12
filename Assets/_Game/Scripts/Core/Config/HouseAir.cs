using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>How a house's air and light differ from the style's: multiplied onto them (nothing: one, white).</summary>
    [Serializable]
    public class HouseAir
    {
        [Tooltip("The fill in the shadows: its colour and strength")] [SerializeField] internal Color AmbientTint = Color.white;
        public float Ambient = 1f;
        [Tooltip("The haze indoors: its colour, how much of it (0 = the style's own), how thick")] [SerializeField] internal Color Fog = Color.black;
        [Range(0, 1)] [SerializeField] internal float FogColor;
        [SerializeField] internal float FogDensity = 1f;
        [Tooltip("How bright the lamps look (the picture only)")] public float LightScale = 1f;
        [Tooltip("How bright the lamps' diffusers look")] public float LampGlow = 1f;

        /// <summary>The style's air in this house (pure).</summary>
        public StyleWorld Over(StyleWorld style)
        {
            var w = style.Clone();
            w.Ambient = new Color(w.Ambient.r * AmbientTint.r * Ambient, w.Ambient.g * AmbientTint.g * Ambient, w.Ambient.b * AmbientTint.b * Ambient, w.Ambient.a);
            w.IndoorFog = Color.Lerp(w.IndoorFog, Fog, FogColor);
            w.IndoorFogDensity *= FogDensity;
            w.LightScale *= LightScale;
            w.LampGlow *= LampGlow;
            return w;
        }
    }
}
