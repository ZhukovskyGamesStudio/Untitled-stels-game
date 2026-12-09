using System;
using UnityEngine;

namespace Stealth.Configs
{
    public enum StyleTonemap { Neutral, Aces, None }

    /// <summary>Colour grading on the URP post-processing volume.</summary>
    [Serializable]
    public class StyleGrade
    {
        [Tooltip("Exposure, stops")] public float Exposure = 0.1f;
        [Range(-100, 100)] public float Contrast = 8f;
        [Range(-100, 100)] public float Saturation;
        public Color ColorFilter = Color.white;
        [Range(-180, 180)] public float HueShift;
        [Tooltip("Split toning: colour of the shadows (grey = off)")] public Color SplitShadows = Color.grey;
        [Tooltip("Split toning: colour of the highlights (grey = off)")] public Color SplitHighlights = Color.grey;
        [Range(-100, 100)] public float SplitBalance;
        [Range(-100, 100)] public float Temperature;
        [Range(-100, 100)] public float Tint;
        public StyleTonemap Tonemap = StyleTonemap.Neutral;
        public float BloomIntensity = 0.9f;
        public float BloomThreshold = 1f;
        [Range(0, 1)] public float BloomScatter = 0.7f;
        public Color BloomTint = Color.white;
        [Range(0, 1)] public float Vignette = 0.22f;
        public Color VignetteColor = Color.black;
        [Range(0, 1)] public float ChromaticAberration;
        [Range(0, 1)] public float FilmGrain;
        [Range(0, 1), Tooltip("Shiny and metal things mirror what is on the screen (0 = not at all). Nothing else is mirrored: a dark room stays dark")] public float Reflections;
        [Range(0, 2), Tooltip("Bounced light: lit surfaces on the screen light what faces them — a ceiling over a lit floor, the underside of a desk (0 = none). A picture only; a dark room stays dark")]
        public float Bounce;
        [Range(0.5f, 6f), Tooltip("How far a surface throws its bounced light, metres")] public float BounceReach = 4.5f;
        [Range(0, 3), Tooltip("Room fill: the soft light a room's burning lamps leave in it after bouncing off its walls — shadows in a lit room are not black (0 = none). Never crosses a wall; a room with its lamps off gets nothing. A picture only")]
        public float RoomFill;
        [Range(0, 2), Tooltip("The rooms' own reflections: every room has a reflection probe, so gloss and metal mirror the room and not only what is on the screen (0 = none). A picture only.")]
        public float Probes;
        [Range(0, 1), Tooltip("Contact shadows: small things on a desk get a shadow where they touch, which the lamps' shadow maps are too coarse for (0 = none). A picture only.")]
        public float Contact;
        [Range(-1, 1)] public float LensDistortion;

        public StyleGrade Clone() => (StyleGrade)MemberwiseClone();
    }
}
