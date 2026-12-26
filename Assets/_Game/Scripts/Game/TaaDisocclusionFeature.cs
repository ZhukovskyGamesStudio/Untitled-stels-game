using Stealth.Configs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Stealth.Game
{
    /// <summary>
    /// What the temporal filter's disocclusion test needs (on PC_Renderer, with the post-process data whose TAA shader is
    /// <c>Hidden/Stealth/TemporalAA</c>): last frame's depth and view, kept from frame to frame, and this frame's
    /// inverse view-projection. Where a surface was hidden behind something nearer last frame — the wall behind a drawer
    /// that slid away, the floor behind a passing robot — the filter drops its old frames there instead of showing the
    /// mover's ghost (URP's own resolve rejects old frames only by colour). The camera's normals go along: hair has a mark in their
    /// alpha (Hair.shader), the gaps between hairs are not uncovered surfaces. Only the game camera under TAA; rendering only.
    /// </summary>
    public class TaaDisocclusionFeature : ScriptableRendererFeature
    {
        StatePass m_State;
        KeepPass m_Keep;

        public override void Create()
        {
            m_Keep ??= new KeepPass();
            m_State = new StatePass(m_Keep) { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
            m_Keep.renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            ref var camera = ref renderingData.cameraData;
            bool on = Application.isPlaying && camera.cameraType == CameraType.Game && camera.targetTexture == null
                      && camera.antialiasing == AntialiasingMode.TemporalAntiAliasing && camera.postProcessEnabled;
            if (!on) return;
            renderer.EnqueuePass(m_State);
            renderer.EnqueuePass(m_Keep);
        }

        protected override void Dispose(bool disposing) => m_Keep?.Dispose();

        static readonly int PrevDepthId = Shader.PropertyToID("_StealthTaaPrevDepth"),
            PrevDepthSizeId = Shader.PropertyToID("_StealthTaaPrevDepth_TexelSize"),
            InvViewProjId = Shader.PropertyToID("_StealthTaaInvViewProj"),
            PrevViewId = Shader.PropertyToID("_StealthTaaPrevView"),
            PrevViewProjId = Shader.PropertyToID("_StealthTaaPrevViewProj"),
            NormalsId = Shader.PropertyToID("_StealthTaaNormals"),
            RejectId = Shader.PropertyToID("_StealthTaaReject");

        /// <summary>Before post-processing: the globals the filter reads this frame (off when there is no last frame to compare with).</summary>
        sealed class StatePass : ScriptableRenderPass
        {
            readonly KeepPass m_Keep;
            static readonly ProfilingSampler s_Sampler = new("Stealth TAA disocclusion state");

            class PassData
            {
                public TextureHandle Prev, Normals;
                public bool Valid, Marked;
                public Vector4 Reject, Size;
                public Matrix4x4 InvViewProj, PrevView, PrevViewProj;
            }

            public StatePass(KeepPass keep) => m_Keep = keep;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var cameraData = frameData.Get<UniversalCameraData>();
                var resources = frameData.Get<UniversalResourceData>();
                var tuning = Tuning.Player.Picture;
                using var builder = renderGraph.AddUnsafePass<PassData>("Stealth TAA disocclusion state", out var data, s_Sampler);
                var depthDesc = resources.cameraDepthTexture.IsValid() ? renderGraph.GetTextureDesc(resources.cameraDepthTexture) : default;
                data.Valid = m_Keep.Ready(depthDesc.width, depthDesc.height) && tuning.Disocclusion > 0f && resources.cameraDepthTexture.IsValid();
                if (data.Valid)
                {
                    data.Prev = renderGraph.ImportTexture(m_Keep.Prev);
                    builder.UseTexture(data.Prev, AccessFlags.Read);
                    data.Size = new Vector4(1f / depthDesc.width, 1f / depthDesc.height, depthDesc.width, depthDesc.height);
                }
                // (the ambient occlusion has them drawn; where nothing does they are all 0: no marks, hair's gaps are tested like the rest)
                data.Marked = data.Valid && resources.cameraNormalsTexture.IsValid();
                if (data.Marked)
                {
                    data.Normals = resources.cameraNormalsTexture;
                    builder.UseTexture(data.Normals, AccessFlags.Read);
                }
                data.Reject = new Vector4(data.Valid ? tuning.Disocclusion : 0f, tuning.DisocclusionMargin, tuning.DisocclusionMetres, data.Marked ? 1f : 0f);
                var view = cameraData.GetViewMatrix();
                var proj = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), true);
                data.InvViewProj = (proj * view).inverse;
                data.PrevView = m_Keep.PrevView;
                data.PrevViewProj = m_Keep.PrevViewProj;
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((PassData d, UnsafeGraphContext ctx) =>
                {
                    var cmd = ctx.cmd;
                    cmd.SetGlobalVector(RejectId, d.Reject);
                    cmd.SetGlobalMatrix(InvViewProjId, d.InvViewProj);
                    cmd.SetGlobalMatrix(PrevViewId, d.PrevView);
                    cmd.SetGlobalMatrix(PrevViewProjId, d.PrevViewProj);
                    if (!d.Valid) return;
                    cmd.SetGlobalTexture(PrevDepthId, d.Prev);
                    cmd.SetGlobalVector(PrevDepthSizeId, d.Size);
                    if (d.Marked) cmd.SetGlobalTexture(NormalsId, d.Normals);
                });
            }
        }

        /// <summary>After post-processing (the filter has run): this frame's depth and view become "last frame's".</summary>
        sealed class KeepPass : ScriptableRenderPass
        {
            RTHandle m_Prev;
            int m_Width, m_Height, m_KeptFrame = -10;
            UnityEngine.Experimental.Rendering.GraphicsFormat m_Format;
            static readonly ProfilingSampler s_Sampler = new("Stealth TAA keep depth");

            public RTHandle Prev => m_Prev;
            public Matrix4x4 PrevView { get; private set; } = Matrix4x4.identity;
            public Matrix4x4 PrevViewProj { get; private set; } = Matrix4x4.identity;

            /// <summary>Whether last frame's depth is there, of this size, and from the frame just before.</summary>
            public bool Ready(int width, int height) =>
                m_Prev != null && width == m_Width && height == m_Height && m_KeptFrame == Time.frameCount - 1;

            class PassData
            {
                public TextureHandle Source, Target;
            }

            public void Dispose()
            {
                m_Prev?.Release();
                m_Prev = null;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                if (!resources.cameraDepthTexture.IsValid()) { m_KeptFrame = -10; return; }
                var desc = renderGraph.GetTextureDesc(resources.cameraDepthTexture);
                if (m_Prev == null || desc.width != m_Width || desc.height != m_Height || desc.format != m_Format)
                {
                    m_Prev?.Release();
                    // the same kind of texture as the pipeline's depth copy, so a plain copy fills it
                    m_Prev = RTHandles.Alloc(desc.width, desc.height, desc.format,
                        filterMode: FilterMode.Point, wrapMode: TextureWrapMode.Clamp, name: "_StealthTaaPrevDepth");
                    m_Format = desc.format;
                    m_KeptFrame = -10;
                    m_Width = desc.width;
                    m_Height = desc.height;
                }
                using var builder = renderGraph.AddUnsafePass<PassData>("Stealth TAA keep depth", out var data, s_Sampler);
                data.Source = resources.cameraDepthTexture;
                data.Target = renderGraph.ImportTexture(m_Prev);
                builder.UseTexture(data.Source, AccessFlags.Read);
                builder.UseTexture(data.Target, AccessFlags.Write);
                // (read by the filter through a global: held here past it, or the graph gives its memory to another texture before)
                if (resources.cameraNormalsTexture.IsValid()) builder.UseTexture(resources.cameraNormalsTexture, AccessFlags.Read);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData d, UnsafeGraphContext ctx) => ctx.cmd.CopyTexture(d.Source, d.Target));
                PrevView = cameraData.GetViewMatrix();
                PrevViewProj = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), true) * PrevView;
                m_KeptFrame = Time.frameCount;
            }
        }
    }
}
