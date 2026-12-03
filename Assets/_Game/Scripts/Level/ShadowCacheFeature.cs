using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Stealth.Level
{
    /// <summary>
    /// The pass of <see cref="ShadowCache"/> (on PC_Renderer, after the pipeline's shadows): for every face of a room lamp
    /// the pipeline put in its shadow map this frame, a tile of the cache holds the house's static shadow meshes drawn from
    /// that face — drawn once, with the pipeline's own matrices and bias, and again only when the face's matrices or size
    /// change or the house's static casters do — and is laid over the face's place in the pipeline's shadow map, keeping
    /// the nearer depth. The pipeline keeps where each face goes to itself (internal fields of its additional-lights shadow
    /// pass): read here each frame. Rendering only.
    /// </summary>
    public class ShadowCacheFeature : ScriptableRendererFeature
    {
        [Tooltip("Hidden/Stealth/ShadowCacheMerge: lays a cache tile over a face of the shadow map, and clears a tile")]
        public Material Merge;
        [Tooltip("What the static shadow meshes are drawn with (its ShadowCaster pass): the merged houses' shadow material")]
        public Material Caster;
        [Tooltip("The cache atlas: pixels a side (8192: 256 faces of 512, 64 of 1024)")]
        public int AtlasSize = 8192;
        [Tooltip("Its smallest tile (a face of a medium lamp)")]
        public int Cell = 512;

        CachePass m_Pass;
        bool m_Told;

        public override void Create() => m_Pass = new CachePass(this) { renderPassEvent = RenderPassEvent.AfterRenderingShadows };

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!Application.isPlaying || Merge == null || Caster == null || !ShadowCache.Enabled) return;
            if (renderingData.cameraData.cameraType != CameraType.Game) return; // (a probe's picture has no lamp shadows: LightBudget)
            renderer.EnqueuePass(m_Pass);
            if (!m_Told)
            {
                m_Told = true;
                if (Stealth.Game.DevFlags.MergeZTest > 0) Merge.SetFloat("_MergeZTest", Stealth.Game.DevFlags.MergeZTest);
                Debug.Log($"[ShadowCache] on (merge depth test {(CompareFunction)Merge.GetFloat("_MergeZTest")}, reversed Z {SystemInfo.usesReversedZBuffer})");
            }
        }

        protected override void Dispose(bool disposing) => m_Pass?.Dispose();

        sealed class CachePass : ScriptableRenderPass
        {
            struct Entry
            {
                public int At, Size, Version, Used;
                public Matrix4x4 View, Proj;
            }

            struct Work
            {
                public bool Draw;
                public Vector2Int Slice, Tile;
                public int Size;
                public Matrix4x4 View, Proj;
                public Vector4 Bias, Light;
            }

            class PassData
            {
                public TextureHandle Atlas, Cache;
                public Work[] Work;
                public int Count, AtlasHeight, CacheHeight;
                public Material Merge, Caster;
                public int CasterPass;
                public Matrix4x4 CameraView, CameraProj;
            }

            readonly ShadowCacheFeature m_Owner;
            RTHandle m_Cache;
            ShadowCache.Grid m_Grid;
            readonly Dictionary<(Light light, int face), Entry> m_Entries = new();
            readonly List<(Light light, int face)> m_Evict = new();
            Work[] m_Work = new Work[64];
            int m_Frame;
            static float s_NextLog;
            static bool s_Reported;
            static readonly ProfilingSampler s_Sampler = new("Stealth shadow cache");

            static readonly FieldInfo s_PassField = typeof(UniversalRenderer).GetField("m_AdditionalLightsShadowCasterPass", BindingFlags.Instance | BindingFlags.NonPublic);
            static FieldInfo s_Slices, s_SliceToLight, s_SliceToFace, s_LightToVisible, s_Empty;
            static readonly int CacheId = Shader.PropertyToID("_ShadowCacheTex"), MapId = Shader.PropertyToID("_ShadowCacheMap"),
                BiasId = Shader.PropertyToID("_ShadowBias"), LightPositionId = Shader.PropertyToID("_LightPosition");

            public CachePass(ShadowCacheFeature owner) => m_Owner = owner;

            public void Dispose()
            {
                m_Cache?.Release();
                m_Cache = null;
            }

            static bool Bind(object pass)
            {
                if (s_Slices != null) return true;
                var t = pass.GetType();
                const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
                s_Slices = t.GetField("m_AdditionalLightsShadowSlices", f);
                s_SliceToLight = t.GetField("m_ShadowSliceToAdditionalLightIndex", f);
                s_SliceToFace = t.GetField("m_GlobalShadowSliceIndexToPerLightShadowSliceIndex", f);
                s_LightToVisible = t.GetField("m_AdditionalLightIndexToVisibleLightIndex", f);
                s_Empty = t.GetField("m_CreateEmptyShadowmap", f);
                bool ok = s_Slices != null && s_SliceToLight != null && s_SliceToFace != null && s_LightToVisible != null && s_Empty != null;
                if (!ok)
                {
                    Debug.LogWarning("[ShadowCache] the pipeline's shadow pass is not as expected (a URP update?): no cache");
                    s_Slices = null;
                }
                return ok;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.additionalShadowsTexture.IsValid()) { Why("no additional shadow map this frame"); return; }
                var cameraData = frameData.Get<UniversalCameraData>();
                var lightData = frameData.Get<UniversalLightData>();
                var shadowData = frameData.Get<UniversalShadowData>();
                if (cameraData.renderer is not UniversalRenderer urp || s_PassField == null) { Why("not the universal renderer, or its shadow pass field is gone"); return; }
                var pass = s_PassField.GetValue(urp);
                if (pass == null || !Bind(pass)) { Why("no shadow pass object"); return; }
                // (a camera without shadows — the terminal feeds and the map — gets an empty shadow map, and the pass's lists
                // still hold the player camera's faces: drawn now, a face would be cached with no bias and stay dark)
                if (!shadowData.supportsAdditionalLightShadows || (bool)s_Empty.GetValue(pass)) { Why("this camera draws no lamp shadows"); return; }
                var slices = s_Slices.GetValue(pass) as ShadowSliceData[];
                var sliceToLight = s_SliceToLight.GetValue(pass) as List<short>;
                var sliceToFace = s_SliceToFace.GetValue(pass) as List<byte>;
                var lightToVisible = s_LightToVisible.GetValue(pass) as short[];
                if (slices == null || sliceToLight == null || sliceToFace == null || lightToVisible == null) { Why("the shadow pass's lists are not as expected"); return; }

                int size = Mathf.ClosestPowerOfTwo(Mathf.Clamp(m_Owner.AtlasSize, 1024, 16384));
                if (m_Cache == null || m_Cache.rt == null || m_Cache.rt.width != size)
                {
                    m_Cache?.Release();
                    var desc = new RenderTextureDescriptor(size, size, GraphicsFormat.None, GraphicsFormat.D16_UNorm) { msaaSamples = 1 };
                    m_Cache = RTHandles.Alloc(desc, FilterMode.Point, TextureWrapMode.Clamp, name: "_ShadowCacheAtlas");
                    m_Grid = new ShadowCache.Grid(size, Mathf.Clamp(m_Owner.Cell, 128, size));
                    m_Entries.Clear();
                }
                m_Frame++;
                int version = ShadowCache.Version;
                int count = 0;
                var visible = lightData.visibleLights;
                int atlasHeight = shadowData.additionalLightsShadowmapHeight;
                for (int g = 0; g < sliceToLight.Count && g < sliceToFace.Count && g < slices.Length; g++)
                {
                    int additional = sliceToLight[g];
                    if (additional < 0 || additional >= lightToVisible.Length) continue;
                    int vi = lightToVisible[additional];
                    if (vi < 0 || vi >= visible.Length || vi >= shadowData.bias.Count) continue;
                    var vl = visible[vi];
                    var light = vl.light;
                    // (a lamp of the cache leaves its static shadows to it: the layer is out of its mask)
                    if (light == null || light.cullingMask == 0 || (light.cullingMask & (1 << ShadowCache.Layer)) != 0) continue;
                    var slice = slices[g];
                    int res = slice.resolution;
                    if (res <= 0) continue;
                    var key = (light, (int)sliceToFace[g]);
                    var lightPos = (Vector3)vl.localToWorldMatrix.GetColumn(3);
                    bool draw = !m_Entries.TryGetValue(key, out var e) || e.Size != res || ShadowCache.StaleSince(e.Version, lightPos, vl.range)
                        || !Same(e.View, slice.viewMatrix) || !Same(e.Proj, slice.projectionMatrix);
                    if (draw)
                    {
                        if (m_Entries.ContainsKey(key) && e.Size != res) { m_Grid.Give(e.At, e.Size); m_Entries.Remove(key); }
                        if (!m_Entries.ContainsKey(key))
                        {
                            int at = m_Grid.Take(res);
                            while (at < 0 && EvictOldest(key)) at = m_Grid.Take(res);
                            if (at < 0) continue; // (no room this frame: this face keeps only what moves)
                            e = new Entry { At = at, Size = res };
                        }
                        e.Version = version;
                        e.View = slice.viewMatrix;
                        e.Proj = slice.projectionMatrix;
                    }
                    e.Used = m_Frame;
                    m_Entries[key] = e;
                    if (count == m_Work.Length) System.Array.Resize(ref m_Work, count * 2);
                    m_Work[count++] = new Work
                    {
                        Draw = draw, Slice = new Vector2Int(slice.offsetX, slice.offsetY), Tile = m_Grid.Pixels(e.At), Size = res,
                        View = slice.viewMatrix, Proj = slice.projectionMatrix,
                        Bias = ShadowUtils.GetShadowBias(ref vl, vi, shadowData, slice.projectionMatrix, res),
                        Light = new Vector4(lightPos.x, lightPos.y, lightPos.z, vl.range),
                    };
                }
                if (Debug.isDebugBuild && Time.unscaledTime >= s_NextLog)
                {
                    s_NextLog = Time.unscaledTime + 5f;
                    int drawn = 0;
                    for (int i = 0; i < count; i++) if (m_Work[i].Draw) drawn++;
                    Debug.Log($"[ShadowCache] {count} faces of cached lamps this frame ({drawn} drawn anew), {sliceToLight.Count} faces in all, {ShadowCache.Casters.Count} static casters ({ShadowRests.Holding} parts of things at rest), atlas {shadowData.additionalLightsShadowmapWidth}x{atlasHeight}, entries {m_Entries.Count}{(s_Reported ? "" : "; " + ShadowCache.LiveCasters())}");
                    s_Reported = true; // (the report walks the whole house: once, not in the middle of a measurement)
                }
                if (count == 0) return;

                using var builder = renderGraph.AddUnsafePass<PassData>("Stealth shadow cache", out var data, s_Sampler);
                data.Atlas = resources.additionalShadowsTexture;
                data.Cache = renderGraph.ImportTexture(m_Cache);
                data.Work = m_Work;
                data.Count = count;
                data.AtlasHeight = atlasHeight;
                data.CacheHeight = size;
                data.Merge = m_Owner.Merge;
                data.Caster = m_Owner.Caster;
                data.CasterPass = m_Owner.Caster.FindPass("ShadowCaster");
                data.CameraView = cameraData.GetViewMatrix();
                data.CameraProj = cameraData.GetProjectionMatrix();
                builder.UseTexture(data.Atlas, AccessFlags.ReadWrite);
                builder.UseTexture(data.Cache, AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((PassData d, UnsafeGraphContext ctx) => Execute(d, ctx));
            }

            static float s_NextWhy;

            static void Why(string reason)
            {
                if (!Debug.isDebugBuild || Time.unscaledTime < s_NextWhy) return;
                s_NextWhy = Time.unscaledTime + 5f;
                Debug.Log($"[ShadowCache] skipped: {reason}");
            }

            bool EvictOldest((Light, int) keep)
            {
                int oldest = int.MaxValue;
                (Light, int) victim = default;
                bool found = false;
                foreach (var (k, e) in m_Entries)
                    if (!k.Equals(keep) && e.Used < oldest && e.Used < m_Frame) { oldest = e.Used; victim = k; found = true; }
                if (!found) return false;
                m_Grid.Give(m_Entries[victim].At, m_Entries[victim].Size);
                m_Entries.Remove(victim);
                return true;
            }

            static bool Same(Matrix4x4 a, Matrix4x4 b)
            {
                for (int i = 0; i < 16; i++)
                    if (Mathf.Abs(a[i] - b[i]) > 1e-4f) return false;
                return true;
            }

            static readonly List<Material> s_Materials = new();

            static void Execute(PassData d, UnsafeGraphContext ctx)
            {
                var cmd = CommandBufferHelpers.GetNativeCommandBuffer(ctx.cmd);
                var casters = ShadowCache.Casters;
                // (viewports into render textures are not flipped on any device: a RenderDoc capture showed the slice at
                // offset y 0 drawn with the device viewport y 0 — the slice's and the tile's pixels are counted alike)
                const bool flip = false;
                // 1. the faces not yet in the cache (or stale): cleared, then the static shadow meshes in the lamp's reach
                bool drew = false;
                for (int i = 0; i < d.Count; i++)
                {
                    ref var w = ref d.Work[i];
                    if (!w.Draw) continue;
                    if (!drew)
                    {
                        cmd.SetRenderTarget(d.Cache);
                        cmd.EnableShaderKeyword("_CASTING_PUNCTUAL_LIGHT_SHADOW");
                        // (the pipeline's own slope-scaled depth bias, as ShadowUtils.RenderShadowSlice sets it: without it
                        // the cached faces shadowed their own surfaces — fine stripes and darker cube faces, 2026-12-03)
                        cmd.SetGlobalDepthBias(1.0f, 2.5f);
                        drew = true;
                    }
                    cmd.SetViewport(new Rect(w.Tile.x, w.Tile.y, w.Size, w.Size));
                    cmd.DrawProcedural(Matrix4x4.identity, d.Merge, 1, MeshTopology.Triangles, 3); // (clear the tile to far)
                    cmd.SetViewProjectionMatrices(w.View, w.Proj);
                    cmd.SetGlobalVector(BiasId, w.Bias);
                    cmd.SetGlobalVector(LightPositionId, new Vector4(w.Light.x, w.Light.y, w.Light.z, 1f));
                    var at = new Vector3(w.Light.x, w.Light.y, w.Light.z);
                    float reach = w.Light.w;
                    foreach (var r in casters)
                    {
                        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                        if (r.bounds.SqrDistance(at) > reach * reach) continue;
                        // (each submesh with its own material's caster pass: a door or a drawer at rest has several)
                        r.GetSharedMaterials(s_Materials);
                        var mesh = mf.sharedMesh;
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        {
                            var mat = sub < s_Materials.Count && s_Materials[sub] != null ? s_Materials[sub] : d.Caster;
                            // (a material whose caster pass is off — glass, windows, decals: every transparent one — casts
                            // nothing in the pipeline; DrawMesh with the pass named would draw it all the same: closed glass doors
                            // at rest darkened the cupboard behind them)
                            if (mat != d.Caster && !mat.GetShaderPassEnabled("ShadowCaster")) continue;
                            int pass = mat == d.Caster ? d.CasterPass : mat.FindPass("ShadowCaster");
                            if (pass >= 0) cmd.DrawMesh(mesh, r.localToWorldMatrix, mat, sub, pass);
                        }
                    }
                }
                if (drew)
                {
                    cmd.SetGlobalDepthBias(0.0f, 0.0f);
                    cmd.SetViewProjectionMatrices(d.CameraView, d.CameraProj);
                }
                // 2. every face of a cached lamp: its tile over its place in the shadow map, the nearer depth kept
                cmd.SetRenderTarget(d.Atlas);
                cmd.SetGlobalTexture(CacheId, d.Cache, RenderTextureSubElement.Depth);
                for (int i = 0; i < d.Count; i++)
                {
                    ref var w = ref d.Work[i];
                    cmd.SetViewport(new Rect(w.Slice.x, w.Slice.y, w.Size, w.Size));
                    // (pixel origins as the device counts them: the slice's in the shadow map, the tile's in the cache)
                    float sy = flip ? d.AtlasHeight - w.Slice.y - w.Size : w.Slice.y;
                    float ty = flip ? d.CacheHeight - w.Tile.y - w.Size : w.Tile.y;
                    cmd.SetGlobalVector(MapId, new Vector4(w.Slice.x, sy, w.Tile.x, ty));
                    cmd.DrawProcedural(Matrix4x4.identity, d.Merge, 0, MeshTopology.Triangles, 3);
                }
            }
        }
    }
}
