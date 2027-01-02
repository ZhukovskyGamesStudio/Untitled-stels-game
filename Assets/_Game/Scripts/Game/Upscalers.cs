using System;
using System.Linq;
using System.Reflection;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.Game
{
    /// <summary>
    /// The temporal upscalers of the smoothing setting (DLSS, FSR 2 — Unity's NVIDIA and AMD modules, 2026-12-04: the lit
    /// house is bound by the graphics card, and DLSS at quality took ~1 ms of its ~7.5 ms at 1440p, FSR 2 ~1.5 ms; scenario
    /// "gpu"): whether this machine has one, and switching URP to it. URP picks its upscaler once, when the pipeline is
    /// made, and offers no public way to ask whether one runs on this card or to set its quality: those go through its
    /// internal upscaling object, by name, and anything not found reads as "not here" — the choice then runs as TAA.
    /// Only in the player: in the editor the switch would be saved into the pipeline asset.
    /// </summary>
    public static class Upscalers
    {
        const string DlssId = "nvidia.dlss4", Fsr2Id = "amd.fsr2";

        static RenderPipeline s_Asked, s_Set;
        static bool s_Dlss, s_Fsr2;
        static string s_Id, s_Mode;

        static string IdOf(UpscalerKind kind) => kind == UpscalerKind.Dlss ? DlssId : kind == UpscalerKind.Fsr2 ? Fsr2Id : null;

        /// <summary>URP's upscaling object of the current pipeline (internal), or null.</summary>
        static object Upscaling() =>
            typeof(UniversalRenderPipeline).GetField("upscaling", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);

        /// <summary>Whether this machine runs the upscaler (asked once per pipeline).</summary>
        public static bool Has(UpscalerKind kind)
        {
            if (kind == UpscalerKind.None) return true;
            if (Application.isEditor) return false;
            var pipe = RenderPipelineManager.currentPipeline;
            if (pipe == null) return false;
            if (s_Asked != pipe)
            {
                s_Asked = pipe;
                s_Dlss = Runs(DlssId);
                s_Fsr2 = Runs(Fsr2Id);
            }
            return kind == UpscalerKind.Dlss ? s_Dlss : s_Fsr2;
        }

        static bool Runs(string id)
        {
            try
            {
                var upscaling = Upscaling();
                var upscaler = upscaling?.GetType().GetMethod("GetIUpscalerById")?.Invoke(upscaling, new object[] { id });
                return upscaler != null && upscaler.GetType().GetProperty("isSupportedOnDevice")?.GetValue(upscaler) is true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Puts URP's scaling to the choice (an effective one: <see cref="SmoothingRules.Effective"/>). Switching scaling on
        /// or off makes the pipeline anew (a frame without the upscaler); the upscaler and its mode are set on the new one.
        /// True — switched just now: the next frame has the new pipeline.
        /// </summary>
        public static bool Apply(Smoothing choice)
        {
            if (Application.isEditor || DevFlags.PinnedPicture) return false;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return false;
            var kind = SmoothingRules.Upscaler(choice);
            var scaling = kind == UpscalerKind.None ? ScalingMode.None : ScalingMode.Upscaling;
            if (asset.scalingMode != scaling) { asset.scalingMode = scaling; s_Set = null; return true; }
            if (kind == UpscalerKind.None) return false;
            if (RenderPipelineManager.currentPipeline is not UniversalRenderPipeline pipe) return false;
            string id = IdOf(kind), mode = SmoothingRules.UpscalerMode(choice);
            if (s_Set == pipe && s_Id == id && s_Mode == mode) return false;
            s_Set = pipe;
            s_Id = id;
            s_Mode = mode;
            if (!pipe.SetUpscaler(id)) { Debug.LogWarning($"[Picture] upscaler {id} is not registered"); return false; }
            SetMode(mode);
            Debug.Log($"[Picture] upscaler {pipe.activeUpscalerName}, {mode}");
            return false;
        }

        /// <summary>The active upscaler's quality mode (its options' enum property named …QualityMode), by the value's name.</summary>
        static void SetMode(string mode)
        {
            if (mode == null) return;
            try
            {
                var upscaling = Upscaling();
                var active = upscaling?.GetType().GetProperty("activeUpscaler")?.GetValue(upscaling);
                var options = active != null ? upscaling.GetType().GetMethod("GetGlobalOptions")?.Invoke(upscaling, new[] { active }) : null;
                var prop = options?.GetType().GetProperties().FirstOrDefault(p => p.PropertyType.IsEnum && p.CanWrite && p.Name.EndsWith("QualityMode", StringComparison.Ordinal));
                string name = prop != null ? Enum.GetNames(prop.PropertyType).FirstOrDefault(n => n.Equals(mode, StringComparison.OrdinalIgnoreCase)) : null;
                if (name == null) { Debug.LogWarning($"[Picture] no quality mode {mode} for the upscaler"); return; }
                prop.SetValue(options, Enum.Parse(prop.PropertyType, name));
            }
            catch (Exception e) { Debug.LogWarning($"[Picture] the upscaler's mode could not be set: {e.Message}"); }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Asked = default;
            s_Set = default;
            s_Dlss = default;
            s_Fsr2 = default;
            s_Id = default;
            s_Mode = default;
        }
    }
}
