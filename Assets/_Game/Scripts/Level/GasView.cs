using Stealth.Configs;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How the gas outside the house looks (visual only: the gas damage, GasExposure, still hurts wherever it did).
    /// The gas is a field in the world, drawn by the gas pass (Art/Shaders/GasFog.shader, before post-processing): none at
    /// the outer walls, thickening linearly to full <see cref="StyleWorld.GasClear"/> metres out, a layer over the ground
    /// that thins out with height — so the sky panorama (<see cref="StyleWorld.Sky"/>) shows above it, through doors and
    /// windows (real holes with glass, WallBuilder.Wall). The same density in C# is here for the tests.
    /// </summary>
    public static class GasView
    {
        static readonly int On = Shader.PropertyToID("_GasOn");
        static readonly int Box = Shader.PropertyToID("_GasBox");
        static readonly int Params = Shader.PropertyToID("_GasParams");
        static readonly int Colour = Shader.PropertyToID("_GasColor");
        static readonly int SkyTex = Shader.PropertyToID("_GasSky");
        static readonly int SkyParams = Shader.PropertyToID("_GasSkyParams");

        /// <summary>The house's footprint the gas keeps away from: centre and half size on the ground (x, z).</summary>
        public static Vector4 BoxOf(LevelLayout l)
        {
            var b = l.BuildingBounds;
            return new Vector4(b.center.x, b.center.z, b.extents.x, b.extents.z);
        }

        /// <summary>Gas density at a point (per metre; pure): the same formula as GasCommon.hlsl.</summary>
        public static float Density(Vector3 p, Vector4 box, StyleWorld w, float groundY = 0f)
        {
            float qx = Mathf.Max(Mathf.Abs(p.x - box.x) - box.z, 0f);
            float qz = Mathf.Max(Mathf.Abs(p.z - box.y) - box.w, 0f);
            float ramp = Mathf.Clamp01(Mathf.Sqrt(qx * qx + qz * qz) / Mathf.Max(w.GasClear, 0.01f));
            if (p.y < groundY + LevelLayout.Underground) return 0f; // underground: the basement's tunnels, the sewer
            float above = Mathf.Max(p.y - groundY - w.GasLayer, 0f);
            return w.GasDensity * ramp * Mathf.Exp(-above / Mathf.Max(w.GasFalloff, 0.01f));
        }

        /// <summary>The gas and the sky around this house, for this frame; <paramref name="cameraInside"/>: windows show the outside.</summary>
        public static void Show(LevelLayout l, StyleWorld w, bool cameraInside)
        {
            SetPass(true);
            SetOn(1);
            // called every frame: a global is written only when its value is new (each one written afresh after a reset)
            SetVector(Box, BoxOf(l), ref s_Box);
            SetVector(Params, new Vector4(w.GasDensity, w.GasClear, w.GasLayer, w.GasFalloff), ref s_Params);
            var c = w.GasFog;
            SetVector(Colour, new Vector4(c.r, c.g, c.b, l.BuildingBounds.min.y), ref s_Colour);
            if (w.Sky != null && w.Sky != s_Sky)
            {
                Shader.SetGlobalTexture(SkyTex, w.Sky);
                s_Sky = w.Sky;
            }
            SetVector(SkyParams, new Vector4(w.Sky != null ? w.SkyExposure : 0f, cameraInside ? 1f : 0f, w.SkyDistance, 0f), ref s_SkyParams);
        }

        static void SetOn(int on)
        {
            if (s_On == on) return;
            s_On = on;
            Shader.SetGlobalFloat(On, on);
        }

        static void SetVector(int id, Vector4 value, ref Vector4? last)
        {
            if (last is { } was && was.Equals(value)) return; // (Equals: exact, == is approximate)
            last = value;
            Shader.SetGlobalVector(id, value);
        }

        /// <summary>No house (the menu, the sewer): no gas and no sky — the pass is switched off (it would only copy the image).</summary>
        public static void Hide()
        {
            SetOn(0);
            SetPass(false);
        }

        static ScriptableRendererFeature s_Pass;
        static bool s_Looked;
        // what the globals were last set to (-1 / null: not yet this Play)
        static int s_On = -1;
        static Vector4? s_Box, s_Params, s_Colour, s_SkyParams;
        static Cubemap s_Sky;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            s_Pass = null;
            s_Looked = false;
            s_On = -1;
            s_Box = s_Params = s_Colour = s_SkyParams = null;
            s_Sky = null;
        }

        /// <summary>
        /// The renderer's "GasFog" feature on or off: off, the frame skips its full-screen pass and its copy of the image
        /// (with _GasOn 0 it drew the image unchanged). Only in the player — in the editor the switch would be saved into
        /// the renderer asset — and not while a measurement pins the passes.
        /// </summary>
        static void SetPass(bool on)
        {
            if (Application.isEditor || Stealth.Game.DevFlags.PinnedPasses) return;
            if (!s_Looked)
            {
                s_Looked = true;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                    foreach (var data in asset.rendererDataList)
                    {
                        if (data == null) continue;
                        foreach (var f in data.rendererFeatures)
                            if (f != null && f.name == "GasFog") s_Pass = f;
                    }
            }
            if (s_Pass != null && s_Pass.isActive != on) s_Pass.SetActive(on);
        }
    }
}
