// (Unity compiles its ray tracing library out of a player unless the build has this define: a player without it has no such scenario)
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
using Stealth.Configs;
using Stealth.Level;
using Stealth.Player;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.UnifiedRayTracing;
using Stealth.Game;
using static Stealth.Dev.DevAutomation;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): RtProofScenario.
    /// </summary>
    public sealed class RtProofScenarios : DevScenarioSet
    {
        internal RtProofScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>The spike's kernel (Editor/RtSpike), read from the bundle the proof's build makes.</summary>
        const string ShaderPath = "Assets/_Game/Editor/RtSpike/RtSpike.urtshader";
        const int Stride = 4;
        const GraphicsBuffer.Target Raw = GraphicsBuffer.Target.Raw;

        static readonly int WidthId = Shader.PropertyToID("_Width"), HeightId = Shader.PropertyToID("_Height"), OriginXId = Shader.PropertyToID("_OriginX"),
            OriginYId = Shader.PropertyToID("_OriginY"), FrustumId = Shader.PropertyToID("_Frustum"), CamToWorldId = Shader.PropertyToID("_CamToWorld"),
            ModeId = Shader.PropertyToID("_Mode"), SamplesId = Shader.PropertyToID("_Samples"), FrameId = Shader.PropertyToID("_Frame"),
            FixtureCountId = Shader.PropertyToID("_FixtureCount"), NeighboursId = Shader.PropertyToID("_Neighbours"), CellId = Shader.PropertyToID("_Cell"), CellBId = Shader.PropertyToID("_CellB"),
            TexelsId = Shader.PropertyToID("_Texels"), TexelBaseId = Shader.PropertyToID("_TexelBase"), TexelCountId = Shader.PropertyToID("_TexelCount"),
            FixturesId = Shader.PropertyToID("_Fixtures"), OutId = Shader.PropertyToID("_Out"), AlbedoId = Shader.PropertyToID("_Albedo"), OtherRoomsId = Shader.PropertyToID("_OtherRooms"), BakeCutId = Shader.PropertyToID("_BakeCut"), AxisId = Shader.PropertyToID("_Axis"),
            PlanNXId = Shader.PropertyToID("_PlanNX"), PlanNZId = Shader.PropertyToID("_PlanNZ"), GridZId = Shader.PropertyToID("_GridZ"), LayerBaseId = Shader.PropertyToID("_LayerBase"),
            GridMinId = Shader.PropertyToID("_GridMin");

        struct Fixture
        {
            public Vector3 Face;
            public float HalfX, HalfZ, FloorY, Reach;
            public Vector3 Radiance;
            public Rect Room;
            public int RoomId;
        }

        RayTracingContext m_Context;
        IRayTracingShader m_Shader;
        IRayTracingAccelStruct m_Accel;
        GraphicsBuffer m_Scratch, m_Fixtures, m_NoTexels;
        RenderTexture m_Tiny;
        AssetBundle m_Bundle;
        bool m_ReadFailed;
        readonly List<Object> m_Made = new();

        /// <summary>
        /// The scenario "rtproof" (2026-12-22, reports/Lighting tiers night experiments.md): does Unity's software ray tracer
        /// (UnifiedRayTracing's compute backend) run in a built player on D3D11, over a house as the game builds it — merged
        /// and statically batched meshes, content loaded from the archive — and what does it cost there. A new house
        /// (-housekind, Hospital), its shadow casters into a ray tracing structure (every mesh asked for buffers a compute
        /// shader can read: which let themselves be, by kind, in the log), then the spike's kernel from a bundle (-rtbundle
        /// path): a room's picture by rays next to the game's own from the same eye, a frame's cost at 1440p, and the
        /// whole house's lamp light baked on surface points as a level's load would. -rawmeshes: the batcher asks for such
        /// buffers when it makes its meshes (else they are asked for afterwards). -room id: the room shot (else the one
        /// with the most fixtures). Pictures and timings only; nothing is kept. -samples path: instead of the pictures and
        /// the timings, the fixtures' own light by rays at the points of a "roomexport" run (<see cref="RaysAtSamples"/>).
        /// </summary>
        internal IEnumerator RtProofScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            // (the switch is set inside: whatever stops the scenario from here on, the next house is built as the game builds it)
            try
            {
                MeshBatcher.RawBuffers = Arg("-rawmeshes") != null; // (the house built next)
                var kind = System.Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Hospital;
                Log($"rtproof: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, compute shaders {SystemInfo.supportsComputeShaders}; the batcher asks for raw buffers: {MeshBatcher.RawBuffers}");
                yield return new WaitForSeconds(6f);
                var before = ActiveLevel.Layout;
                GameManager.Instance.StartHouseServer(kind);
                float t0 = Time.realtimeSinceStartup;
                while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                yield return new WaitForSeconds(12f);
                var layout = ActiveLevel.Layout;
                if (layout == null || layout == before) { Log("rtproof: FAILED - the house did not load"); yield break; }
                // (the props and the decor are merged in budgeted steps after the house stands: the structure wants the whole of it)
                t0 = Time.realtimeSinceStartup;
                while (!(ActiveLevel.Ready && PropBatches.Complete) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                Log($"rtproof: house ready {ActiveLevel.Ready}, props merged {PropBatches.Complete} ({PropBatches.Merged} renderers into {PropBatches.Renderers})");
                var steps = Steps(layout);
                while (true)
                {
                    // (an exception in a step must still free the GPU's buffers, and say so in the log's own words)
                    bool more;
                    try { more = steps.MoveNext(); }
                    catch (System.Exception e) { Log($"rtproof: FAILED - {e.GetType().Name}: {e.Message}"); UnityEngine.Debug.LogException(e); break; }
                    if (!more) break;
                    yield return steps.Current;
                }
            }
            finally
            {
                Release();
                MeshBatcher.RawBuffers = false;
                RoomCulling.Enabled = true;
            }
        }

        void Release()
        {
            m_Scratch?.Dispose();
            m_Fixtures?.Dispose();
            m_NoTexels?.Dispose();
            m_Accel?.Dispose();
            m_Context?.Dispose();
            m_Scratch = m_Fixtures = m_NoTexels = null;
            m_Accel = null;
            m_Context = null;
            foreach (var o in m_Made)
            {
                if (o == null) continue;
                if (o is RenderTexture rt) rt.Release();
                Object.Destroy(o);
            }
            m_Made.Clear();
            m_Tiny = null;
            if (m_Bundle != null) m_Bundle.Unload(true);
            m_Bundle = null;
        }

        IEnumerator Steps(LevelLayout layout)
        {
            var watch = Stopwatch.StartNew();
            var rooms = layout.Rooms.ToDictionary(r => r.Id);
            Log($"rtproof: house seed {layout.Seed}, {layout.Rooms.Count} rooms");

            // the library's own shaders and the kernel: from the bundle (a player keeps none of them otherwise)
            string bundlePath = Arg("-rtbundle");
            m_Bundle = !string.IsNullOrEmpty(bundlePath) && File.Exists(bundlePath) ? AssetBundle.LoadFromFile(bundlePath) : null;
            if (m_Bundle == null) { Log($"rtproof: FAILED - no shader bundle at '{bundlePath}' (-rtbundle)"); yield break; }
            var resources = new RayTracingResources();
            resources.LoadFromAssetBundle(m_Bundle);
            var lacking = new (string name, ComputeShader shader)[]
            {
                ("geometryPoolKernels", resources.geometryPoolKernels), ("copyBuffer", resources.copyBuffer), ("copyPositions", resources.copyPositions),
                ("bitHistogram", resources.bitHistogram), ("blockReducePart", resources.blockReducePart), ("blockScan", resources.blockScan),
                ("buildHlbvh", resources.buildHlbvh), ("restructureBvh", resources.restructureBvh), ("scatter", resources.scatter),
            }.Where(p => p.shader == null).Select(p => p.name).ToList();
            if (lacking.Count > 0) { Log($"rtproof: FAILED - the bundle lacks {string.Join(", ", lacking)}"); yield break; }
            if (RayTracingContext.GetCapabilities(RayTracingBackend.Compute) == CapabilityMask.None) { Log("rtproof: FAILED - the compute backend is not supported on this device"); yield break; }
            m_Context = new RayTracingContext(RayTracingBackend.Compute, resources);
            if (m_Bundle.LoadAsset<ComputeShader>(ShaderPath) == null) { Log($"rtproof: FAILED - the bundle has no compute shader at {ShaderPath}"); yield break; }
            m_Shader = m_Context.LoadRayTracingShaderFromAssetBundle(m_Bundle, ShaderPath);
            m_Accel = m_Context.CreateAccelerationStructure(new AccelerationStructureOptions());
            Log("rtproof: the ray tracing context, the kernel and an empty structure are made");

            // the fixtures, as the spike reads them: every ceiling lamp as the rectangle of its diffusers
            var lampRenderers = new HashSet<Renderer>();
            var fixtures = new List<Fixture>();
            var bakeFixtures = new List<Fixture>();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null) continue;
                foreach (var r in lamp.GetComponentsInChildren<Renderer>(true)) lampRenderers.Add(r);
                bool has = false;
                var box = new Bounds();
                if (lamp.Panels != null)
                    foreach (var p in lamp.Panels)
                    {
                        if (p == null) continue;
                        lampRenderers.Add(p);
                        if (!has) { box = p.bounds; has = true; } else box.Encapsulate(p.bounds);
                    }
                if (!has) box = new Bounds(lamp.transform.position + Vector3.down * PanelLights.FaceDrop, new Vector3(2f * PanelLights.HalfWidth, 0.02f, 2f * PanelLights.HalfDepth));
                var light = lamp.GetComponentInChildren<Light>(true);
                var colour = lamp.Output;
                bool lit = !lamp.Dead && colour.maxColorComponent > 1e-4f;
                if (!lit) colour = Color.white;
                float hx = Mathf.Max(box.extents.x, 0.05f), hz = Mathf.Max(box.extents.z, 0.05f);
                var f = new Fixture
                {
                    Face = new Vector3(box.center.x, box.min.y, box.center.z), HalfX = hx, HalfZ = hz,
                    Reach = light != null ? light.range : 8f,
                    Radiance = new Vector3(colour.r, colour.g, colour.b) / (4f * hx * hz),
                    RoomId = lamp.Room,
                    Room = new Rect(box.center.x - 50f, box.center.z - 50f, 100f, 100f),
                };
                f.FloorY = LevelLayout.FloorY(LevelLayout.FloorOf(f.Face.y - 1f)) - 0.3f;
                if (rooms.TryGetValue(lamp.Room, out var room))
                {
                    f.Room = Rect.MinMaxRect(room.Bounds.xMin - 0.1f, room.Bounds.yMin - 0.1f, room.Bounds.xMax + 0.1f, room.Bounds.yMax + 0.1f);
                    f.FloorY = LevelLayout.FloorY(room.Floor) - 0.3f;
                }
                if (lit) fixtures.Add(f);
                if (!lamp.Dead) bakeFixtures.Add(f);
            }
            Log($"rtproof: fixtures {fixtures.Count} lit, {bakeFixtures.Count} that can burn");
            if (fixtures.Count == 0) { Log("rtproof: FAILED - no lit fixtures in the house"); yield break; }

            // the room shot, and the game's own picture of it (the house as the game shows it: its culling still on)
            PlanRoom shot = int.TryParse(Arg("-room"), out int asked) && rooms.TryGetValue(asked, out var named) ? named
                : fixtures.GroupBy(f => f.RoomId).Where(g => rooms.TryGetValue(g.Key, out var r) && r.Levels == 1).OrderByDescending(g => g.Count()).Select(g => rooms[g.Key]).FirstOrDefault();
            if (shot == null) { Log("rtproof: FAILED - no room to shoot"); yield break; }
            var centre = shot.Center;
            var from = Vector3.Lerp(centre, new Vector3(shot.Bounds.xMin, centre.y, shot.Bounds.yMin), 0.75f) + Vector3.up * 0.05f;
            LookFrom(from, centre + Vector3.up * 0.9f);
            Log($"rtproof: room {shot.Type} {shot.Id}, {shot.Area:0} m², floor {shot.Floor}, {fixtures.Count(f => f.RoomId == shot.Id)} fixtures");
            yield return new WaitForSeconds(4f);
            yield return Shot("game_before");
            var eye = Me != null ? Me.Camera : null;
            if (eye == null) { Log("rtproof: FAILED - no camera"); yield break; }
            var camToWorld = Matrix4x4.TRS(eye.transform.position, eye.transform.rotation, new Vector3(1f, 1f, -1f));
            float tan = Mathf.Tan(0.5f * eye.fieldOfView * Mathf.Deg2Rad);
            var eyeAt = eye.transform.position;

            // the structure: everything that casts a shadow in the whole house, but the lamps themselves and what is see-through
            RoomCulling.Enabled = false; // (the culling hides rooms out of sight with forceRenderingOff: all of them now)
            yield return null;
            yield return null;
            yield return new WaitForSeconds(1f);
            var meshes = new Dictionary<Mesh, bool>();
            var kinds = new SortedDictionary<string, (int meshes, long triangles)>();
            // a merged mesh with a cut-out material keeps casting, and its solid submeshes are in its group's shadow mesh
            // too (MeshBatcher.BakeShadowsSteps): those go in once, by the shadow mesh
            var merged = new HashSet<Renderer>();
            var twice = new HashSet<Renderer>();
            foreach (var list in new[] { PropBatches.Batches, StyleDecor.Batches })
            {
                var own = new List<MeshRenderer>();
                foreach (var go in list) if (go != null && go.TryGetComponent<MeshRenderer>(out var held)) own.Add(held);
                bool proxies = own.Any(x => x.shadowCastingMode == ShadowCastingMode.ShadowsOnly);
                foreach (var mr in own)
                {
                    merged.Add(mr);
                    if (proxies && mr.shadowCastingMode != ShadowCastingMode.ShadowsOnly) twice.Add(mr);
                }
            }
            int doubled = 0;
            // "-pieces": the house as the editor tool saw it — every merged thing by its own mesh, no merged mesh
            bool pieces = Arg("-pieces") != null;
            var refusedBy = new Dictionary<Mesh, (int instances, long triangles)>();
            var refusedOn = new Dictionary<Mesh, string>();
            int instances = 0, skipped = 0, refused = 0;
            long triangles = 0, refusedTriangles = 0;
            uint id = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                var mesh = r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                bool piece = pieces && PropBatches.IsMerged(r);
                if (mesh == null || !r.enabled || (r.forceRenderingOff && !piece) || r.shadowCastingMode == ShadowCastingMode.Off || lampRenderers.Contains(r)) { skipped++; continue; }
                if (pieces && merged.Contains(r)) { skipped++; continue; }
                if (r.GetComponentInParent<PlayerController>() != null) { skipped++; continue; } // (the eye stands inside its own body)
                // (a statically batched renderer shows a run of its batch's submeshes, already in the batch root's space)
                bool batched = r.isPartOfStaticBatch;
                var mats = r.sharedMaterials;
                int start = batched ? r.subMeshStartIndex : 0;
                int count = batched ? Mathf.Min(mats.Length, mesh.subMeshCount - start) : mesh.subMeshCount;
                if (!meshes.TryGetValue(mesh, out bool ok))
                {
                    ok = MakeRaw(mesh, out string how);
                    meshes[mesh] = ok;
                    long all = 0;
                    for (int s = 0; s < mesh.subMeshCount; s++) all += mesh.GetIndexCount(s) / 3;
                    string key = $"{(batched ? "static batch" : r.shadowCastingMode == ShadowCastingMode.ShadowsOnly ? "shadow-only mesh" : "other mesh")}, {how}";
                    kinds[key] = kinds.TryGetValue(key, out var was) ? (was.meshes + 1, was.triangles + all) : (1, all);
                }
                for (int s = 0; s < count; s++)
                {
                    var m = s < mats.Length ? mats[s] : null;
                    if (m != null && m.renderQueue >= 3000) { skipped++; continue; }
                    if (twice.Contains(r) && MeshBatcher.CastsSolid(m)) { doubled++; continue; }
                    long tris = mesh.GetIndexCount(start + s) / 3;
                    if (!ok)
                    {
                        refused++; refusedTriangles += tris;
                        refusedBy[mesh] = refusedBy.TryGetValue(mesh, out var rb) ? (rb.instances + 1, rb.triangles + tris) : (1, tris);
                        if (!refusedOn.ContainsKey(mesh)) refusedOn[mesh] = $"{r.transform.root.name} / {(r.transform.parent != null ? r.transform.parent.name : "-")} / {r.name}";
                        continue;
                    }
                    m_Accel.AddInstance(new MeshInstanceDesc(mesh, start + s) { localToWorldMatrix = r.localToWorldMatrix, instanceID = id++, enableTriangleCulling = false });
                    instances++;
                    triangles += tris;
                }
            }
            foreach (var kv in kinds) Log($"rtproof: meshes - {kv.Key}: {kv.Value.meshes} meshes, {kv.Value.triangles} triangles in them");
            foreach (var kv in refusedBy.OrderByDescending(x => x.Value.triangles).Take(16))
                Log($"rtproof: refused - {kv.Key.name}: {kv.Value.instances} instances, {kv.Value.triangles} triangles (first on {refusedOn[kv.Key]})");
            Log($"rtproof: the house by {(pieces ? "its unmerged pieces" : "its merged meshes")}");
            Log($"rtproof: structure of {instances} instances, {triangles} triangles ({skipped} left out as in the editor, {doubled} more that a shadow mesh stands for); REFUSED {refused} instances, {refusedTriangles} triangles (their meshes' buffers cannot be read by a compute shader)");
            if (instances == 0) { Log("rtproof: FAILED - no mesh of the house can go into the structure"); yield break; }

            const int Wide = 2560, High = 1440, Side = 1024;
            m_Scratch = RayTracingHelper.CreateScratchBufferForBuildAndDispatch(m_Accel, m_Shader, Wide, High, 1);
            var target = Texture(Wide, High);
            var small = Texture(1280, 720);
            var baked = Texture(Side, Side);
            watch.Restart();
            var build = new CommandBuffer { name = "RtProof build" };
            m_Accel.Build(build, m_Scratch);
            Graphics.ExecuteCommandBuffer(build);
            build.Dispose();
            Sync();
            Log($"rtproof: structure built in {watch.Elapsed.TotalMilliseconds:0} ms (scratch {(m_Scratch != null ? m_Scratch.count * (long)m_Scratch.stride / 1048576.0 : 0):0.0} MB)");
            yield return null;

            string samplesPath = Arg("-samples");
            if (!string.IsNullOrEmpty(samplesPath))
            {
                var raySteps = RaysAtSamples(samplesPath, layout, fixtures, baked, refused, refusedTriangles);
                while (raySteps.MoveNext()) yield return raySteps.Current;
                RoomCulling.Enabled = true;
                yield break;
            }

            // the view's fixtures: its floor's, within 30 m of the eye
            var near = fixtures.Where(f => Mathf.Abs(f.FloorY + 0.3f - LevelLayout.FloorY(shot.Floor)) < 0.5f && (f.Face - eyeAt).magnitude < 30f).ToList();
            SetFixtures(near);
            Vector4 Frustum(RenderTexture rt) => new(-tan * rt.width / rt.height, tan * rt.width / rt.height, -tan, tan);
            void Shoot(RenderTexture rt, int mode, int samples, int frame, bool neighbours, int tile)
            {
                for (int oy = 0; oy < rt.height; oy += tile)
                    for (int ox = 0; ox < rt.width; ox += tile)
                    {
                        var cmd = new CommandBuffer { name = "RtProof" };
                        m_Shader.SetAccelerationStructure(cmd, "_AccelStruct", m_Accel);
                        m_Shader.SetIntParam(cmd, WidthId, rt.width);
                        m_Shader.SetIntParam(cmd, HeightId, rt.height);
                        m_Shader.SetIntParam(cmd, OriginXId, ox);
                        m_Shader.SetIntParam(cmd, OriginYId, oy);
                        m_Shader.SetVectorParam(cmd, FrustumId, Frustum(rt));
                        m_Shader.SetMatrixParam(cmd, CamToWorldId, camToWorld);
                        m_Shader.SetIntParam(cmd, ModeId, mode);
                        m_Shader.SetIntParam(cmd, SamplesId, samples);
                        m_Shader.SetIntParam(cmd, FrameId, frame);
                        m_Shader.SetIntParam(cmd, FixtureCountId, near.Count);
                        m_Shader.SetIntParam(cmd, NeighboursId, neighbours ? 1 : 0);
                        m_Shader.SetIntParam(cmd, TexelBaseId, 0);
                        m_Shader.SetIntParam(cmd, TexelCountId, 0);
                        m_Shader.SetFloatParam(cmd, CellId, 0.25f);
                        m_Shader.SetFloatParam(cmd, CellBId, 0.5f);
                        m_Shader.SetFloatParam(cmd, AlbedoId, 0.5f);
                        m_Shader.SetFloatParam(cmd, OtherRoomsId, 1f);
                        m_Shader.SetBufferParam(cmd, FixturesId, m_Fixtures);
                        // (the bake's list, unread here: a dispatch with a buffer of the shader's unset is refused)
                        m_NoTexels ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, 16);
                        m_Shader.SetBufferParam(cmd, TexelsId, m_NoTexels);
                        m_Shader.SetTextureParam(cmd, OutId, rt);
                        m_Shader.Dispatch(cmd, m_Scratch, (uint)Mathf.Min(tile, rt.width - ox), (uint)Mathf.Min(tile, rt.height - oy), 1);
                        Graphics.ExecuteCommandBuffer(cmd);
                        cmd.Dispose();
                        if (tile < rt.width) Sync(); // (a slow picture: a tile at a time, so no one dispatch runs for seconds)
                    }
            }

            // the pictures: what the rays meet (the surfaces' normals), the fixtures' light with nothing hiding it, and with rays
            Shoot(small, 0, 0, 0, false, 128);
            var normals = Read(small);
            int met = 0;
            for (int i = 0; i < normals.Length; i += 4) if (normals[i] + normals[i + 1] + normals[i + 2] > 1e-4f) met++;
            SavePng(normals, small.width, small.height, -1f, Path.Combine(Auto.ShotDir, "rtproof_rays_normals.png"));
            Log($"rtproof: picture by rays - {100.0 * met / (small.width * small.height):0.0} % of pixels meet a surface");
            yield return null;
            Shoot(small, 1, 0, 0, true, 128);
            var open = Read(small);
            float gain = Gain(open);
            SavePng(open, small.width, small.height, gain, Path.Combine(Auto.ShotDir, "rtproof_rays_no_shadows.png"));
            yield return null;
            for (int f = 0; f < 4; f++) { Shoot(small, 1, 16, f, true, 128); yield return null; }
            var shadowed = Read(small);
            SavePng(shadowed, small.width, small.height, gain, Path.Combine(Auto.ShotDir, "rtproof_rays_shadows.png"));
            double sumOpen = 0, sumShadowed = 0;
            for (int i = 0; i < open.Length; i += 4) { sumOpen += open[i] + open[i + 1] + open[i + 2]; sumShadowed += shadowed[i] + shadowed[i + 1] + shadowed[i + 2]; }
            Log($"rtproof: picture by rays - the fixtures' light with shadows is {100.0 * sumShadowed / System.Math.Max(sumOpen, 1e-9):0.0} % of it without");
            yield return null;

            // what a frame of it costs at 1440p: the dispatch alone, six in a row, the GPU waited for at the end
            var runs = new (string name, int mode, int samples, bool neighbours)[]
            {
                ("surface only (3 rays)", 0, 0, false),
                ("every fixture of the room, 1 ray each", 1, 1, false),
                ("every fixture in reach, 1 ray each", 1, 1, true),
                ("1 ray a pixel, picked", 2, 1, true),
            };
            foreach (var run in runs)
            {
                for (int i = 0; i < 3; i++) Shoot(target, run.mode, run.samples, 0, run.neighbours, 1 << 20);
                Sync();
                const int n = 6;
                watch.Restart();
                for (int i = 0; i < n; i++) Shoot(target, run.mode, run.samples, 0, run.neighbours, 1 << 20);
                Sync();
                double ms = watch.Elapsed.TotalMilliseconds / n;
                var px = Read(target);
                double sum = 0;
                for (int i = 3; i < px.Length; i += 4) sum += px[i];
                Log($"rtproof: cost {Wide}x{High}: {run.name}: {ms:0.00} ms, {sum / (Wide * High):0.00} rays a pixel ({sum / 1e6:0.0} M rays, {sum / ms / 1e3:0} M rays/s)");
                yield return null;
            }

            // the whole house's lamp light baked as its load would bake it: a point every `cell` of each room's floor and walls
            // and of the boxes of what stands in it, each fixture of the room by `samples` rays
            bakeFixtures.Sort((x, y) => x.RoomId.CompareTo(y.RoomId));
            var first = new Dictionary<int, (int first, int count)>();
            for (int i = 0; i < bakeFixtures.Count; i++)
                first[bakeFixtures[i].RoomId] = first.TryGetValue(bakeFixtures[i].RoomId, out var fc) ? (fc.first, fc.count + 1) : (i, 1);
            SetFixtures(bakeFixtures);
            var boxes = new List<Bounds>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                // (a merged prop's own renderer is hidden, its box is still the prop's; the merged meshes themselves are no prop)
                if (!r.enabled || (r.forceRenderingOff && !PropBatches.IsMerged(r)) || r.shadowCastingMode == ShadowCastingMode.Off || lampRenderers.Contains(r) || r.isPartOfStaticBatch || merged.Contains(r)) continue;
                if (r.GetComponentInParent<PlayerController>() != null) continue;
                var size = r.bounds.size;
                if (Mathf.Max(size.x, size.y, size.z) > 3f || Mathf.Max(size.x, size.y, size.z) < 0.15f) continue;
                boxes.Add(r.bounds);
            }
            foreach (float cell in new[] { 0.2f, 0.1f })
            {
                var texels = new List<Vector4>();
                long floorTexels = 0, wallTexels = 0;
                void Add(Vector3 p, Vector3 normal, (int first, int count) of)
                {
                    texels.Add(new Vector4(p.x, p.y, p.z, of.first));
                    texels.Add(new Vector4(normal.x, normal.y, normal.z, of.count));
                }
                foreach (var room in rooms.Values)
                {
                    var b = room.Bounds;
                    float y0 = LevelLayout.FloorY(room.Floor), tall = LevelMetrics.WallHeight * Mathf.Max(room.Levels, 1);
                    int nx = Mathf.Max(1, Mathf.RoundToInt(b.width / cell)), nz = Mathf.Max(1, Mathf.RoundToInt(b.height / cell)), ny = Mathf.Max(1, Mathf.RoundToInt(tall / cell));
                    if (!first.TryGetValue(room.Id, out var of)) continue;
                    for (int z = 0; z < nz; z++)
                        for (int x = 0; x < nx; x++)
                            Add(new Vector3(b.xMin + (x + 0.5f) * cell, y0 + 0.01f, b.yMin + (z + 0.5f) * cell), Vector3.up, of);
                    floorTexels += (long)nx * nz;
                    const float inset = 0.17f; // (the room's rectangle runs along the walls' axes)
                    for (int y = 0; y < ny; y++)
                    {
                        float h = y0 + (y + 0.5f) * cell;
                        for (int x = 0; x < nx; x++)
                        {
                            Add(new Vector3(b.xMin + (x + 0.5f) * cell, h, b.yMin + inset), Vector3.forward, of);
                            Add(new Vector3(b.xMin + (x + 0.5f) * cell, h, b.yMax - inset), Vector3.back, of);
                        }
                        for (int z = 0; z < nz; z++)
                        {
                            Add(new Vector3(b.xMin + inset, h, b.yMin + (z + 0.5f) * cell), Vector3.right, of);
                            Add(new Vector3(b.xMax - inset, h, b.yMin + (z + 0.5f) * cell), Vector3.left, of);
                        }
                    }
                    wallTexels += 2L * (nx + nz) * ny;
                }
                int shell = texels.Count / 2;
                foreach (var box in boxes)
                {
                    var c = box.center;
                    PlanRoom home = null;
                    foreach (var room in rooms.Values)
                        if (room.Bounds.Contains(new Vector2(c.x, c.z)) && c.y > LevelLayout.FloorY(room.Floor) - 0.1f && c.y < LevelLayout.FloorY(room.Floor) + LevelMetrics.WallHeight * Mathf.Max(room.Levels, 1)) { home = room; break; }
                    if (home == null || !first.TryGetValue(home.Id, out var of)) continue;
                    int nx = Mathf.Max(1, Mathf.RoundToInt(box.size.x / cell)), ny = Mathf.Max(1, Mathf.RoundToInt(box.size.y / cell)), nz = Mathf.Max(1, Mathf.RoundToInt(box.size.z / cell));
                    for (int z = 0; z < nz; z++)
                        for (int x = 0; x < nx; x++)
                            Add(new Vector3(box.min.x + (x + 0.5f) * box.size.x / nx, box.max.y, box.min.z + (z + 0.5f) * box.size.z / nz), Vector3.up, of);
                    for (int y = 0; y < ny; y++)
                    {
                        float h = box.min.y + (y + 0.5f) * box.size.y / ny;
                        for (int x = 0; x < nx; x++)
                        {
                            Add(new Vector3(box.min.x + (x + 0.5f) * box.size.x / nx, h, box.min.z), Vector3.back, of);
                            Add(new Vector3(box.min.x + (x + 0.5f) * box.size.x / nx, h, box.max.z), Vector3.forward, of);
                        }
                        for (int z = 0; z < nz; z++)
                        {
                            Add(new Vector3(box.min.x, h, box.min.z + (z + 0.5f) * box.size.z / nz), Vector3.left, of);
                            Add(new Vector3(box.max.x, h, box.min.z + (z + 0.5f) * box.size.z / nz), Vector3.right, of);
                        }
                    }
                }
                int points = texels.Count / 2;
                var texelBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, texels.Count, 16);
                try
                {
                    texelBuffer.SetData(texels);
                    Log($"rtproof: bake cell {cell * 100f:0} cm: {points / 1e6:0.00} M points ({floorTexels / 1e6:0.00} M of floors, {wallTexels / 1e6:0.00} M of walls, {(points - shell) / 1e6:0.00} M on {boxes.Count} boxes of what stands in the rooms), {bakeFixtures.Count} fixtures in {first.Count} rooms");
                    yield return null;
                    int chunks = (points + Side * Side - 1) / (Side * Side);
                    void Chunk(int chunk, int samples)
                    {
                        var cmd = new CommandBuffer { name = "RtProof bake" };
                        m_Shader.SetAccelerationStructure(cmd, "_AccelStruct", m_Accel);
                        m_Shader.SetIntParam(cmd, WidthId, Side);
                        m_Shader.SetIntParam(cmd, HeightId, Side);
                        m_Shader.SetIntParam(cmd, OriginXId, 0);
                        m_Shader.SetIntParam(cmd, OriginYId, 0);
                        m_Shader.SetVectorParam(cmd, FrustumId, Frustum(baked));
                        m_Shader.SetMatrixParam(cmd, CamToWorldId, camToWorld);
                        m_Shader.SetIntParam(cmd, ModeId, 8);
                        m_Shader.SetIntParam(cmd, SamplesId, samples);
                        m_Shader.SetIntParam(cmd, FrameId, 0);
                        m_Shader.SetIntParam(cmd, FixtureCountId, bakeFixtures.Count);
                        m_Shader.SetIntParam(cmd, NeighboursId, 0);
                        m_Shader.SetIntParam(cmd, TexelBaseId, chunk * Side * Side);
                        m_Shader.SetIntParam(cmd, TexelCountId, points);
                        m_Shader.SetFloatParam(cmd, BakeCutId, 2e-3f);
                        m_Shader.SetFloatParam(cmd, CellId, cell);
                        m_Shader.SetFloatParam(cmd, CellBId, 0.5f);
                        m_Shader.SetFloatParam(cmd, AlbedoId, 0.5f);
                        m_Shader.SetFloatParam(cmd, OtherRoomsId, 1f);
                        m_Shader.SetBufferParam(cmd, FixturesId, m_Fixtures);
                        m_Shader.SetBufferParam(cmd, TexelsId, texelBuffer);
                        m_Shader.SetTextureParam(cmd, OutId, baked);
                        m_Shader.Dispatch(cmd, m_Scratch, Side, Side, 1);
                        Graphics.ExecuteCommandBuffer(cmd);
                        cmd.Dispose();
                    }
                    foreach (int samples in new[] { 4, 16 })
                    {
                        // the rays it takes and how much of it is lit (read back a chunk at a time; not timed)
                        double rays = 0;
                        long lit = 0;
                        for (int chunk = 0; chunk < chunks; chunk++)
                        {
                            Chunk(chunk, samples);
                            var px = Read(baked);
                            for (int i = 0; i < px.Length; i += 4) { rays += px[i + 3]; if (px[i] + px[i + 1] + px[i + 2] > 1e-4f) lit++; }
                            yield return null;
                        }
                        // the bake itself: every chunk one after another, the GPU waited for after each
                        double best = double.MaxValue;
                        for (int pass = 0; pass < 3; pass++)
                        {
                            watch.Restart();
                            for (int chunk = 0; chunk < chunks; chunk++) { Chunk(chunk, samples); Sync(); }
                            best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds);
                            yield return null;
                        }
                        Log($"rtproof: bake cell {cell * 100f:0} cm, {samples} rays a fixture: {best:0} ms for the house ({chunks} dispatches), {rays / 1e6:0} M rays ({rays / best / 1e3:0} M rays/s), {100.0 * lit / points:0} % of points get any light");
                    }
                }
                finally { texelBuffer.Dispose(); }
            }

            // the game after it: its meshes were asked for other buffers — does it still draw them
            RoomCulling.Enabled = true;
            yield return new WaitForSeconds(3f);
            yield return Shot("game_after");
            Log($"rtproof: OK - the software ray tracer ran in this player ({SystemInfo.graphicsDeviceType}); {refused} instances of {instances + refused} were refused");
        }

        /// <summary>
        /// The mesh's buffers readable by a compute shader (the software ray tracer copies positions on the GPU): asked
        /// for now if they are not, and looked at as the GPU has them. <paramref name="how"/>: for the log.
        /// </summary>
        static bool MakeRaw(Mesh mesh, out string how)
        {
            bool had = (mesh.vertexBufferTarget & Raw) != 0 && (mesh.indexBufferTarget & Raw) != 0;
            string error = null;
            if (!had)
            {
                try { mesh.vertexBufferTarget |= Raw; mesh.indexBufferTarget |= Raw; }
                catch (System.Exception e) { error = e.GetType().Name; }
            }
            bool ok = false;
            try
            {
                int stream = mesh.GetVertexAttributeStream(VertexAttribute.Position);
                using var vertices = stream >= 0 ? mesh.GetVertexBuffer(stream) : null;
                using var indices = mesh.GetIndexBuffer();
                ok = vertices != null && indices != null && (vertices.target & Raw) != 0 && (indices.target & Raw) != 0;
            }
            catch (System.Exception e) { error = e.GetType().Name; }
            how = $"{(mesh.isReadable ? "kept in system memory" : "on the GPU only")}: {(had && ok ? "raw buffers already" : ok ? "raw buffers on asking now" : "REFUSED")}{(error != null ? $" ({error})" : "")}";
            return ok;
        }

        [System.Serializable] sealed class RaySample { public int x, y; public float[] position, normal; }
        [System.Serializable] sealed class RayScene { public int seed, room; public string roomType; public List<RaySample> samples; }
        [System.Serializable] sealed class RayRow { public int x, y; public float[] open, seen, ownOpen, ownSeen, grid, five, three; }

        /// <summary>Rays a fixture from a point of a shadow grid (4 x 4 over its face), as a bake at load would spend.</summary>
        const int GridRays = 16;
        /// <summary>The largest grid the trial traces (a fine cell over a big hall would be a list of gigabytes).</summary>
        const int MostGridPoints = 2_500_000;

        /// <summary>
        /// A grid of points in the air round a room's samples, each holding the share of the room's fixtures' light that
        /// arrives there: what a bake at load would keep in a 3D texture, read back here as a shader would read it (between
        /// the eight points round a place half a cell out from the surface; a point with no value of its own — inside a
        /// solid, or lit by no fixture — takes its neighbours' mean). The first layer of points stands half a cell over the
        /// room's floor, the columns on multiples of the cell. Three ways of storing are held side by side: one value a
        /// point, five (a surface facing +x, -x, up, +z, -z), and three (up, across x, across z: the side that faces away
        /// from the solid the point stands by).
        /// </summary>
        sealed class ShadeGrid
        {
            /// <summary>The kernel's passes: a surface facing anywhere, +x, -x, +y, +z, -z.</summary>
            public const int Axes = 6;
            /// <summary>Ways of storing compared: one value, five facings, three.</summary>
            public const int Ways = 3;
            const int Any = 0, PlusX = 1, MinusX = 2, Up = 3, PlusZ = 4, MinusZ = 5, AcrossX = 6, AcrossZ = 7, Channels = 8;

            public readonly float Cell;
            public readonly int NX, NY, NZ;
            public int Buried;
            readonly Vector3 m_Min;
            readonly float[][] m_Filled = new float[Channels][];

            public int Count => NX * NY * NZ;

            public ShadeGrid(List<RaySample> samples, float floorY, float cell)
            {
                Cell = cell;
                Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                foreach (var s in samples)
                {
                    var p = new Vector3(s.position[0], s.position[1], s.position[2]);
                    lo = Vector3.Min(lo, p);
                    hi = Vector3.Max(hi, p);
                }
                const int Margin = 2;
                m_Min = new Vector3((Mathf.Floor(lo.x / cell) - Margin) * cell, floorY + (Mathf.Floor((lo.y - floorY) / cell) - Margin) * cell, (Mathf.Floor(lo.z / cell) - Margin) * cell);
                NX = Mathf.CeilToInt((hi.x - m_Min.x) / cell) + Margin;
                NY = Mathf.CeilToInt((hi.y - m_Min.y) / cell) + Margin;
                NZ = Mathf.CeilToInt((hi.z - m_Min.z) / cell) + Margin;
            }

            /// <summary>A storey of the house's grid as the kernel baked it (mode 11: up, across x, across z, has a value; x by x, z by z, layer after layer).</summary>
            public ShadeGrid(Vector3 min, int nx, int ny, int nz, float cell, float[] baked)
            {
                Cell = cell;
                m_Min = min;
                NX = nx;
                NY = ny;
                NZ = nz;
                var share = new[] { new float[Count], new float[Count], new float[Count] };
                var valid = new bool[Count];
                for (int y = 0; y < NY; y++)
                    for (int z = 0; z < NZ; z++)
                        for (int x = 0; x < NX; x++)
                        {
                            int i = At(x, y, z), from = ((y * NZ + z) * NX + x) * 4;
                            valid[i] = baked[from + 3] > 0.5f;
                            if (!valid[i]) { Buried++; continue; }
                            for (int c = 0; c < 3; c++) share[c][i] = baked[from + c];
                        }
                m_Filled[Up] = Fill(share[0], valid);
                m_Filled[AcrossX] = Fill(share[1], valid);
                m_Filled[AcrossZ] = Fill(share[2], valid);
                m_Filled[Any] = m_Filled[Up];
            }

            int At(int x, int y, int z) => (z * NY + y) * NX + x;

            /// <summary>The kernel's list: every point's place, asking the first <paramref name="fixtures"/> of the fixture list.</summary>
            public Vector4[] Points(int fixtures)
            {
                var list = new Vector4[Count * 2];
                for (int z = 0; z < NZ; z++)
                    for (int y = 0; y < NY; y++)
                        for (int x = 0; x < NX; x++)
                        {
                            int i = At(x, y, z);
                            list[i * 2] = new Vector4(m_Min.x + (x + 0.5f) * Cell, m_Min.y + (y + 0.5f) * Cell, m_Min.z + (z + 0.5f) * Cell, 0f);
                            list[i * 2 + 1] = new Vector4(0f, 0f, 0f, fixtures);
                        }
                return list;
            }

            /// <summary>Takes the kernel's answers, one a pass (four numbers a point: share, weight, what the probes met or -1 inside a solid, rays).</summary>
            public void Take(float[][] raw)
            {
                var share = new float[Channels][];
                var valid = new bool[Channels][];
                for (int c = 0; c < Channels; c++) { share[c] = new float[Count]; valid[c] = new bool[Count]; }
                for (int i = 0; i < Count; i++)
                {
                    bool buried = raw[Any][i * 4 + 2] < -0.5f;
                    if (buried) { Buried++; continue; }
                    for (int c = 0; c < Axes; c++)
                    {
                        valid[c][i] = raw[c][i * 4 + 1] > 0f;
                        share[c][i] = valid[c][i] ? raw[c][i * 4] : 0f;
                    }
                    int met = Mathf.RoundToInt(raw[Any][i * 4 + 2]);
                    // (probe bits: +x, -x, +y, -y, +z, -z)
                    Across(AcrossX, PlusX, MinusX, (met & 1) != 0, (met & 2) != 0);
                    Across(AcrossZ, PlusZ, MinusZ, (met & 16) != 0, (met & 32) != 0);
                    // (a facing no fixture lights here — every one is behind it — holds what any surface here gets: a slanted
                    // face reads it with a small weight, and a zero there would darken it for nothing)
                    for (int c = PlusX; c < Axes; c++)
                        if (!valid[c][i] && valid[Any][i]) { valid[c][i] = true; share[c][i] = share[Any][i]; }

                    // A surface at this point faces away from the solid the point stands by: with a solid on the minus side
                    // alone it faces plus, and the other way round; between two or by none, both facings by their weights.
                    void Across(int to, int plus, int minus, bool solidPlus, bool solidMinus)
                    {
                        float wp = valid[plus][i] ? raw[plus][i * 4 + 1] : 0f, wm = valid[minus][i] ? raw[minus][i * 4 + 1] : 0f;
                        if (solidMinus && !solidPlus && wp > 0f) wm = 0f;
                        else if (solidPlus && !solidMinus && wm > 0f) wp = 0f;
                        if (wp + wm <= 0f) return;
                        valid[to][i] = true;
                        share[to][i] = (wp * share[plus][i] + wm * share[minus][i]) / (wp + wm);
                    }
                }
                for (int c = 0; c < Channels; c++) m_Filled[c] = Fill(share[c], valid[c]);
            }

            /// <summary>Every point that has no value takes the mean of its six neighbours that have one, twice over.</summary>
            float[] Fill(float[] share, bool[] valid)
            {
                var filled = (float[])share.Clone();
                var known = (bool[])valid.Clone();
                for (int pass = 0; pass < 2; pass++)
                {
                    var next = (bool[])known.Clone();
                    var values = (float[])filled.Clone();
                    for (int z = 0; z < NZ; z++)
                        for (int y = 0; y < NY; y++)
                            for (int x = 0; x < NX; x++)
                            {
                                int i = At(x, y, z);
                                if (known[i]) continue;
                                float sum = 0f;
                                int n = 0;
                                void Add(int ax, int ay, int az)
                                {
                                    if (ax < 0 || ay < 0 || az < 0 || ax >= NX || ay >= NY || az >= NZ) return;
                                    int j = At(ax, ay, az);
                                    if (!known[j]) return;
                                    sum += filled[j];
                                    n++;
                                }
                                Add(x - 1, y, z); Add(x + 1, y, z); Add(x, y - 1, z); Add(x, y + 1, z); Add(x, y, z - 1); Add(x, y, z + 1);
                                if (n == 0) continue;
                                values[i] = sum / n;
                                next[i] = true;
                            }
                    filled = values;
                    known = next;
                }
                return filled;
            }

            /// <summary>The share a surface gets at a place, facing <paramref name="normal"/>: read half a cell out, by one of the <see cref="Ways"/> of storing (0 one value, 1 five facings, 2 three).</summary>
            public float Read(Vector3 at, Vector3 normal, int way)
            {
                Vector3 q = at + normal * (Cell * 0.5f);
                if (way == 0) return Tri(Any, q);
                float up = Mathf.Max(normal.y, 0f), wy = up * up, wx = normal.x * normal.x, wz = normal.z * normal.z;
                if (wy + wx + wz < 1e-4f) return Tri(Any, q); // (facing straight down: no fixture lights it anyway)
                float x = wx <= 0f ? 0f : Tri(way == 2 ? AcrossX : normal.x > 0f ? PlusX : MinusX, q);
                float z = wz <= 0f ? 0f : Tri(way == 2 ? AcrossZ : normal.z > 0f ? PlusZ : MinusZ, q);
                return (wy * (wy <= 0f ? 0f : Tri(Up, q)) + wx * x + wz * z) / (wy + wx + wz);
            }

            /// <summary>A channel between the eight points round a place, as a 3D texture is read.</summary>
            float Tri(int channel, Vector3 at)
            {
                var data = m_Filled[channel];
                Vector3 f = (at - m_Min) / Cell - Vector3.one * 0.5f;
                int x0 = Mathf.FloorToInt(f.x), y0 = Mathf.FloorToInt(f.y), z0 = Mathf.FloorToInt(f.z);
                float tx = f.x - x0, ty = f.y - y0, tz = f.z - z0, sum = 0f;
                for (int c = 0; c < 8; c++)
                {
                    int x = Mathf.Clamp(x0 + (c & 1), 0, NX - 1), y = Mathf.Clamp(y0 + ((c >> 1) & 1), 0, NY - 1), z = Mathf.Clamp(z0 + (c >> 2), 0, NZ - 1);
                    sum += data[At(x, y, z)] * ((c & 1) != 0 ? tx : 1f - tx) * (((c >> 1) & 1) != 0 ? ty : 1f - ty) * ((c >> 2) != 0 ? tz : 1f - tz);
                }
                return sum;
            }
        }

        [System.Serializable] sealed class RayFixture { public int room; public float[] face, radiance; public float halfX, halfZ; }
        [System.Serializable]
        sealed class RayFile
        {
            public int seed, room, raysPerFixture, refusedInstances;
            public long refusedTriangles;
            public float poolGain;
            public float[] cells;
            public List<RayFixture> fixtures = new();
            public List<RayRow> samples = new();
        }

        /// <summary>Rays a side over a fixture's face, for the reference (a stratified grid: 256 rays a fixture).</summary>
        const int RaysASide = 16;
        /// <summary>How far round the samples' room a fixture is still asked (its light through a doorway; the walls hide the rest by themselves).</summary>
        const float RaysAround = 10f;

        /// <summary>
        /// "-samples path": the ceiling fixtures' own light by rays at the points a "roomexport" run wrote (its scene.json;
        /// the same house, by its seed). Each fixture is a Lambertian rectangle whose light straight down is the lamp's
        /// steady output (<see cref="RoomLight.Output"/>: the game draws a fixture <c>poolGain</c> times that straight
        /// down and less to the sides — the factor is written with the result), its light on a point by the exact form
        /// factor, and what hides it by <see cref="RaysASide"/>² rays over its face against the house's own meshes —
        /// <c>seen</c>; and the same with nothing in the way — <c>open</c>, which tells a fixture's shape from its
        /// shadows; <c>ownSeen</c>, <c>ownOpen</c>: the room's own fixtures alone (the others reach it through doorways).
        /// Written beside the file as *_rays.json with the fixtures asked. Needs -rawmeshes (else the merged furniture is
        /// not in the structure and nothing is shaded); what the structure still lacks is written too.
        /// </summary>
        IEnumerator RaysAtSamples(string path, LevelLayout layout, List<Fixture> lit, RenderTexture baked, int refused, long refusedTriangles)
        {
            if (!MeshBatcher.RawBuffers) { Log("rtproof: FAILED - -samples needs -rawmeshes: without it the merged furniture casts no shadow"); yield break; }
            if (!File.Exists(path)) { Log($"rtproof: FAILED - no samples at '{path}' (-samples)"); yield break; }
            var scene = JsonUtility.FromJson<RayScene>(File.ReadAllText(path));
            if (scene?.samples == null || scene.samples.Count == 0) { Log($"rtproof: FAILED - '{path}' holds no samples"); yield break; }
            if (scene.seed != layout.Seed) { Log($"rtproof: FAILED - the samples are of house {scene.seed}, this one is {layout.Seed}"); yield break; }
            var room = layout.Rooms.FirstOrDefault(r => r.Id == scene.room);
            if (room == null) { Log($"rtproof: FAILED - the house has no room {scene.room}"); yield break; }
            if (!string.IsNullOrEmpty(scene.roomType) && scene.roomType != room.Type.ToString()) { Log($"rtproof: FAILED - the samples are of a {scene.roomType}, room {room.Id} here is a {room.Type}: another kind of house?"); yield break; }
            foreach (var s in scene.samples)
                if (s.position == null || s.position.Length < 3 || s.normal == null || s.normal.Length < 3) { Log("rtproof: FAILED - a sample without a place or a normal"); yield break; }

            float low = LevelLayout.FloorY(room.Floor) - 0.5f, high = LevelLayout.FloorY(room.Floor) + LevelMetrics.WallHeight * Mathf.Max(room.Levels, 1) + 0.5f;
            var b = room.Bounds;
            var near = lit.Where(f => f.Face.y > low && f.Face.y < high && f.Face.x > b.xMin - RaysAround && f.Face.x < b.xMax + RaysAround
                && f.Face.z > b.yMin - RaysAround && f.Face.z < b.yMax + RaysAround).ToList();
            if (near.Count == 0) { Log($"rtproof: FAILED - no lit fixture in or round room {scene.room}"); yield break; }
            // (the room's own first: a texel asks the first `count` of the list)
            near = near.OrderBy(f => f.RoomId == room.Id ? 0 : 1).ToList();
            int own = near.Count(f => f.RoomId == room.Id);
            SetFixtures(near);
            var texels = new Vector4[scene.samples.Count * 2];
            {
                m_ReadFailed = false;
                float[] Run(int samples, int count)
                {
                    for (int i = 0; i < scene.samples.Count; i++)
                    {
                        var s = scene.samples[i];
                        texels[i * 2] = new Vector4(s.position[0], s.position[1], s.position[2], 0f);
                        texels[i * 2 + 1] = new Vector4(s.normal[0], s.normal[1], s.normal[2], count);
                    }
                    return TraceList(texels, scene.samples.Count, 8, samples, near.Count, 0.1f, baked);
                }
                var open = Run(0, near.Count);
                yield return null;
                var seen = Run(RaysASide * RaysASide, near.Count);
                yield return null;
                var ownOpen = Run(0, own);
                yield return null;
                var ownSeen = Run(RaysASide * RaysASide, own);
                yield return null;
                if (m_ReadFailed) { Log("rtproof: FAILED - a result could not be read back"); yield break; }
                for (int i = 0; i < scene.samples.Count * 4; i++)
                    if (float.IsNaN(open[i]) || float.IsNaN(seen[i])) { Log("rtproof: FAILED - the kernel gave no number (an old shader bundle? build it again)"); yield break; }
                // The same light read from a grid of points in the air, as a bake at load would store it for a 3D texture.
                var grids = new List<ShadeGrid>();
                foreach (string word in (Arg("-grid") ?? "").Split(','))
                {
                    if (!float.TryParse(word, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cell) || cell < 0.04f || cell > 0.5f) continue;
                    var grid = new ShadeGrid(scene.samples, LevelLayout.FloorY(room.Floor), cell);
                    if (grid.Count > MostGridPoints) { Log($"rtproof: grid {cell:0.###} m skipped - {grid.Count} points, at most {MostGridPoints}"); continue; }
                    Sync();
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var points = grid.Points(own);
                    var raw = new float[ShadeGrid.Axes][];
                    double gridRays = 0;
                    for (int axis = 0; axis < ShadeGrid.Axes; axis++)
                    {
                        raw[axis] = TraceList(points, grid.Count, 10, GridRays, near.Count, cell, baked, axis);
                        for (int i = 3; i < raw[axis].Length; i += 4) gridRays += raw[axis][i];
                    }
                    double ms = clock.Elapsed.TotalMilliseconds;
                    if (m_ReadFailed) { Log("rtproof: FAILED - a grid could not be read back"); yield break; }
                    grid.Take(raw);
                    grids.Add(grid);
                    // (how far each way of storing is from the rays' own answer at the samples: over all samples as a share of
                    // the room's own light, and over the shaded ones alone — under 0.9 of their light arrives —, where a grid
                    // leaks, as a share of their unshaded light)
                    double truth = 0, bare = 0, shadeTruth = 0, shadeBare = 0;
                    var all = new double[ShadeGrid.Ways];
                    var shade = new double[ShadeGrid.Ways];
                    int shaded = 0;
                    for (int i = 0; i < scene.samples.Count; i++)
                    {
                        var smp = scene.samples[i];
                        var at = new Vector3(smp.position[0], smp.position[1], smp.position[2]);
                        var n = new Vector3(smp.normal[0], smp.normal[1], smp.normal[2]);
                        double o = (ownOpen[i * 4] + ownOpen[i * 4 + 1] + ownOpen[i * 4 + 2]) / 3.0, e = (ownSeen[i * 4] + ownSeen[i * 4 + 1] + ownSeen[i * 4 + 2]) / 3.0;
                        bool dim = o > 0 && e < o * 0.9;
                        truth += e;
                        bare += System.Math.Abs(o - e);
                        if (dim) { shaded++; shadeTruth += o; shadeBare += System.Math.Abs(o - e); }
                        for (int way = 0; way < ShadeGrid.Ways; way++)
                        {
                            double off = System.Math.Abs(o * grid.Read(at, n, way) - e);
                            all[way] += off;
                            if (dim) shade[way] += off;
                        }
                    }
                    truth = System.Math.Max(truth, 1e-9);
                    shadeTruth = System.Math.Max(shadeTruth, 1e-9);
                    Log($"rtproof: grid {cell:0.###} m - {grid.Count} points ({grid.Buried} inside solids), {gridRays / 1e6:0.0} M rays in {ShadeGrid.Axes} passes, {ms:0} ms with the list and the read back; "
                        + $"off the rays' own, all samples / the {shaded} shaded ones: one value {all[0] / truth:P1} / {shade[0] / shadeTruth:P1}, five facings {all[1] / truth:P1} / {shade[1] / shadeTruth:P1}, "
                        + $"three (up, across x, across z) {all[2] / truth:P1} / {shade[2] / shadeTruth:P1}, no shadows {bare / truth:P1} / {shadeBare / shadeTruth:P1}");
                    yield return null;
                }
                var file = new RayFile
                {
                    seed = scene.seed, room = scene.room, raysPerFixture = RaysASide * RaysASide, refusedInstances = refused, refusedTriangles = refusedTriangles,
                    poolGain = LightMath.PoolGain(LightSource.LampPool), cells = grids.Select(g => g.Cell).ToArray(),
                };
                foreach (var f in near)
                    file.fixtures.Add(new RayFixture { room = f.RoomId, face = new[] { f.Face.x, f.Face.y, f.Face.z }, radiance = new[] { f.Radiance.x, f.Radiance.y, f.Radiance.z }, halfX = f.HalfX, halfZ = f.HalfZ });
                double sumOpen = 0, sumSeen = 0, rays = 0;
                for (int i = 0; i < scene.samples.Count; i++)
                {
                    var s = scene.samples[i];
                    file.samples.Add(new RayRow
                    {
                        x = s.x, y = s.y, open = new[] { open[i * 4], open[i * 4 + 1], open[i * 4 + 2] }, seen = new[] { seen[i * 4], seen[i * 4 + 1], seen[i * 4 + 2] },
                        ownOpen = new[] { ownOpen[i * 4], ownOpen[i * 4 + 1], ownOpen[i * 4 + 2] }, ownSeen = new[] { ownSeen[i * 4], ownSeen[i * 4 + 1], ownSeen[i * 4 + 2] },
                        grid = grids.Select(g => g.Read(new Vector3(s.position[0], s.position[1], s.position[2]), new Vector3(s.normal[0], s.normal[1], s.normal[2]), 0)).ToArray(),
                        five = grids.Select(g => g.Read(new Vector3(s.position[0], s.position[1], s.position[2]), new Vector3(s.normal[0], s.normal[1], s.normal[2]), 1)).ToArray(),
                        three = grids.Select(g => g.Read(new Vector3(s.position[0], s.position[1], s.position[2]), new Vector3(s.normal[0], s.normal[1], s.normal[2]), 2)).ToArray(),
                    });
                    sumOpen += (open[i * 4] + open[i * 4 + 1] + open[i * 4 + 2]) / 3.0;
                    sumSeen += (seen[i * 4] + seen[i * 4 + 1] + seen[i * 4 + 2]) / 3.0;
                    rays += seen[i * 4 + 3];
                }
                string to = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".", Path.GetFileNameWithoutExtension(path) + "_rays.json");
                File.WriteAllText(to, JsonUtility.ToJson(file));
                Log($"rtproof: OK - lamp light by rays at {scene.samples.Count} samples of room {room.Type} {room.Id}: {near.Count} fixtures ({own} its own), {refused} instances not in the structure ({refusedTriangles} triangles), "
                    + $"mean {sumSeen / scene.samples.Count:0.0000} seen of {sumOpen / scene.samples.Count:0.0000} open, {rays / 1e6:0.0} M rays → {to}");
                if (float.TryParse(Arg("-house") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float houseCell) && houseCell >= 0.08f && houseCell <= 0.5f)
                {
                    if (room.Levels > 1) Log("rtproof: the house's grid is not tried on a room of several storeys (one storey of it is read back)");
                    else
                    {
                        var house = HouseGrid(layout, room.Floor, lit, scene, ownOpen, ownSeen, houseCell);
                        while (house.MoveNext()) yield return house.Current;
                    }
                }
            }
        }

        /// <summary>
        /// The shadow grid of the whole house, storey by storey, as a bake at load would make it (kernel mode 11): how long
        /// the GPU takes, and how far the storey of the samples' room, read as a 3D texture would be read, is from the rays'
        /// own answer at the samples.
        /// </summary>
        IEnumerator HouseGrid(LevelLayout layout, int floor, List<Fixture> lit, RayScene scene, float[] ownOpen, float[] ownSeen, float cell)
        {
            var plan = new LightGrid(layout.Plan);
            var sorted = lit.OrderBy(f => f.RoomId).ToList();
            SetFixtures(sorted);
            var range = new Dictionary<int, Vector2Int>(); // (a room's first fixture and how many)
            for (int i = 0; i < sorted.Count; i++)
                if (sorted[i].RoomId >= 0) // (a lamp of no room lights no cell: -1 is also "outside")
                    range[sorted[i].RoomId] = range.TryGetValue(sorted[i].RoomId, out var had) ? new Vector2Int(had.x, had.y + 1) : new Vector2Int(i, 1);
            int gx = Mathf.CeilToInt(plan.NX * HousePlan.Res / cell), gz = Mathf.CeilToInt(plan.NZ * HousePlan.Res / cell), layers = Mathf.CeilToInt(LevelMetrics.WallHeight / cell) + 2;
            int per = Mathf.Clamp(1_000_000 / (gx * gz), 1, layers);
            var rt = Texture(gx, gz * per);
            var cells = new Vector4[plan.NX * plan.NZ];
            var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, cells.Length, 16);
            try
            {
                m_ReadFailed = false;
                ShadeGrid kept = null;
                double gpu = 0;
                long points = 0;
                int dispatches = 0;
                var clock = new System.Diagnostics.Stopwatch();
                for (int f = 0; f < plan.Floors; f++)
                {
                    for (int z = 0; z < plan.NZ; z++)
                        for (int x = 0; x < plan.NX; x++)
                            cells[z * plan.NX + x] = range.TryGetValue(plan.RoomAt(f, x, z), out var own) ? new Vector4(own.x, own.y, 0f, 0f) : Vector4.zero;
                    buffer.SetData(cells);
                    // (the first layer of points half a cell under the floor, the second half a cell over it)
                    var min = new Vector3(0f, LevelLayout.FloorY(f) - cell, 0f);
                    float[] storey = f == floor ? new float[gx * gz * layers * 4] : null;
                    for (int from = 0; from < layers; from += per)
                    {
                        int n = Mathf.Min(per, layers - from);
                        Sync();
                        clock.Restart();
                        var cmd = new CommandBuffer { name = "RtProof house" };
                        m_Shader.SetAccelerationStructure(cmd, "_AccelStruct", m_Accel);
                        m_Shader.SetIntParam(cmd, WidthId, rt.width);
                        m_Shader.SetIntParam(cmd, HeightId, rt.height);
                        m_Shader.SetIntParam(cmd, OriginXId, 0);
                        m_Shader.SetIntParam(cmd, OriginYId, 0);
                        m_Shader.SetVectorParam(cmd, FrustumId, new Vector4(-1f, 1f, -1f, 1f));
                        m_Shader.SetMatrixParam(cmd, CamToWorldId, Matrix4x4.identity);
                        m_Shader.SetIntParam(cmd, ModeId, 11);
                        m_Shader.SetIntParam(cmd, SamplesId, GridRays);
                        m_Shader.SetIntParam(cmd, FrameId, f);
                        m_Shader.SetIntParam(cmd, FixtureCountId, sorted.Count);
                        m_Shader.SetIntParam(cmd, NeighboursId, 0);
                        m_Shader.SetIntParam(cmd, TexelBaseId, 0);
                        m_Shader.SetIntParam(cmd, TexelCountId, cells.Length);
                        m_Shader.SetIntParam(cmd, AxisId, 0);
                        m_Shader.SetIntParam(cmd, PlanNXId, plan.NX);
                        m_Shader.SetIntParam(cmd, PlanNZId, plan.NZ);
                        m_Shader.SetIntParam(cmd, GridZId, gz);
                        m_Shader.SetIntParam(cmd, LayerBaseId, from);
                        m_Shader.SetVectorParam(cmd, GridMinId, min);
                        m_Shader.SetFloatParam(cmd, BakeCutId, 0f);
                        m_Shader.SetFloatParam(cmd, CellId, cell);
                        m_Shader.SetFloatParam(cmd, CellBId, 0.5f);
                        m_Shader.SetFloatParam(cmd, AlbedoId, 0.5f);
                        m_Shader.SetFloatParam(cmd, OtherRoomsId, 1f);
                        m_Shader.SetBufferParam(cmd, FixturesId, m_Fixtures);
                        m_Shader.SetBufferParam(cmd, TexelsId, buffer);
                        m_Shader.SetTextureParam(cmd, OutId, rt);
                        m_Shader.Dispatch(cmd, m_Scratch, (uint)gx, (uint)(gz * n), 1);
                        Graphics.ExecuteCommandBuffer(cmd);
                        cmd.Dispose();
                        Sync();
                        gpu += clock.Elapsed.TotalMilliseconds;
                        points += (long)gx * gz * n;
                        dispatches++;
                        // (the texture's rows: z by z, layer after layer; kept the same way)
                        if (storey != null) System.Array.Copy(Read(rt), 0, storey, from * gz * gx * 4, n * gz * gx * 4);
                        yield return null;
                    }
                    if (storey != null) kept = new ShadeGrid(min, gx, layers, gz, cell, storey);
                }
                if (m_ReadFailed || kept == null) { Log("rtproof: FAILED - the house's grid could not be read back"); yield break; }
                double truth = 0, bare = 0, off = 0, shadeTruth = 0, shadeBare = 0, shadeOff = 0;
                int shaded = 0;
                for (int i = 0; i < scene.samples.Count; i++)
                {
                    var smp = scene.samples[i];
                    double o = (ownOpen[i * 4] + ownOpen[i * 4 + 1] + ownOpen[i * 4 + 2]) / 3.0, e = (ownSeen[i * 4] + ownSeen[i * 4 + 1] + ownSeen[i * 4 + 2]) / 3.0;
                    double d = System.Math.Abs(o * kept.Read(new Vector3(smp.position[0], smp.position[1], smp.position[2]), new Vector3(smp.normal[0], smp.normal[1], smp.normal[2]), 2) - e);
                    truth += e;
                    bare += System.Math.Abs(o - e);
                    off += d;
                    if (o > 0 && e < o * 0.9) { shaded++; shadeTruth += o; shadeBare += System.Math.Abs(o - e); shadeOff += d; }
                }
                truth = System.Math.Max(truth, 1e-9);
                shadeTruth = System.Math.Max(shadeTruth, 1e-9);
                Log($"rtproof: house grid {cell:0.###} m - {gx} x {layers} x {gz} points a storey, {plan.Floors} storeys, {points / 1e6:0.0} M points ({points * 4 / 1048576.0:0} MB at four bytes), "
                    + $"{sorted.Count} fixtures, {GridRays} rays a fixture: {gpu:0} ms on the GPU in {dispatches} dispatches; the samples' storey has {kept.Buried} points without a value of their own; "
                    + $"off the rays' own, all samples / the {shaded} shaded ones: {off / truth:P1} / {shadeOff / shadeTruth:P1}, no shadows {bare / truth:P1} / {shadeBare / shadeTruth:P1}");
            }
            finally { buffer.Dispose(); }
        }

        /// <summary>
        /// The kernel over a list of points (two vectors a point: its place and first fixture, its normal and how many
        /// fixtures it asks), in as many dispatches as it takes: four numbers a point.
        /// </summary>
        float[] TraceList(Vector4[] list, int count, int mode, int samples, int fixtures, float cell, RenderTexture baked, int axis = 0)
        {
            var result = new float[count * 4];
            var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(count, 1) * 2, 16);
            try
            {
                buffer.SetData(list, 0, 0, count * 2);
                int cap = baked.width * baked.height;
                for (int from = 0; from < count; from += cap)
                {
                    var cmd = new CommandBuffer { name = "RtProof list" };
                    m_Shader.SetAccelerationStructure(cmd, "_AccelStruct", m_Accel);
                    m_Shader.SetIntParam(cmd, WidthId, baked.width);
                    m_Shader.SetIntParam(cmd, HeightId, baked.height);
                    m_Shader.SetIntParam(cmd, OriginXId, 0);
                    m_Shader.SetIntParam(cmd, OriginYId, 0);
                    m_Shader.SetVectorParam(cmd, FrustumId, new Vector4(-1f, 1f, -1f, 1f));
                    m_Shader.SetMatrixParam(cmd, CamToWorldId, Matrix4x4.identity);
                    m_Shader.SetIntParam(cmd, ModeId, mode);
                    m_Shader.SetIntParam(cmd, SamplesId, samples);
                    m_Shader.SetIntParam(cmd, FrameId, 0);
                    m_Shader.SetIntParam(cmd, FixtureCountId, fixtures);
                    m_Shader.SetIntParam(cmd, NeighboursId, 0);
                    m_Shader.SetIntParam(cmd, TexelBaseId, from);
                    m_Shader.SetIntParam(cmd, TexelCountId, count);
                    m_Shader.SetIntParam(cmd, AxisId, axis);
                    m_Shader.SetFloatParam(cmd, BakeCutId, 0f);
                    m_Shader.SetFloatParam(cmd, CellId, cell);
                    m_Shader.SetFloatParam(cmd, CellBId, 0.5f);
                    m_Shader.SetFloatParam(cmd, AlbedoId, 0.5f);
                    m_Shader.SetFloatParam(cmd, OtherRoomsId, 1f);
                    m_Shader.SetBufferParam(cmd, FixturesId, m_Fixtures);
                    m_Shader.SetBufferParam(cmd, TexelsId, buffer);
                    m_Shader.SetTextureParam(cmd, OutId, baked);
                    m_Shader.Dispatch(cmd, m_Scratch, (uint)baked.width, (uint)baked.height, 1);
                    Graphics.ExecuteCommandBuffer(cmd);
                    cmd.Dispose();
                    System.Array.Copy(Read(baked), 0, result, from * 4, Mathf.Min(cap, count - from) * 4);
                }
            }
            finally { buffer.Dispose(); }
            return result;
        }

        void SetFixtures(List<Fixture> list)
        {
            var data = new Vector4[Mathf.Max(list.Count, 1) * Stride];
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i];
                data[i * Stride] = new Vector4(f.Face.x, f.Face.y, f.Face.z, f.Reach);
                data[i * Stride + 1] = new Vector4(f.HalfX, f.HalfZ, f.FloorY, 0f);
                data[i * Stride + 2] = f.Radiance;
                data[i * Stride + 3] = new Vector4(f.Room.xMin, f.Room.yMin, f.Room.xMax, f.Room.yMax);
            }
            m_Fixtures?.Dispose();
            m_Fixtures = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length, 16);
            m_Fixtures.SetData(data);
        }

        RenderTexture Texture(int width, int height)
        {
            var rt = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, enableRandomWrite = true, depthBufferBits = 0 });
            rt.Create();
            m_Made.Add(rt);
            return rt;
        }

        /// <summary>Waits until the GPU has done everything asked of it so far (a read of a small texture of its own).</summary>
        void Sync()
        {
            if (m_Tiny == null)
            {
                m_Tiny = new RenderTexture(4, 4, 0, GraphicsFormat.R32G32B32A32_SFloat) { name = "RtProofSync" };
                m_Tiny.Create();
                m_Made.Add(m_Tiny);
            }
            AsyncGPUReadback.Request(m_Tiny, 0, GraphicsFormat.R32G32B32A32_SFloat).WaitForCompletion();
        }

        float[] Read(RenderTexture rt)
        {
            var request = AsyncGPUReadback.Request(rt, 0, GraphicsFormat.R32G32B32A32_SFloat);
            request.WaitForCompletion();
            if (request.hasError) { m_ReadFailed = true; Log("rtproof: a readback failed"); return new float[rt.width * rt.height * 4]; }
            return request.GetData<float>().ToArray();
        }

        /// <summary>The exposure that puts the picture's middle (the median of what is lit) at a mid grey.</summary>
        static float Gain(float[] p)
        {
            var lum = new List<float>();
            for (int i = 0; i < p.Length; i += 4 * 31)
            {
                float l = 0.2126f * p[i] + 0.7152f * p[i + 1] + 0.0722f * p[i + 2];
                if (l > 1e-4f) lum.Add(l);
            }
            if (lum.Count == 0) return 1f;
            lum.Sort();
            return 0.35f / lum[lum.Count / 2];
        }

        /// <summary>The light as a picture: a grey surface under it, a soft shoulder, sRGB (gain below 0: the values as they are).</summary>
        static void SavePng(float[] p, int width, int height, float gain, string path)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var bytes = new Color32[width * height];
            for (int i = 0; i < bytes.Length; i++)
            {
                float r = p[i * 4], g = p[i * 4 + 1], b = p[i * 4 + 2];
                if (gain > 0f)
                {
                    r *= gain; g *= gain; b *= gain;
                    r = r / (1f + r * 0.6f); g = g / (1f + g * 0.6f); b = b / (1f + b * 0.6f);
                }
                bytes[i] = new Color32(ToByte(r), ToByte(g), ToByte(b), 255);
            }
            tex.SetPixels32(bytes);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        static byte ToByte(float linear) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(linear)) * 255f), 0, 255);
    }
}
#endif
