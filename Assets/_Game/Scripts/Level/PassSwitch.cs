using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.Level
{
    /// <summary>
    /// A full-screen pass of the renderer on or off by its feature's name: off, the frame skips the pass and its copy of the
    /// whole image — for a pass whose shader would only hand the image back unchanged (nothing to draw, strength 0), the
    /// picture is the same to the bit. Only in the player (in the editor the switch would be saved into the renderer
    /// asset) and not while a measurement pins the passes.
    /// </summary>
    public static class PassSwitch
    {
        static readonly Dictionary<string, ScriptableRendererFeature> s_Found = new();

        /// <summary>Turns the feature named <paramref name="name"/> on or off (nothing if no renderer has it).</summary>
        public static void Set(string name, bool on)
        {
            if (Application.isEditor || Stealth.Game.DevFlags.PinnedPasses) return;
            if (!s_Found.TryGetValue(name, out var feature))
            {
                feature = null;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                    foreach (var data in asset.rendererDataList)
                    {
                        if (data == null) continue;
                        foreach (var f in data.rendererFeatures)
                            if (f != null && f.name == name) feature = f;
                    }
                s_Found[name] = feature;
            }
            if (feature != null && feature.isActive != on) feature.SetActive(on);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Found.Clear();
    }
}
