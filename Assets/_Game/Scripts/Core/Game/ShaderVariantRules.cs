namespace Stealth.Game
{
    /// <summary>
    /// Which shader variants a build compiles (pure, unit tested). A shader is compiled once for every combination of its
    /// keywords the build's stripping leaves, and the lit shaders took 82 minutes of a player build (2026-12-24: 192
    /// variants of Stealth/Surface, 96 of Stealth/Lit, 384 of Stealth/Skin, the slowest 14.5 minutes each). Only what no
    /// frame of the game can ask for is dropped here — a variant that is missing is not an error: the player silently
    /// draws with the nearest one it has. What the lights, cameras and materials of a frame decide (cookies, soft
    /// shadows, screen-space passes, the sun's shadow, a matt material) stays in every combination; what the pipeline's
    /// settings rule out URP's own stripping has already dropped.
    /// </summary>
    public static class ShaderVariantRules
    {
        /// <summary>
        /// Changed with the rules: builds keep compiled shaders, and a build made under other rules must make them again
        /// (the content's stamps carry it).
        /// </summary>
        public const string Version = "1";

        /// <summary>
        /// The two fog curves the game never sets: its fog is exponential squared (GameManager.ApplyAtmosphere, the scene
        /// as SceneBuilder saves it) or, in dev scenarios, off.
        /// </summary>
        public const string FogLinear = "FOG_LINEAR", FogExp = "FOG_EXP";

        /// <summary>The variant with these keywords on is compiled.</summary>
        public static bool Built(bool fogLinear, bool fogExp) => !fogLinear && !fogExp;
    }
}
