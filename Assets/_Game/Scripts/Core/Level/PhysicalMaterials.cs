using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Measured values the materials are held to (pure): how much light a clean metal reflects head on, and how dark or
    /// light a thing that is not a metal can be. A metal's whole look is that reflectance — picked by eye, steel came out
    /// as grey paint (0.40 where the measured is 0.56–0.67). The numbers are linear RGB from the published tables
    /// (Lagarde 2011, "Feeding a physically based shading model"; Hoffman's course notes as Unreal's documentation and
    /// LearnOpenGL give them; physicallybased.info for the alloys); the sources differ by up to 0.1 a channel on some
    /// metals (other samples), so the third decimal means nothing.
    /// </summary>
    public static class PhysicalMaterials
    {
        /// <summary>Iron and plain steel.</summary>
        public static readonly Color Iron = new(0.56f, 0.57f, 0.58f);
        /// <summary>Stainless steel: sinks, trolleys, handles, appliance fronts.</summary>
        public static readonly Color Stainless = new(0.67f, 0.64f, 0.60f);
        /// <summary>Chromium (plating).</summary>
        public static readonly Color Chromium = new(0.55f, 0.56f, 0.55f);
        public static readonly Color Aluminium = new(0.91f, 0.92f, 0.92f);
        public static readonly Color Copper = new(0.96f, 0.64f, 0.54f);
        public static readonly Color Gold = new(1.00f, 0.77f, 0.34f);
        public static readonly Color Brass = new(0.91f, 0.78f, 0.42f);

        /// <summary>
        /// The darkest and the lightest a thing that is not a metal is (linear luminance): coal and black rubber reflect about
        /// 2–4 %, fresh snow and the whitest paint 80–90 %. Darker swallows the light and its bounce, lighter gives back
        /// more than it got.
        /// </summary>
        public const float DarkestAlbedo = 0.02f, LightestAlbedo = 0.85f;

        /// <summary>
        /// The grey our own surface textures are neutral round (sRGB): a material's colour is divided by it, so that
        /// colour × texture comes out as the colour (AssetBuilder.SetSurface).
        /// </summary>
        public const float NeutralTexture = 0.86f;

        /// <summary>The grey a steel part is painted by default (B6BABC), linear luminance: such a part is stainless steel.</summary>
        const float UsualSteel = 0.487f;
        /// <summary>The darkest grey a steel part is painted (a duct, a zip): plain iron.</summary>
        const float DarkSteel = 0.25f;
        /// <summary>The brightest (a tap, a latch): polished, a tenth over the stainless.</summary>
        const float BrightSteel = 0.66f, Polished = 1.1f;
        /// <summary>
        /// Less saturated than this (HSV, as painted) a metal is a grey one; yellower than <see cref="CopperHue"/> it is brass,
        /// or gold when painted a full-bright saturated yellow (the vault's bars, a necklace: value 1 — a brass key is 0.86).
        /// </summary>
        const float ColouredMetal = 0.15f, CopperHue = 30f / 360f, GoldSaturation = 0.6f, GoldValue = 0.93f;

        /// <summary>
        /// How smooth a clean finish is (Unity smoothness, 1 − perceptual roughness), from its matt end to its glossy end,
        /// by the gloss its makers publish (gloss units at 60°: MPI's paint levels G1–G7, flooring and laminate data
        /// sheets, powder coat classes) — habit makes "matt" walls and floors 0.2–0.5, which only a true flat ceiling paint
        /// is. Gloss units to roughness is our own estimate (a glossmeter simulated over a GGX surface:
        /// research_notes/Physically accurate interior lighting/interior_material_values.md), good to about ±0.05; tile,
        /// terrazzo and lacquered wood have no data sheet behind them (by the class of gloss they are sold as).
        /// </summary>
        public static bool Sheen(string finish, out float matt, out float glossy)
        {
            (matt, glossy) = finish switch
            {
                "ceiling_paint" or "plaster_ceiling" => (0.40f, 0.55f), // flat, G1: ≤ 5 GU
                "wallpaint" => (0.50f, 0.75f),          // velvet G2 (≤ 10 GU) to eggshell G3 (10–25 GU); scrubbable satin G4 is 0.71–0.79
                "block_painted" => (0.55f, 0.75f),      // the same paints on block
                "vinyl" => (0.59f, 0.90f),              // sheet floor: the factory's matt wear layer (6–30 GU) to buffed polish (60–78 GU)
                "tile_floor" => (0.60f, 0.75f),         // matt porcelain
                "terrazzo" => (0.65f, 0.85f),           // honed to polished
                "powdercoat" => (0.73f, 0.90f),         // matt (20–39 GU) to semi-gloss (63–79 GU)
                "laminate" => (0.54f, 0.85f),           // a worktop's fine matt (4–14 GU), standard 0.65 (10 GU), textured gloss (42–55 GU)
                "gloss" => (0.88f, 0.95f),              // gloss enamel G6–G7: 70–85 GU and over
                "wood" or "oak" => (0.62f, 0.80f),      // lacquered: satin to semi-gloss
                _ => (0f, 0f),
            };
            return glossy > 0f;
        }

        /// <summary>The finish's smoothness <paramref name="share"/> of the way from its matt end (0) to its glossy end (1); 0 where nothing is known of it.</summary>
        public static float Sheen(string finish, float share) => Sheen(finish, out float matt, out float glossy) ? Mathf.Lerp(matt, glossy, Mathf.Clamp01(share)) : 0f;

        public static float Luminance(Color linear) => 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;

        /// <summary>
        /// What the metal that a part was painted as (<paramref name="painted"/>, the colour picked by eye) reflects head
        /// on, linear: a reddish one copper, a yellow one brass or — saturated — gold; a grey one steel, from plain iron
        /// for the darkest to polished stainless for the brightest (the parts keep their order, inside what real steels span).
        /// </summary>
        public static Color MetalF0(Color painted)
        {
            Color.RGBToHSV(painted, out float hue, out float saturation, out float value);
            Color f0;
            if (saturation >= ColouredMetal && (hue < 0.2f || hue > 0.95f))
                f0 = hue < CopperHue || hue > 0.95f ? Copper : saturation >= GoldSaturation && value >= GoldValue ? Gold : Brass;
            else
            {
                float luma = Luminance(painted.linear);
                f0 = luma <= UsualSteel
                    ? Color.Lerp(Iron, Stainless, Mathf.InverseLerp(DarkSteel, UsualSteel, luma))
                    : Stainless * Mathf.Lerp(1f, Polished, Mathf.InverseLerp(UsualSteel, BrightSteel, luma));
            }
            f0.a = painted.a;
            return f0;
        }

        /// <summary>The colour to paint a metal part (as picked, sRGB) so that it reflects what <see cref="MetalF0"/> says.</summary>
        public static Color Metal(Color painted) => MetalF0(painted).gamma;

        /// <summary>
        /// A colour for a thing that is not a metal (as picked, sRGB), its hue kept and its luminance inside
        /// <see cref="DarkestAlbedo"/>..<see cref="LightestAlbedo"/>.
        /// </summary>
        public static Color Albedo(Color painted)
        {
            var linear = painted.linear;
            float luma = Luminance(linear);
            if (luma >= DarkestAlbedo && luma <= LightestAlbedo) return painted;
            Color to;
            if (luma < 1e-4f) to = new Color(DarkestAlbedo, DarkestAlbedo, DarkestAlbedo);
            else
            {
                // (no channel leaves 0..1: lifted to 0.02 the purest blue is 0.28, and a colour is only ever lowered from above)
                float k = Mathf.Clamp(luma, DarkestAlbedo, LightestAlbedo) / luma;
                to = new Color(linear.r * k, linear.g * k, linear.b * k);
            }
            to = to.gamma;
            to.a = painted.a;
            return to;
        }
    }
}
