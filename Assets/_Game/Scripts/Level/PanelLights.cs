using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The ceiling lamp's two diffusers as numbers — what the fixtures' list (<see cref="LampFixtures"/>) and the bake take a
    /// lamp's face from where its own parts do not say — and the table the shader needs for the highlight of a rectangle
    /// (Resources/Lighting/LtcGgx, SurfaceLighting.hlsl).
    /// </summary>
    public static class PanelLights
    {
        /// <summary>
        /// The ceiling_lamp model's diffuser (Tools/Blender/generate_models.py; PanelLightsTests holds them to the prefab):
        /// half of its width (x) and depth (z), its face under the fixture's origin; the two panels' middles, along z.
        /// </summary>
        public const float HalfWidth = 0.58f, HalfDepth = 0.28f, FaceDrop = 0.08f, PanelOffset = 0.32f;

        static readonly int LtcId = Shader.PropertyToID("_StealthLtc");
        static Texture2D s_Ltc;
        static bool s_Bound;

        /// <summary>Hands the shader its table, once (asked with every pass of <see cref="LightBudget"/>).</summary>
        public static void Bind()
        {
            if (s_Bound) return;
            s_Bound = true;
            s_Ltc = Resources.Load<Texture2D>("Lighting/LtcGgx");
            if (s_Ltc != null) Shader.SetGlobalTexture(LtcId, s_Ltc);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Ltc = default;
            s_Bound = default;
        }
    }
}
