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
        [SerializeField] internal Material Merge;
        [Tooltip("What the static shadow meshes are drawn with (its ShadowCaster pass): the merged houses' shadow material")]
        [SerializeField] internal Material Caster;
        [Tooltip("The cache atlas: pixels a side (8192: 256 faces of 512, 64 of 1024)")]
        [SerializeField] internal int AtlasSize = 8192;
        [Tooltip("Its smallest tile (a face of a medium lamp)")]
        [SerializeField] internal int Cell = 512;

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

        /// <summary>
        /// Whether this pipeline's shadow pass is one the cache can read (its internal fields, found by name): checked
        /// once on the types, so a house's lamps leave the static shadows to the cache only when it will draw them
        /// (<see cref="ShadowCache.Begin"/>). Unity 7's URP moved the pass (into a shadow pass group of the frame's shadow
        /// data) and replaced its empty-map flag with a mode: an engine update that moves them again turns the cache off
        /// instead of leaving the lamps without the house's shadows. <c>ShadowRestTests</c> fails when it is false.
        /// </summary>
        public static bool Supported => Urp.Ok;

        /// <summary>The internal fields of URP's additional-lights shadow pass the cache reads, found once.</summary>
        static class Urp
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            static readonly System.Type Pass = typeof(UnityEngine.Rendering.Universal.Internal.AdditionalLightsShadowCasterPass);
            // where the pass is: a field of the renderer (URP of Unity 6), or the frame's shadow data → its pass group (Unity 7)
            public static readonly FieldInfo OnRenderer = typeof(UniversalRenderer).GetField("m_AdditionalLightsShadowCasterPass", F);
            public static readonly FieldInfo Group = typeof(UniversalShadowData).GetField("shadowPassGroup", F);
            public static readonly PropertyInfo GroupPass = Group?.FieldType.GetProperty("additionalLightShadowmapPass", F);
            public static readonly FieldInfo Slices = Pass.GetField("m_AdditionalLightsShadowSlices", F);
            public static readonly FieldInfo SliceToLight = Pass.GetField("m_ShadowSliceToAdditionalLightIndex", F);
            public static readonly FieldInfo SliceToFace = Pass.GetField("m_GlobalShadowSliceIndexToPerLightShadowSliceIndex", F);
            public static readonly FieldInfo LightToVisible = Pass.GetField("m_AdditionalLightIndexToVisibleLightIndex", F);
            // whether this camera's map is the empty one: a flag (Unity 6) or the pass's mode being Empty (Unity 7)
            public static readonly FieldInfo EmptyFlag = Pass.GetField("m_CreateEmptyShadowmap", F);
            public static readonly FieldInfo Mode = Pass.GetField("m_ShadowPassMode", F);

            static readonly object EmptyMode = Mode?.FieldType.IsEnum == true && System.Enum.IsDefined(Mode.FieldType, "Empty") ? System.Enum.Parse(Mode.FieldType, "Empty") : null;

            public static readonly bool Ok = (OnRenderer != null || GroupPass != null) && Slices != null && SliceToLight != null
                && SliceToFace != null && LightToVisible != null && (EmptyFlag?.FieldType == typeof(bool) || EmptyMode != null);

            public static object PassOf(UniversalRenderer renderer, UniversalShadowData shadowData)
            {
                if (OnRenderer != null) return OnRenderer.GetValue(renderer);
                var group = Group.GetValue(shadowData);
                return group != null ? GroupPass.GetValue(group) : null;
            }

            public static bool Empty(object pass) => EmptyFlag != null ? (bool)EmptyFlag.GetValue(pass) : EmptyMode.Equals(Mode.GetValue(pass));
        }

        sealed class CachePass : ScriptableRenderPass
        {
            struct Entry
            {
                public int At, Size, Version, Used;
                public Matrix4x4 View, Proj;
            }

            struct Work
            {
                public bool Draw { get; init; }
                public Vector2Int Slice { get; init; }
                public Vector2Int Tile { get; init; }
                public int Size { get; init; }
                public Matrix4x4 View, Proj;
                public Vector4 Bias { get; init; }
                public Vector4 Light { get; init; }
            }

            class PassData
            {
                internal TextureHandle Atlas, Cache;
                public Work[] Work;
                public int Count, AtlasHeight, CacheHeight;
                public Material Merge, Caster;
                internal int CasterPass;
                internal Matrix4x4 CameraView, CameraProj;
            }

            readonly ShadowCacheFeature m_Owner;
            RTHandle m_Cache;
            ShadowCache.Grid m_Grid;
            readonly Dictionary<(Light light, int face, int size), Entry> m_Entries = new();
            readonly List<(Light light, int face, int size)> m_Evict = new();
            Work[] m_Work = new Work[64];
            int m_Frame;
            static float s_NextLog;
            static bool s_Reported;
            static readonly ProfilingSampler s_Sampler = new("Stealth shadow cache");

            static readonly int CacheId = Shader.PropertyToID("_ShadowCacheTex"), MapId = Shader.PropertyToID("_ShadowCacheMap"),
                BiasId = Shader.PropertyToID("_ShadowBias"), LightPositionId = Shader.PropertyToID("_LightPosition");

            public CachePass(ShadowCacheFeature owner) => m_Owner = owner;

            public void Dispose()
            {
                m_Cache?.Release();
                m_Cache = null;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.additionalShadowsTexture.IsValid()) { Why("no additional shadow map this frame"); return; }
                var cameraData = frameData.Get<UniversalCameraData>();
                var lightData = frameData.Get<UniversalLightData>();
                var shadowData = frameData.Get<UniversalShadowData>();
                if (cameraData.renderer is not UniversalRenderer urp || !Urp.Ok) { Why("not the universal renderer, or its shadow pass is not as expected"); return; }
                var pass = Urp.PassOf(urp, shadowData);
                if (pass == null) { Why("no shadow pass object"); return; }
                // (a camera without shadows — the terminal feeds and the map — gets an empty shadow map, and the pass's lists
                // still hold the player camera's faces: drawn now, a face would be cached with no bias and stay dark)
                if (!shadowData.supportsAdditionalLightShadows || Urp.Empty(pass)) { Why("this camera draws no lamp shadows"); return; }
                var slices = Urp.Slices.GetValue(pass) as ShadowSliceData[];
                var sliceToLight = Urp.SliceToLight.GetValue(pass) as List<short>;
                var sliceToFace = Urp.SliceToFace.GetValue(pass) as List<byte>;
                var lightToVisible = Urp.LightToVisible.GetValue(pass) as short[];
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
                GeometryUtility.CalculateFrustumPlanes(cameraData.camera, s_CameraPlanes);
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
                    // (a tile per size: the two sharp lamps go between 1024² and 512² as the camera walks — one tile each, the
                    // other kept, so going back costs nothing; one tile per face redrew all six faces at every swap, 60 % of the
                    // redraws of scenario "spikes" and its long frames, 2026-12-04)
                    var key = (light, (int)sliceToFace[g], res);
                    var lightPos = (Vector3)vl.localToWorldMatrix.GetColumn(3);
                    bool known = m_Entries.TryGetValue(key, out var e);
                    // (a face no pixel of this camera can read — its pyramid out to the lamp's range wholly outside the
                    // camera's view — is neither merged nor drawn this frame: a pixel reads only the face its direction from
                    // the lamp falls in. Its tile keeps its version — a stale one is drawn when it is next seen — and its place)
                    if (!ShadowCache.FaceSeen(slice.viewMatrix, slice.projectionMatrix, lightPos, vl.range, s_CameraPlanes))
                    {
                        if (known) { e.Used = m_Frame; m_Entries[key] = e; }
                        continue;
                    }
                    bool stale = known && ShadowCache.CheckStale(ref e.Version, lightPos, vl.range);
                    bool moved = known && !stale && (!Same(e.View, slice.viewMatrix) || !Same(e.Proj, slice.projectionMatrix));
                    bool draw = !known || stale || moved;
                    if (Debug.isDebugBuild && draw) FrameEvents.Add(!known ? "cache new" : stale ? "cache stale" : "cache moved");
                    if (draw)
                    {
                        if (!known)
                        {
                            int at = m_Grid.Take(res);
                            while (at < 0 && EvictOldest(key)) at = m_Grid.Take(res);
                            if (at < 0) { if (Debug.isDebugBuild) FrameEvents.Add("cache full"); continue; } // (no room this frame: this face keeps only what moves)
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

            bool EvictOldest((Light, int, int) keep)
            {
                int oldest = int.MaxValue;
                (Light, int, int) victim = default;
                bool found = false;
                foreach (var (k, e) in m_Entries)
                    if (!k.Equals(keep) && e.Used < oldest && e.Used < m_Frame) { oldest = e.Used; victim = k; found = true; }
                if (!found) return false;
                m_Grid.Give(m_Entries[victim].At, m_Entries[victim].Size);
                m_Entries.Remove(victim);
                return true;
            }

            static readonly Plane[] s_CameraPlanes = new Plane[6];

            static bool Same(Matrix4x4 a, Matrix4x4 b)
            {
                for (int i = 0; i < 16; i++)
                    if (Mathf.Abs(a[i] - b[i]) > 1e-4f) return false;
                return true;
            }

            static readonly List<Material> s_Materials = new();
            static readonly Plane[] s_Planes = new Plane[6];

            static int s_Draws;
            static readonly List<int> s_InReach = new();
            static Vector3 s_ReachAt;
            static float s_Reach = -1f;
            static int s_Pass, s_ReachVersion = -1;
            static readonly Dictionary<Material, int> s_PassOf = new();
            static readonly List<(int material, int shape, int caster, int sub, int pass, Material mat, Mesh mesh, bool both)> s_FaceDraws = new();
            static readonly System.Comparison<(int material, int shape, int caster, int sub, int pass, Material mat, Mesh mesh, bool both)> s_ByMaterial =
                (a, b) => a.material != b.material ? a.material.CompareTo(b.material) : a.shape != b.shape ? a.shape.CompareTo(b.shape)
                    : a.caster != b.caster ? a.caster.CompareTo(b.caster) : a.sub.CompareTo(b.sub);

            /// <summary>Entering Play, which does not reload the code: the log timers and the reach cache as a fresh start has them.</summary>
            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            static void ResetStatics()
            {
                s_NextLog = 0f;
                s_Reported = false;
                s_NextWhy = 0f;
                s_Materials.Clear();
                s_PassOf.Clear();
                s_FaceDraws.Clear();
                s_Draws = 0;
                s_InReach.Clear();
                s_ReachAt = default;
                s_Reach = -1f;
                s_Pass = 0;
                s_ReachVersion = -1;
            }

            static void Execute(PassData d, UnsafeGraphContext ctx)
            {
                s_Draws = 0;
                s_Pass++; // (the reach list is good within this pass only: casters come and go between passes)
                var cmd = CommandBufferHelpers.GetNativeCommandBuffer(ctx.cmd);
                var casters = ShadowCache.Casters;
                var bounds = ShadowCache.CasterBounds;
                var filters = ShadowCache.CasterFilters;
                var places = ShadowCache.CasterPlaces;
                s_PassOf.Clear(); // (a material's caster pass is found by its name once a frame, not once a draw)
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
                    // (only what this face sees: a point lamp's face is a sixth of its sphere — every caster in reach for
                    // each of its six faces was thousands of draws when a room's lamps came in, the 30–140 ms frames of
                    // scenario "spikes", 2026-12-04. The planes are exact: the slice's projection is the plain GL-style one URP
                    // itself hands to SetViewProjectionMatrices, its fov guard band included; punctual shadows are not clamped)
                    GeometryUtility.CalculateFrustumPlanes(w.Proj * w.View, s_Planes);
                    // (the casters in the lamp's reach, by the bounds they were put in with: found once for the lamp's
                    // faces in a row, not for each face — and without asking thousands of renderers for their bounds)
                    if (at != s_ReachAt || reach != s_Reach || s_ReachVersion != s_Pass)
                    {
                        s_ReachAt = at;
                        s_Reach = reach;
                        s_ReachVersion = s_Pass;
                        s_InReach.Clear();
                        for (int c = 0; c < bounds.Count; c++)
                            if (bounds[c].SqrDistance(at) <= reach * reach) s_InReach.Add(c);
                    }
                    foreach (int c in s_InReach)
                    {
                        var r = casters[c];
                        if (r == null || !r.enabled || !GeometryUtility.TestPlanesAABB(s_Planes, bounds[c])) continue;
                        var mf = filters[c];
                        var mesh = mf != null ? mf.sharedMesh : null;
                        if (mesh == null || !r.gameObject.activeInHierarchy) continue;
                        // (each submesh with its own material's caster pass: a door or a drawer at rest has several)
                        r.GetSharedMaterials(s_Materials);
                        int subs = mesh.subMeshCount;
                        bool both = r.shadowCastingMode == ShadowCastingMode.TwoSided;
                        for (int sub = 0; sub < subs; sub++)
                        {
                            var mat = sub < s_Materials.Count && s_Materials[sub] != null ? s_Materials[sub] : d.Caster;
                            // (a material whose caster pass is off — glass, windows, decals: every transparent one — casts
                            // nothing in the pipeline; DrawMesh with the pass named would draw it all the same: closed glass doors
                            // at rest darkened the cupboard behind them)
                            int pass = d.CasterPass;
                            if (mat != d.Caster && !s_PassOf.TryGetValue(mat, out pass))
                                s_PassOf[mat] = pass = mat.GetShaderPassEnabled("ShadowCaster") ? mat.FindPass("ShadowCaster") : -1;
                            if (pass >= 0) s_FaceDraws.Add((mat.GetHashCode(), mesh.GetHashCode(), c, sub, pass, mat, mesh, both));
                        }
                    }
                    // (a material's draws one after another, then a mesh's: the nearest depth does not ask for an order, and a
                    // change of material between every two draws is what they cost)
                    s_FaceDraws.Sort(s_ByMaterial);
                    foreach (var f in s_FaceDraws)
                    {
                        cmd.DrawMesh(f.mesh, places[f.caster], f.mat, f.sub, f.pass);
                        if (!f.both) continue;
                        // a two-sided caster (a door's frame, ShadowRests.TrackFrame): its other faces too, as the pipeline draws it with
                        // culling off — the faces the pass culls, drawn with culling turned round; the nearest depth of the
                        // two draws is what the one would have left, whatever the pass's own cull
                        cmd.SetInvertCulling(true);
                        cmd.DrawMesh(f.mesh, places[f.caster], f.mat, f.sub, f.pass);
                        cmd.SetInvertCulling(false);
                    }
                    s_Draws += s_FaceDraws.Count;
                    s_FaceDraws.Clear();
                }
                if (drew)
                {
                    if (Debug.isDebugBuild) FrameEvents.Add("cache draws", s_Draws);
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
