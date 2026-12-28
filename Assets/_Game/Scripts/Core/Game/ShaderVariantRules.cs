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
        public const string Version = "2";

        /// <summary>
        /// The two fog curves the game never sets: its fog is exponential squared (GameManager.ApplyAtmosphere, the scene
        /// as SceneBuilder saves it).
        /// </summary>
        public const string FogLinear = "FOG_LINEAR", FogExp = "FOG_EXP";

        /// <summary>
        /// The game's fog curve. It is on in every frame: the fog is never switched off, a dev scenario's clear air is
        /// the same fog with no density (DevFlags.ClearAir).
        /// </summary>
        public const string FogExp2 = "FOG_EXP2";

        /// <summary>
        /// The shaders whose variants without fog are dropped: the game's own, where the build's time goes. The
        /// pipeline's and the engine's keep theirs.
        /// </summary>
        public const string Own = "Stealth/";

        public static bool IsOwn(string shader) => shader != null && shader.StartsWith(Own, System.StringComparison.Ordinal);

        /// <summary>
        /// The variant with these fog keywords on is compiled. <paramref name="sameWithFog"/>: the pass also has this
        /// very variant with the game's fog — a variant without fog is dropped only then, so a pass that knows no fog
        /// (depth, shadows) keeps everything, and should a frame ever ask for a dropped one, the player's nearest is
        /// the same shader with the fog on.
        /// </summary>
        public static bool Built(string shader, bool fogLinear, bool fogExp, bool fogExp2, bool sameWithFog)
            => !fogLinear && !fogExp && (fogExp2 || !sameWithFog || !IsOwn(shader));
    }
}
