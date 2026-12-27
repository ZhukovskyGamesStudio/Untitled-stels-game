using System;
using UnityEngine;

namespace Stealth.Configs
{
    public enum StyleTonemap { Neutral, Aces, None, AgX }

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
        [Tooltip("AgX only: contrast of its curve (URP default 1.193; 1.45 chosen 2026-12-13 — keeps the night's depth with soft lamp highlights)")]
        [Range(0.5f, 3f)] public float AgxContrast = 1.45f;
        [Tooltip("AgX only: what an 18 % grey comes out as (URP default 0.18)")]
        [Range(0.1f, 0.3f)] public float AgxMidGrey = 0.16f;
        public float BloomIntensity = 0.9f;
        public float BloomThreshold = 1f;
        [Range(0, 1)] public float BloomScatter = 0.7f;
        public Color BloomTint = Color.white;
        [Range(0, 1)] public float Vignette = 0.22f;
        public Color VignetteColor = Color.black;
        [Range(0, 1)] public float ChromaticAberration;
        [Range(0, 1)] public float FilmGrain;
        [Range(0, 1), Tooltip("Shiny and metal things mirror what is on the screen (0 = not at all). Nothing else is mirrored: a dark room stays dark")] public float Reflections;
        [Range(0, 2), Tooltip("Room bounce light: what a room's burning lamps leave on each surface after bouncing off its floor, walls and furniture, solved per room (1 = as the light really bounces; 0 = none). Takes the colours of the finishes, is shadowed by furniture, passes open doorways. A picture only")]
        public float RoomGI;
        [Tooltip("What furniture's screens and light panels light in their room (linear RGB: a surface standing at the screen). Picture only.")]
        public Color ScreenGlow = new(0.30f, 0.42f, 0.55f, 1f);
        [Tooltip("What the light in an open hatch's shaft gives a surface held over the hole, facing down (linear RGB): it goes round the room by the solved bounce, as far as the lid is open. Picture only.")]
        public Color ShaftGlow = new(2.2f, 1.35f, 0.59f, 1f);
        [Tooltip("Stops added to the exposure in a house (not underground): its rooms have the bounce light to fill them, so the lamps' direct light can be shown lower.")]
        public float HouseExposure = 0f;
        [Range(0, 3), Tooltip("The eye gets used to a dark room: how many stops at most the picture brightens where the room's own light is low (0 = never). A picture only: robots count lamps, the player is no easier to see.")]
        public float EyeAdapt = 1.8f;
        [Range(0, 3), Tooltip("The eye gets used to a bright room: how many stops at most the picture darkens where the room's own light is high (0 = never). A picture only.")]
        public float EyeStopDown = 0.7f;
        [Tooltip("The room light (mean solved light of the room, times RoomGI) shown at the style's own exposure: darker rooms brighten, lighter ones darken. 0.13 keeps the deepest lift (EyeAdapt) where the old onset-at-0.08 rule had it.")]
        public float EyePivot = 0.13f;
        [Range(1, 10), Tooltip("Scene stops per picture stop: how much of a room's difference in light the eye cancels (3.5: a room four stops darker shows a little over one stop darker; 1 = cancels nothing).")]
        public float EyeCompression = 3.5f;
        [Range(0.05f, 10), Tooltip("How fast the eye follows into a brighter room, per second of the remaining way (fast: light adaptation).")]
        public float EyeToBright = 3f;
        [Range(0.05f, 10), Tooltip("How fast the eye follows into a darker room, per second of the remaining way (slow: dark adaptation).")]
        public float EyeToDark = 0.6f;
        [Range(0f, 3f), Tooltip("How many stops at most the picture brightens in a room whose own lamps burn (EyeAdapt is for rooms without): a hall lit in pools keeps its pools and the dark between them — metered by its mean it read as dark and was lifted flat (play of 2026-12-15, the garage)")]
        public float EyeLiftLit = 0.35f;
        [Range(0f, 3f), Tooltip("A lit room in sight of a dark one (all round, whichever way one looks: the picture does not change as the head turns): how many stops brighter than from inside it may be shown. The eye used to the dark (EyeAdapt) otherwise showed it as a white hole (play of 2026-12-26, a dark corridor with a lit room at its end). A picture only.")]
        public float EyeGlare = 0.7f;
        [Range(0f, 3f), Tooltip("The same for a brighter room seen from 12 m and more: it alone is drawn darker, the eye's own room keeps its brightness. How many stops brighter than from inside it may be shown. A picture only.")]
        public float EyeGlareFar = 0.25f;
        [Tooltip("Surfaces are lit by the game's own shading and the ceiling panels light as rectangles, not points (SurfaceLighting.hlsl): highlights the shape of the lamp, glancing sheen on matt things. A picture only.")]
        public bool PanelLamps = true;
        [Range(0, 2), Tooltip("The rooms' own reflections: every room has a reflection probe, so gloss and metal mirror the room and not only what is on the screen (0 = none). A picture only.")]
        public float Probes;
        [Range(0, 1), Tooltip("Contact shadows: small things on a desk get a shadow where they touch, which the lamps' shadow maps are too coarse for (0 = none). A picture only.")]
        public float Contact;
        [Range(-1, 1)] public float LensDistortion;

        public StyleGrade Clone() => (StyleGrade)MemberwiseClone();
    }
}
