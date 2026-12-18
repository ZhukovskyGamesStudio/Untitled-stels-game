using System.Collections.Generic;
using Stealth.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.Level
{
    /// <summary>
    /// The see-through passes (the renderer's RenderObjects features on the x-ray layers: marked robots and players calling
    /// for help, marked things, Linus in a duct and on his way to a call) run only while something is on their layer. Each
    /// pass with nothing on its layer still built a renderer list and a render-graph pass for every camera (the player's,
    /// every feed camera, every probe face) — 16 of them, every frame. Whoever puts renderers on such a layer says so here
    /// (<see cref="Use"/>), in the same frame, before the cameras render; a pass switched off draws exactly what it drew:
    /// nothing. Only in the player — in the editor the switch would be saved into the renderer asset.
    /// </summary>
    public static class XrayPasses
    {
        /// <summary>The layers whose passes are switched (marked, marked things, Linus in a duct, Linus called).</summary>
        static readonly int[] Layers = { Stealth.Enemies.Detector.XrayLayer, MarkedThings.XrayLayer, StorageBotRules.XrayLayer, StorageBotRules.CalledLayer };

        /// <summary>Who has renderers on each layer now.</summary>
        static readonly Dictionary<int, HashSet<Object>> s_Users = new();

        static readonly List<(ScriptableRendererFeature feature, int mask)> s_Passes = new();
        static readonly List<Object> s_Gone = new();
        static bool s_Looked;

        /// <summary><paramref name="owner"/> has (or no longer has) renderers on <paramref name="layer"/> (any other layer is ignored).</summary>
        public static void Use(Object owner, int layer, bool on)
        {
            if (owner is null || System.Array.IndexOf(Layers, layer) < 0) return;
            if (!s_Users.TryGetValue(layer, out var set)) s_Users[layer] = set = new HashSet<Object>();
            if (on) set.Add(owner); else set.Remove(owner);
        }

        /// <summary>Whether anyone has renderers on <paramref name="layer"/> (owners destroyed since are dropped: their renderers went with them).</summary>
        public static bool InUse(int layer)
        {
            if (!s_Users.TryGetValue(layer, out var set) || set.Count == 0) return false;
            s_Gone.Clear();
            foreach (var o in set) if (o == null) s_Gone.Add(o);
            foreach (var o in s_Gone) set.Remove(o);
            return set.Count > 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            s_Users.Clear();
            s_Passes.Clear();
            s_Looked = false;
            RenderPipelineManager.beginContextRendering -= Apply;
            RenderPipelineManager.beginContextRendering += Apply;
            s_Gone.Clear();
        }

        static void Apply(ScriptableRenderContext context, List<Camera> cameras) => Refresh();

        /// <summary>
        /// For one camera (between its begin and end of rendering): every see-through pass off (true) — the live mirror
        /// films the marked as they are, not their outlines through walls — then as before (false).
        /// </summary>
        public static void Hold(bool off)
        {
            if (!Application.isPlaying || Application.isEditor || DevFlags.PinnedPasses) return;
            if (!off) { Refresh(); return; }
            if (!s_Looked) Find();
            foreach (var (feature, _) in s_Passes) if (feature.isActive) feature.SetActive(false);
        }

        static void Refresh()
        {
            if (!Application.isPlaying || Application.isEditor || DevFlags.PinnedPasses) return;
            if (!s_Looked) Find();
            foreach (var (feature, mask) in s_Passes)
            {
                bool on = false;
                foreach (int layer in Layers)
                    if ((mask & (1 << layer)) != 0 && InUse(layer)) { on = true; break; }
                if (feature.isActive != on) feature.SetActive(on);
            }
        }

        /// <summary>The RenderObjects features that draw only x-ray layers (by their own layer filter, not by name).</summary>
        static void Find()
        {
            s_Looked = true;
            int all = 0;
            foreach (int layer in Layers) all |= 1 << layer;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return;
            foreach (var data in asset.rendererDataList)
            {
                if (data == null) continue;
                foreach (var f in data.rendererFeatures)
                {
                    if (f is not RenderObjects objects) continue;
                    int mask = objects.settings.filterSettings.LayerMask;
                    // (only passes of the x-ray layers alone, active in the asset: WorldText and anything else are left as they are)
                    if (mask == 0 || (mask & ~all) != 0 || !f.isActive) continue;
                    s_Passes.Add((f, mask));
                }
            }
        }
    }
}
