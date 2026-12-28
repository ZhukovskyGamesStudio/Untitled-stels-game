using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Stealth.Dev
{
    /// <summary>
    /// A trial of the card's variable-rate shading (DirectX 12 only): the solid things of the view are shaded once for
    /// several pixels, their edges and depths stay whole. The rate is given by an image, a value for every tile of the
    /// screen (Unity does not take a rate for a draw). For timing and for pictures; the game does not use it.
    /// </summary>
    public static class CoarseShading
    {
        /// <summary>
        /// Right after the pipeline has recorded its pass of the solid things: gives that pass the image. The render graph
        /// takes a rate only from the pass that draws, and the pipeline's own declares none, so it is found by its name and
        /// told through the graph's internals.
        /// </summary>
        sealed class RatePass : ScriptableRenderPass
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            public RTHandle Image;
            bool m_Told;

            public RatePass() => renderPassEvent = RenderPassEvent.AfterRenderingOpaques;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Image == null) return;
                try { Give(renderGraph); }
                catch (Exception e) // (the graph's internals are not as expected: the picture goes on as it is)
                {
                    Image = null;
                    Debug.Log($"[CoarseShading] NOT GIVEN: {e}");
                }
            }

            void Give(RenderGraph renderGraph)
            {
                var passes = (IList)typeof(RenderGraph).GetField("m_RenderPasses", F)!.GetValue(renderGraph);
                object resources = typeof(RenderGraph).GetField("m_Resources", F)!.GetValue(renderGraph);
                var names = new List<string>();
                object solid = null;
                foreach (object pass in passes)
                {
                    string name = (string)pass.GetType().GetProperty("name", F)!.GetValue(pass);
                    names.Add(name);
                    if (name == SolidPass) solid = pass;
                }
                if (solid != null)
                {
                    // (as the graph's own builder does it: SetShadingRateImageAttachment)
                    object image = renderGraph.ImportShadingRateImageTexture(Image);
                    var handle = typeof(TextureHandle).GetField("handle", F)!;
                    object versioned = resources.GetType().GetMethod("GetLatestVersionHandle", F)!.Invoke(resources, new[] { handle.GetValue(image) });
                    resources.GetType().GetMethod("IncrementReadCount", F)!.Invoke(resources, new[] { versioned });
                    handle.SetValue(image, versioned);
                    var kind = solid.GetType();
                    kind.GetMethod("AddResourceRead", F)!.Invoke(solid, new[] { versioned });
                    kind.GetMethod("SetShadingRateImageRaw", F)!.Invoke(solid, new[] { image });
                    var combiner = kind.GetMethod("SetShadingRateCombiner", F)!;
                    combiner.Invoke(solid, new object[] { ShadingRateCombinerStage.Primitive, ShadingRateCombiner.Keep });
                    combiner.Invoke(solid, new object[] { ShadingRateCombinerStage.Fragment, ShadingRateCombiner.Override });
                }
                if (m_Told) return;
                m_Told = true;
                Debug.Log($"[CoarseShading] {(solid != null ? $"given to \"{SolidPass}\"" : "NO PASS OF THE SOLID THINGS FOUND")}; recorded so far: {string.Join(", ", names)}");
            }
        }

        const string SolidPass = "DrawObjectsPass"; // (its class name: what the graph calls it, whatever its profiler marker says)

        static readonly RatePass s_Pass = new();
        static RenderTexture s_Image;
        static bool s_On;

        /// <summary>Shades so from now on; <paramref name="from"/>: only this far from the picture's middle and farther (a share of the way to its edge, 0: everywhere). Returns how to stop, null when the image could not be made.</summary>
        public static Action On(ShadingRateFragmentSize size, float from = 0f)
        {
            Stop();
            try
            {
                s_Image = ImageOf(size, from);
                s_Pass.Image = RTHandles.Alloc(s_Image);
            }
            catch (Exception e) // (the measuring goes on with the rest)
            {
                Debug.Log($"[CoarseShading] NO IMAGE: {e}");
                return null;
            }
            RenderPipelineManager.beginCameraRendering += Add;
            s_On = true;
            return Stop;
        }

        static void Stop()
        {
            if (!s_On) return;
            s_On = false;
            RenderPipelineManager.beginCameraRendering -= Add;
            s_Pass.Image?.Release();
            s_Pass.Image = null;
            s_Image.Release();
            UnityEngine.Object.Destroy(s_Image);
            s_Image = null;
        }

        static RenderTexture ImageOf(ShadingRateFragmentSize size, float from)
        {
            var tiles = ShadingRateImage.GetAllocTileSize(Screen.width, Screen.height);
            var image = new RenderTexture(ShadingRateImage.GetRenderTextureDescriptor(tiles.x, tiles.y)) { name = "Coarse shading", enableRandomWrite = true };
            image.Create();
            byte whole = ShadingRateInfo.QueryNativeValue(ShadingRateFragmentSize.FragmentSize1x1), coarse = ShadingRateInfo.QueryNativeValue(size);
            var values = new uint[tiles.x * tiles.y];
            for (int y = 0; y < tiles.y; y++)
                for (int x = 0; x < tiles.x; x++)
                    values[y * tiles.x + x] = Mathf.Max(Mathf.Abs((x + 0.5f) * 2f / tiles.x - 1f), Mathf.Abs((y + 0.5f) * 2f / tiles.y - 1f)) >= from ? coarse : whole;
            var fill = Resources.Load<ComputeShader>("Lighting/CoarseShading");
            using var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, values.Length, sizeof(uint));
            buffer.SetData(values);
            fill.SetTexture(0, "_Into", image);
            fill.SetBuffer(0, "_Values", buffer);
            fill.SetInt("_Width", tiles.x);
            fill.Dispatch(0, (tiles.x + 7) / 8, (tiles.y + 7) / 8, 1);
            Debug.Log($"[CoarseShading] {size} by an image of {tiles.x} x {tiles.y} tiles, {ShadingRateInfo.graphicsFormat}, values {whole} and {coarse}");
            return image;
        }

        static void Add(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera.targetTexture != null || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return;
            data.scriptableRenderer.EnqueuePass(s_Pass);
        }
    }
}
