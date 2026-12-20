using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.Level
{
    /// <summary>
    /// What is drawn through walls (marked robots and players calling for help, marked things, Linus in a duct and on his
    /// way to a call): its renderers carry a rendering-layer bit of their look (<see cref="MaskOf"/>), and the renderer's
    /// RenderObjects features draw each bit again where a wall hides it. Only the picture knows of it: a renderer's object
    /// layer (physics, culling masks, the shadow cache) is never touched, so nothing has to be put back. A renderer marked
    /// twice wears the stronger look. Never in a reflection — a room's probe and the live mirror see things as they are.
    /// <para>The passes run only while something wears their look: each with nothing to draw still built a renderer list and
    /// a render-graph pass for every camera, 16 of them a frame. Switched only in the player — in the editor the switch
    /// would be saved into the renderer asset.</para>
    /// </summary>
    public static class XrayPasses
    {
        /// <summary>The rendering layer of the first look (0–7 are the light layers, 8 and 9 — <see cref="HauntedSight"/>).</summary>
        const int FirstLayer = 10;

        /// <summary>Every look's bit.</summary>
        public const uint AnyMask = 0b1111u << FirstLayer;

        /// <summary>The rendering-layer bit of a look.</summary>
        public static uint MaskOf(XrayLook look) => look == XrayLook.None ? 0u : 1u << (FirstLayer - 1 + (int)look);

        /// <summary>Whether a renderer is drawn through walls now.</summary>
        public static bool Shows(Renderer r) => (r.renderingLayerMask & AnyMask) != 0;

        static readonly Dictionary<Object, (XrayLook look, Renderer[] renderers)> s_Owners = new();
        static readonly List<(ScriptableRendererFeature feature, uint mask)> s_Passes = new();
        static readonly List<Object> s_Gone = new();
        static bool s_Looked;

        /// <summary>
        /// <paramref name="owner"/>'s models are drawn through walls in this look from now on, in place of what it showed
        /// before (<see cref="XrayLook.None"/> or <see cref="Hide"/>: no more). Ceiling pieces and particles are left out.
        /// </summary>
        public static void Show(Object owner, XrayLook look, Renderer[] renderers)
        {
            if (owner is null) return;
            if (s_Owners.Remove(owner, out var was))
                foreach (var r in was.renderers)
                    if (r != null) r.renderingLayerMask &= ~AnyMask;
            if (look != XrayLook.None && renderers != null) s_Owners[owner] = (look, renderers);
            for (var l = XrayLook.Thing; l <= XrayLook.Marked; l++) // (the stronger last: it stays)
                foreach (var (worn, theirs) in s_Owners.Values)
                {
                    if (worn != l) continue;
                    foreach (var r in theirs)
                        if (r is MeshRenderer or SkinnedMeshRenderer && r != null && r.gameObject.layer != LevelMetrics.CeilingLayer)
                            r.renderingLayerMask = r.renderingLayerMask & ~AnyMask | MaskOf(l);
                }
        }

        /// <summary><paramref name="owner"/> is seen only in view again.</summary>
        public static void Hide(Object owner) => Show(owner, XrayLook.None, null);

        /// <summary>Whether anyone wears this look.</summary>
        public static bool InUse(XrayLook look) => (Worn() & MaskOf(look)) != 0;

        /// <summary>The bits of the looks worn now (owners destroyed since are dropped: their renderers went with them).</summary>
        static uint Worn()
        {
            if (s_Owners.Count == 0) return 0u;
            s_Gone.Clear();
            uint worn = 0u;
            foreach (var (owner, shown) in s_Owners)
                if (owner == null) s_Gone.Add(owner);
                else worn |= MaskOf(shown.look);
            foreach (var o in s_Gone) s_Owners.Remove(o);
            return worn;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            s_Owners.Clear();
            s_Passes.Clear();
            s_Gone.Clear();
            s_Looked = false;
            RenderPipelineManager.beginCameraRendering -= PerCamera;
            RenderPipelineManager.beginCameraRendering += PerCamera;
        }

        static void PerCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!Application.isPlaying || Application.isEditor || DevFlags.PinnedPasses) return;
            if (!s_Looked) Find();
            uint worn = camera.cameraType == CameraType.Reflection || LiveMirror.Films(camera) ? 0u : Worn();
            foreach (var (feature, mask) in s_Passes)
            {
                bool on = (mask & worn) != 0;
                if (feature.isActive != on) feature.SetActive(on);
            }
        }

        /// <summary>The RenderObjects features that draw only these looks (by their rendering-layer filter, not by name).</summary>
        static void Find()
        {
            s_Looked = true;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return;
            foreach (var data in asset.rendererDataList)
            {
                if (data == null) continue;
                foreach (var f in data.rendererFeatures)
                {
                    if (f is not RenderObjects objects || !f.isActive) continue;
                    uint mask = objects.settings.filterSettings.RenderingLayerMask.value;
                    if (mask != 0 && (mask & ~AnyMask) == 0) s_Passes.Add((f, mask));
                }
            }
        }
    }
}
