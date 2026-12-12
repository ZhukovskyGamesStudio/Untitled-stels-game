using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>How a house's colours differ from the style's: added to its grade (nothing: zero, white).</summary>
    [Serializable]
    public class HouseGrade
    {
        [Tooltip("Stops brighter or darker")] public float Exposure;
        public float Contrast;
        public float Saturation;
        [Tooltip("Warmer (+) or colder (−)")] public float Temperature;
        [Tooltip("Towards magenta (+) or green (−)")] public float Tint;
        [Tooltip("Multiplies the style's filter")] public Color ColorFilter = Color.white;
        [Tooltip("The shadows' colour, and how much of it (0 = the style's own)")] public Color SplitShadows = Color.grey;
        [Tooltip("The highlights' colour")] public Color SplitHighlights = Color.grey;
        [Range(0, 1)] public float Split;
        public float FilmGrain;
        public float Vignette;

        /// <summary>The style's grade in this house (pure): <paramref name="share"/> of the difference (0 underground … 1 in the house).</summary>
        public StyleGrade Over(StyleGrade style, float share)
        {
            var g = style.Clone();
            g.Exposure += Exposure * share;
            g.Contrast = Mathf.Clamp(g.Contrast + Contrast * share, -100f, 100f);
            g.Saturation = Mathf.Clamp(g.Saturation + Saturation * share, -100f, 100f);
            g.Temperature = Mathf.Clamp(g.Temperature + Temperature * share, -100f, 100f);
            g.Tint = Mathf.Clamp(g.Tint + Tint * share, -100f, 100f);
            g.ColorFilter *= Color.Lerp(Color.white, ColorFilter, share);
            g.SplitShadows = Color.Lerp(g.SplitShadows, SplitShadows, Split * share);
            g.SplitHighlights = Color.Lerp(g.SplitHighlights, SplitHighlights, Split * share);
            g.FilmGrain = Mathf.Clamp01(g.FilmGrain + FilmGrain * share);
            g.Vignette = Mathf.Clamp01(g.Vignette + Vignette * share);
            return g;
        }
    }
}
