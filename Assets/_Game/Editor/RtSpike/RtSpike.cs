using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.UnifiedRayTracing;
using Debug = UnityEngine.Debug;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The ray tracing spike of 2026-12-22 (reports/Own lamp lighting system.md): a real house built in the editor, its
    /// meshes in a ray tracing structure, and the ceiling fixtures' own light on what an eye in a room sees — each fixture
    /// a rectangle, what hides it found by rays (RtSpike.urtshader). It answers what rays cost on this machine (the
    /// structure's build, milliseconds a frame at 1440p by rays a pixel) on DXR hardware and on the compute BVH that runs
    /// on D3D11, and shows the look: every fixture traced, one ray a pixel raw and gathered over frames, and the same light
    /// read from a grid in space or on the surface (what a volume or a lightmap baked at load would keep).
    /// In batch with graphics, without -quit: <c>-executeMethod Stealth.EditorTools.RtSpike.Batch</c> (-force-d3d12 for
    /// hardware) → Logs/rtspike/*.png and [RtSpike] lines in the log. BACKEND=hardware|compute, HOUSE=Hospital, LEVEL=3,
    /// ROOMS=2 (how many rooms are shot), LOOK=0 (timings only), COST=0 (pictures only).
    /// </summary>
    public static class RtSpike
    {
        const string ShaderPath = "Assets/_Game/Editor/RtSpike/RtSpike.urtshader";
        const int Stride = 4;

        static readonly int WidthId = Shader.PropertyToID("_Width"), HeightId = Shader.PropertyToID("_Height"), OriginXId = Shader.PropertyToID("_OriginX"),
            OriginYId = Shader.PropertyToID("_OriginY"), FrustumId = Shader.PropertyToID("_Frustum"), CamToWorldId = Shader.PropertyToID("_CamToWorld"),
            ModeId = Shader.PropertyToID("_Mode"), SamplesId = Shader.PropertyToID("_Samples"), FrameId = Shader.PropertyToID("_Frame"),
            FixtureCountId = Shader.PropertyToID("_FixtureCount"), NeighboursId = Shader.PropertyToID("_Neighbours"), CellId = Shader.PropertyToID("_Cell"), CellBId = Shader.PropertyToID("_CellB"),
            TexelsId = Shader.PropertyToID("_Texels"), TexelBaseId = Shader.PropertyToID("_TexelBase"), TexelCountId = Shader.PropertyToID("_TexelCount"),
            FixturesId = Shader.PropertyToID("_Fixtures"), OutId = Shader.PropertyToID("_Out"), AlbedoId = Shader.PropertyToID("_Albedo"), OtherRoomsId = Shader.PropertyToID("_OtherRooms");

        struct Fixture
        {
            public Vector3 Face;
            public float HalfX, HalfZ, FloorY, Reach;
            public Vector3 Radiance;
            public Rect Room;
            public int RoomId;
        }

        struct View
        {
            public string Name;
            public Vector3 Eye, Target;
            public int Floor;
        }

        static RayTracingContext s_Context;
        static IRayTracingShader s_Shader;
        static IRayTracingAccelStruct s_Accel;
        static GraphicsBuffer s_Scratch, s_FixtureBuffer, s_NoTexels;
        static string s_Dir, s_Backend;

        /// <summary>For the command line (with graphics, without -quit: it leaves by itself).</summary>
        public static void Batch()
        {
            var steps = Steps();
            EditorApplication.update += () =>
            {
                try { if (!steps.MoveNext()) { Release(); BatchExit.Quit(0); } }
                catch (System.Exception e) { Debug.LogException(e); Release(); BatchExit.Quit(1); }
            };
        }

        static void Log(string line) => Debug.Log("[RtSpike] " + line);

        static float Env(string name, float fallback) =>
            float.TryParse(System.Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;

        static void Release()
        {
            s_Scratch?.Dispose();
            s_FixtureBuffer?.Dispose();
            s_NoTexels?.Dispose();
            s_NoTexels = null;
            s_Accel?.Dispose();
            s_Context?.Dispose();
            s_Scratch = null; s_FixtureBuffer = null; s_Accel = null; s_Context = null;
        }

        static System.Collections.IEnumerator Steps()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            s_Dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "rtspike");
            Directory.CreateDirectory(s_Dir);
            if (!System.Enum.TryParse<HouseKind>(System.Environment.GetEnvironmentVariable("HOUSE"), out var kind)) kind = HouseKind.Hospital;
            int level = (int)Env("LEVEL", 3f);
            Log($"device {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, ray tracing {SystemInfo.supportsRayTracing}, inline {SystemInfo.supportsInlineRayTracing}");

            // the house, as the game builds it
            var watch = Stopwatch.StartNew();
            // SEED=<house seed> INDEX=<its number>: the very house a run of the game built (its log names both), with the
            // game's own settings, so a picture here can be set beside the game's
            int seed = int.TryParse(System.Environment.GetEnvironmentVariable("SEED"), out int sd) ? sd : 0, index = (int)Env("INDEX", 0f);
            LevelLayout layout;
            if (seed != 0)
            {
                LevelRandom.Begin(seed);
                var tuned = Tuning.LevelOf(HouseKinds.Of(seed, index));
                // (the config's groups are internal to the game's assembly)
                T Group<T>(string name) where T : class => typeof(LevelConfig).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(tuned) as T;
                layout = LevelGenerator.Generate(seed, index, Group<BuildingSettings>("Building"), Group<SecuritySettings>("Security"), 1, Group<FeatureSettings>("Features"), false);
                kind = HouseKinds.Of(seed, index);
                level = index;
            }
            else layout = LevelGenerator.Generate(HouseKinds.SeedOf(kind, level, 5), level);
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            ActiveLevel.Load(layout, art);
            Log($"house {kind} level {level} seed {layout.Seed}: {layout.Rooms.Count} rooms, built in {watch.Elapsed.TotalSeconds:0.0} s");
            yield return null;
            yield return null;

            // its fixtures: every ceiling lamp as the rectangle of its diffusers
            var panelsField = typeof(RoomLight).GetField("Panels", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            var lampRenderers = new HashSet<Renderer>();
            var fixtures = new List<Fixture>();
            // (every fixture that can burn, for the bake: a room that starts dark is lit when its switch is thrown)
            var bakeFixtures = new List<Fixture>();
            var rooms = layout.Rooms.ToDictionary(r => r.Id);
            int panelLamps = 0;
            int unlit = 0;
            foreach (var lamp in Object.FindObjectsByType<RoomLight>())
            {
                foreach (var r in lamp.GetComponentsInChildren<Renderer>(true)) lampRenderers.Add(r);
                var panels = panelsField?.GetValue(lamp) as Renderer[];
                bool has = false;
                var box = new Bounds();
                if (panels != null)
                    foreach (var p in panels)
                    {
                        if (p == null) continue;
                        lampRenderers.Add(p);
                        if (!has) { box = p.bounds; has = true; } else box.Encapsulate(p.bounds);
                    }
                if (!has) box = new Bounds(lamp.transform.position + Vector3.down * PanelLights.FaceDrop, new Vector3(2f * PanelLights.HalfWidth, 0.02f, 2f * PanelLights.HalfDepth));
                if (lamp.IsPanel) panelLamps++;
                var light = lamp.GetComponentInChildren<Light>(true);
                // what the lamp gives as it stands (RoomLight.Output: linear colour x intensity): a dead panel and a lamp of a
                // room that starts dark give nothing — the first pictures took such a lamp for one five times the others
                var colour = lamp.Output;
                bool lit = !lamp.Dead && colour.maxColorComponent > 1e-4f;
                if (!lit) { unlit++; colour = Color.white; }
                float intensity = 1f;
                float hx = Mathf.Max(box.extents.x, 0.05f), hz = Mathf.Max(box.extents.z, 0.05f);
                float area = 4f * hx * hz;
                var f = new Fixture
                {
                    Face = new Vector3(box.center.x, box.min.y, box.center.z), HalfX = hx, HalfZ = hz,
                    Reach = light != null ? light.range : 8f,
                    // (a Lambert face that sends straight down what the game's point lamp of this intensity sends)
                    Radiance = new Vector3(colour.r, colour.g, colour.b) * (intensity / area),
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
            Log($"fixtures that give no light now (dead, or their room starts dark): {unlit}");
            Log($"fixtures {fixtures.Count} ({panelLamps} of a ceiling grid); sizes {string.Join(", ", fixtures.GroupBy(f => $"{2f * f.HalfX:0.00}x{2f * f.HalfZ:0.00}").OrderByDescending(g => g.Count()).Take(4).Select(g => $"{g.Key} m x{g.Count()}"))}");
            if (fixtures.Count == 0) { Log("no fixtures: nothing to do"); yield break; }
            {
                // what a bake of the whole house would have to cover: its rooms' floors, ceilings and walls, and how many fixtures a room has
                double floors = 0, walls = 0;
                foreach (var r in rooms.Values) { floors += r.Bounds.width * r.Bounds.height; walls += 2.0 * (r.Bounds.width + r.Bounds.height) * LevelMetrics.WallHeight; }
                var perRoom = fixtures.GroupBy(f => f.RoomId).Select(g => g.Count()).OrderBy(n => n).ToList();
                Log($"house: {rooms.Count} rooms, {floors:0} m² of floor (as much of ceiling), {walls:0} m² of walls; fixtures a room: median {perRoom[perRoom.Count / 2]}, most {perRoom[perRoom.Count - 1]}, rooms with any {perRoom.Count}");
            }

            // the ray tracing structure: everything that casts a shadow, but the lamps themselves and what is see-through
            bool hardware = (System.Environment.GetEnvironmentVariable("BACKEND") ?? "hardware") != "compute";
            if (hardware && (RayTracingContext.GetCapabilities(RayTracingBackend.Hardware) & CapabilityMask.RayTracingShaders) == 0)
            {
                Log("no hardware ray tracing on this device (start with -force-d3d12): the compute backend instead");
                hardware = false;
            }
            s_Backend = hardware ? "hardware" : "compute";
            var resources = new RayTracingResources();
            resources.Load();
            s_Context = new RayTracingContext(hardware ? RayTracingBackend.Hardware : RayTracingBackend.Compute, resources);
            s_Shader = s_Context.LoadRayTracingShader(ShaderPath);
            s_Accel = s_Context.CreateAccelerationStructure(new AccelerationStructureOptions());
            int instances = 0, skipped = 0;
            long triangles = 0;
            double surface = 0;
            uint id = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                var mesh = r.GetComponent<MeshFilter>() is { } mf ? mf.sharedMesh : null;
                if (mesh == null || !r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.Off || lampRenderers.Contains(r)) { skipped++; continue; }
                var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var m = s < mats.Length ? mats[s] : null;
                    if (m != null && m.renderQueue >= 3000) { skipped++; continue; }
                    // (bit 23: the house's shell — anything wider than 3 m: walls, slabs, floors — for the picture of a bake's first step)
                    var extent = r.bounds.size;
                    uint shell = Mathf.Max(extent.x, extent.y, extent.z) > 3f ? 0x800000u : 0u;
                    var desc = new MeshInstanceDesc(mesh, s) { localToWorldMatrix = r.transform.localToWorldMatrix, instanceID = id++ | shell, enableTriangleCulling = false };
                    s_Accel.AddInstance(desc);
                    instances++;
                    triangles += mesh.GetIndexCount(s) / 3;
                }
                var size = r.bounds.size;
                surface += 2.0 * (size.x * size.y + size.y * size.z + size.x * size.z);
            }
            Log($"backend {s_Backend}: {instances} instances, {triangles} triangles ({skipped} left out); the boxes of what is in it add up to {surface:0} m² of faces");

            int width = (int)Env("WIDTH", 2560f), height = (int)Env("HEIGHT", 1440f);
            s_Scratch = RayTracingHelper.CreateScratchBufferForBuildAndDispatch(s_Accel, s_Shader, (uint)width, (uint)height, 1);
            var target = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, enableRandomWrite = true, depthBufferBits = 0 });
            target.Create();
            var small = new RenderTexture(new RenderTextureDescriptor(1280, 720) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, enableRandomWrite = true, depthBufferBits = 0 });
            small.Create();
            watch.Restart();
            var build = new CommandBuffer { name = "RtSpike build" };
            s_Accel.Build(build, s_Scratch);
            Graphics.ExecuteCommandBuffer(build);
            build.Dispose();
            Sync(target);
            Log($"backend {s_Backend}: structure built in {watch.Elapsed.TotalMilliseconds:0} ms (scratch {(s_Scratch != null ? s_Scratch.count * (long)s_Scratch.stride / 1048576.0 : 0):0.0} MB)");
            yield return null;

            // BAKE=1: what the lamps' light costs baked for the whole house as its load would bake it — a texel every
            // CELL of each room's floor and walls and of the boxes of what stands in it, each fixture of the room by
            // SAMPLES rays (a ceiling gets nothing straight from fixtures set in it)
            if (Env("BAKE", 0f) > 0.5f)
            {
                bakeFixtures.Sort((x, y) => x.RoomId.CompareTo(y.RoomId));
                var first = new Dictionary<int, (int first, int count)>();
                for (int k = 0; k < bakeFixtures.Count; k++)
                    first[bakeFixtures[k].RoomId] = first.TryGetValue(bakeFixtures[k].RoomId, out var fc) ? (fc.first, fc.count + 1) : (k, 1);
                var data = new Vector4[bakeFixtures.Count * Stride];
                for (int k = 0; k < bakeFixtures.Count; k++)
                {
                    var f = bakeFixtures[k];
                    data[k * Stride] = new Vector4(f.Face.x, f.Face.y, f.Face.z, f.Reach);
                    data[k * Stride + 1] = new Vector4(f.HalfX, f.HalfZ, f.FloorY, 0f);
                    data[k * Stride + 2] = f.Radiance;
                    data[k * Stride + 3] = new Vector4(f.Room.xMin, f.Room.yMin, f.Room.xMax, f.Room.yMax);
                }
                s_FixtureBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length, 16);
                s_FixtureBuffer.SetData(data);
                const int Side = 1024;
                var baked = new RenderTexture(new RenderTextureDescriptor(Side, Side) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, enableRandomWrite = true, depthBufferBits = 0 });
                baked.Create();
                // the boxes of what stands in the rooms (not the shell: nothing wider than 3 m, nothing smaller than a hand)
                var boxes = new List<Bounds>();
                foreach (var r in Object.FindObjectsByType<MeshRenderer>())
                {
                    if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.Off || lampRenderers.Contains(r)) continue;
                    var size = r.bounds.size;
                    if (Mathf.Max(size.x, size.y, size.z) > 3f || Mathf.Max(size.x, size.y, size.z) < 0.15f) continue;
                    boxes.Add(r.bounds);
                }
                foreach (float cell in new[] { 0.2f, 0.1f })
                {
                    var texels = new List<Vector4>();
                    long floorTexels = 0, wallTexels = 0, boxTexels = 0, unlitTexels = 0;
                    void Add(Vector3 p, Vector3 n, (int first, int count) of)
                    {
                        texels.Add(new Vector4(p.x, p.y, p.z, of.first));
                        texels.Add(new Vector4(n.x, n.y, n.z, of.count));
                    }
                    foreach (var room in rooms.Values)
                    {
                        var b = room.Bounds;
                        float y0 = LevelLayout.FloorY(room.Floor), tall = LevelMetrics.WallHeight * Mathf.Max(room.Levels, 1);
                        int nx = Mathf.Max(1, Mathf.RoundToInt(b.width / cell)), nz = Mathf.Max(1, Mathf.RoundToInt(b.height / cell)), ny = Mathf.Max(1, Mathf.RoundToInt(tall / cell));
                        if (!first.TryGetValue(room.Id, out var of)) { unlitTexels += (long)nx * nz + 2L * (nx + nz) * ny; continue; }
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
                    foreach (var box in boxes)
                    {
                        var c = box.center;
                        PlanRoom home = null;
                        foreach (var room in rooms.Values)
                            if (room.Bounds.Contains(new Vector2(c.x, c.z)) && c.y > LevelLayout.FloorY(room.Floor) - 0.1f && c.y < LevelLayout.FloorY(room.Floor) + LevelMetrics.WallHeight * Mathf.Max(room.Levels, 1)) { home = room; break; }
                        if (home == null || !first.TryGetValue(home.Id, out var of)) continue;
                        int before = texels.Count;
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
                        boxTexels += (texels.Count - before) / 2;
                    }
                    int count = texels.Count / 2;
                    var texelBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, texels.Count, 16);
                    texelBuffer.SetData(texels);
                    Log($"bake {s_Backend} cell {cell * 100f:0} cm: {count / 1e6:0.00} M texels ({floorTexels / 1e6:0.00} M of floors, {wallTexels / 1e6:0.00} M of walls, {boxTexels / 1e6:0.00} M on {boxes.Count} boxes of what stands in the rooms; {unlitTexels / 1e6:0.00} M more in rooms without a fixture), {bakeFixtures.Count} fixtures in {first.Count} rooms");
                    yield return null;
                    int chunks = (count + Side * Side - 1) / (Side * Side);
                    void Chunk(int chunk, int samples)
                    {
                        var cmd = new CommandBuffer { name = "RtSpike bake" };
                        s_Shader.SetAccelerationStructure(cmd, "_AccelStruct", s_Accel);
                        s_Shader.SetIntParam(cmd, WidthId, Side);
                        s_Shader.SetIntParam(cmd, HeightId, Side);
                        s_Shader.SetIntParam(cmd, OriginXId, 0);
                        s_Shader.SetIntParam(cmd, OriginYId, 0);
                        s_Shader.SetIntParam(cmd, ModeId, 8);
                        s_Shader.SetIntParam(cmd, SamplesId, samples);
                        s_Shader.SetIntParam(cmd, FrameId, 0);
                        s_Shader.SetIntParam(cmd, FixtureCountId, bakeFixtures.Count);
                        s_Shader.SetIntParam(cmd, NeighboursId, 0);
                        s_Shader.SetIntParam(cmd, TexelBaseId, chunk * Side * Side);
                        s_Shader.SetIntParam(cmd, TexelCountId, count);
                        s_Shader.SetFloatParam(cmd, CellId, cell);
                        s_Shader.SetBufferParam(cmd, FixturesId, s_FixtureBuffer);
                        s_Shader.SetBufferParam(cmd, TexelsId, texelBuffer);
                        s_Shader.SetTextureParam(cmd, OutId, baked);
                        s_Shader.Dispatch(cmd, s_Scratch, Side, Side, 1);
                        Graphics.ExecuteCommandBuffer(cmd);
                        cmd.Dispose();
                    }
                    foreach (int samples in new[] { 4, 16 })
                    {
                        // the rays it takes and how much of it is lit and shadowed (read back a chunk at a time; not timed)
                        double rays = 0;
                        long lit = 0;
                        for (int chunk = 0; chunk < chunks; chunk++)
                        {
                            Chunk(chunk, samples);
                            var px = Read(baked);
                            for (int i = 0; i < px.Length; i += 4) { rays += px[i + 3]; if (px[i] + px[i + 1] + px[i + 2] > 1e-4f) lit++; }
                            yield return null;
                        }
                        // the bake itself: every chunk one after another, the GPU waited for after each (no one dispatch for seconds)
                        double best = double.MaxValue;
                        for (int pass = 0; pass < 3; pass++)
                        {
                            watch.Restart();
                            for (int chunk = 0; chunk < chunks; chunk++) { Chunk(chunk, samples); Sync(baked); }
                            best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds);
                            yield return null;
                        }
                        Log($"bake {s_Backend} cell {cell * 100f:0} cm, {samples} rays a fixture: {best:0} ms for the house ({chunks} dispatches), {rays / 1e6:0} M rays ({rays / best / 1e3:0} M rays/s), {rays / count:0.0} rays a texel, {100.0 * lit / count:0} % of texels get any light");
                    }
                    texelBuffer.Dispose();
                }
                baked.Release();
                s_FixtureBuffer.Dispose();
                s_FixtureBuffer = null;
            }

            // the rooms shot: those with the most fixtures, on different floors if the house has them
            var byRoom = fixtures.GroupBy(f => f.RoomId).Where(g => rooms.ContainsKey(g.Key)).OrderByDescending(g => g.Count()).ToList();
            var views = new List<View>();
            int want = (int)Env("ROOMS", 2f);
            string only = System.Environment.GetEnvironmentVariable("ROOMTYPE");
            // ROOM=<id>: that room from the corners the game's picture scenarios stand in (RoomShots: its first and its second)
            int roomId = (int)Env("ROOM", -1f);
            if (rooms.TryGetValue(roomId, out var asked))
            {
                var c = asked.Center;
                var b = asked.Bounds;
                var corners = new[] { new Vector2(b.xMin, b.yMin), new Vector2(b.xMax, b.yMax) };
                for (int v = 0; v < corners.Length; v++)
                {
                    var from = Vector3.Lerp(c, new Vector3(corners[v].x, c.y, corners[v].y), Env("CORNER", 0.75f)) + Vector3.up * 0.05f;
                    views.Add(new View { Name = $"{asked.Type}{asked.Id}v{v + 1}", Eye = from + Vector3.up * 1.6f, Target = c + Vector3.up * 0.9f, Floor = asked.Floor });
                }
                Log($"view {asked.Type} {asked.Id}: {asked.Area:0} m², {fixtures.Count(f => f.RoomId == asked.Id)} fixtures, floor {asked.Floor}, centre {c}");
                // the room's fixtures, for the path tracer's copy of the room (the game's room export writes only lamps drawn as lights)
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                File.WriteAllText(Path.Combine(s_Dir, $"room_{asked.Id}_fixtures.json"), "[" + string.Join(",\n", fixtures.Where(f => f.RoomId == asked.Id).Select(f => string.Format(inv,
                    "{{\"face\":[{0},{1},{2}],\"halfX\":{3},\"halfZ\":{4},\"radiance\":[{5},{6},{7}],\"reach\":{8}}}", f.Face.x, f.Face.y, f.Face.z, f.HalfX, f.HalfZ, f.Radiance.x, f.Radiance.y, f.Radiance.z, f.Reach))) + "]");
                want = 0;
            }
            foreach (var g in byRoom)
            {
                if (views.Count >= want) break;
                var room = rooms[g.Key];
                if (room.Levels != 1 || (!string.IsNullOrEmpty(only) && room.Type.ToString() != only)) continue;
                if (views.Any(v => v.Name.StartsWith(room.Type.ToString()))) continue; // (one room of a kind)
                float y = LevelLayout.FloorY(room.Floor);
                var b = room.Bounds;
                var eye = new Vector3(Mathf.Lerp(b.xMin, b.xMax, 0.12f) + 0.4f, y + 1.6f, Mathf.Lerp(b.yMin, b.yMax, 0.12f) + 0.4f);
                views.Add(new View { Name = $"{room.Type}{room.Id}", Eye = eye, Target = new Vector3(b.center.x, y + 0.8f, b.center.y), Floor = room.Floor });
                Log($"view {room.Type} {room.Id}: {room.Area:0} m², {g.Count()} fixtures, floor {room.Floor}");
            }

            bool cost = Env("COST", 1f) > 0.5f, look = Env("LOOK", 1f) > 0.5f;
            foreach (var view in views)
            {
                // the fixtures a pixel of this view could meet: its floor's, within 30 m of the eye
                var near = fixtures.Where(f => Mathf.Abs(f.FloorY + 0.3f - LevelLayout.FloorY(view.Floor)) < 0.5f && (f.Face - view.Eye).magnitude < 30f).ToList();
                var data = new Vector4[Mathf.Max(near.Count, 1) * Stride];
                for (int k = 0; k < near.Count; k++)
                {
                    var f = near[k];
                    data[k * Stride] = new Vector4(f.Face.x, f.Face.y, f.Face.z, f.Reach);
                    data[k * Stride + 1] = new Vector4(f.HalfX, f.HalfZ, f.FloorY, 0f);
                    data[k * Stride + 2] = f.Radiance;
                    data[k * Stride + 3] = new Vector4(f.Room.xMin, f.Room.yMin, f.Room.xMax, f.Room.yMax);
                }
                s_FixtureBuffer?.Dispose();
                s_FixtureBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length, 16);
                s_FixtureBuffer.SetData(data);
                var camToWorld = Matrix4x4.TRS(view.Eye, Quaternion.LookRotation(view.Target - view.Eye, Vector3.up), new Vector3(1f, 1f, -1f));
                float tan = Mathf.Tan(0.5f * Env("FOV", 75f) * Mathf.Deg2Rad);
                Vector4 Frustum(RenderTexture rt) => new(-tan * rt.width / rt.height, tan * rt.width / rt.height, -tan, tan);
                Log($"view {view.Name}: {near.Count} fixtures on its floor within 30 m");

                float cellB = 0.5f;
                void Shoot(RenderTexture rt, int mode, int samples, int frame, bool neighbours, float cell, int tile, float otherRooms = 1f)
                {
                    for (int oy = 0; oy < rt.height; oy += tile)
                        for (int ox = 0; ox < rt.width; ox += tile)
                        {
                            var cmd = new CommandBuffer { name = "RtSpike" };
                            s_Shader.SetAccelerationStructure(cmd, "_AccelStruct", s_Accel);
                            s_Shader.SetIntParam(cmd, WidthId, rt.width);
                            s_Shader.SetIntParam(cmd, HeightId, rt.height);
                            s_Shader.SetIntParam(cmd, OriginXId, ox);
                            s_Shader.SetIntParam(cmd, OriginYId, oy);
                            s_Shader.SetVectorParam(cmd, FrustumId, Frustum(rt));
                            s_Shader.SetMatrixParam(cmd, CamToWorldId, camToWorld);
                            s_Shader.SetIntParam(cmd, ModeId, mode);
                            s_Shader.SetIntParam(cmd, SamplesId, samples);
                            s_Shader.SetIntParam(cmd, FrameId, frame);
                            s_Shader.SetIntParam(cmd, FixtureCountId, near.Count);
                            s_Shader.SetIntParam(cmd, NeighboursId, neighbours ? 1 : 0);
                            s_Shader.SetFloatParam(cmd, CellId, cell);
                            s_Shader.SetFloatParam(cmd, CellBId, cellB);
                            s_Shader.SetFloatParam(cmd, AlbedoId, 0.5f);
                            s_Shader.SetFloatParam(cmd, OtherRoomsId, otherRooms);
                            s_Shader.SetBufferParam(cmd, FixturesId, s_FixtureBuffer);
                            // (the bake's list, unread here: a dispatch with a buffer of the shader's unset is refused)
                            s_NoTexels ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, 16);
                            s_Shader.SetBufferParam(cmd, TexelsId, s_NoTexels);
                            s_Shader.SetTextureParam(cmd, OutId, rt);
                            s_Shader.Dispatch(cmd, s_Scratch, (uint)Mathf.Min(tile, rt.width - ox), (uint)Mathf.Min(tile, rt.height - oy), 1);
                            Graphics.ExecuteCommandBuffer(cmd);
                            cmd.Dispose();
                            if (tile < rt.width) Sync(rt); // (a slow picture: a tile at a time, so no one dispatch runs for seconds)
                        }
                }

                if (cost)
                {
                    // what a frame of it costs at this size: the dispatch alone, many in a row, the GPU waited for at the end
                    var runs = new (string name, int mode, int samples, bool neighbours, float others)[]
                    {
                        ("surface only (3 rays)", 0, 0, false, 1f),
                        ("no shadow rays (the fixtures' sums alone)", 1, 0, false, 1f),
                        ("every fixture of the room, 1 ray each", 1, 1, false, 1f),
                        ("every fixture in reach, 1 ray each", 1, 1, true, 1f),
                        ("every fixture in reach, 4 rays each", 1, 4, true, 1f),
                        ("1 ray a pixel, picked", 2, 1, true, 1f),
                        ("1 ray a pixel, picked, its room first", 2, 1, true, 0.1f),
                        ("2 rays a pixel, picked, its room first", 2, 2, true, 0.1f),
                        ("4 rays a pixel, picked, its room first", 2, 4, true, 0.1f),
                        ("1 bounce path a pixel alone (3 rays and 1 to a fixture)", 5, 1, true, 0.1f),
                        ("1 ray a pixel picked and 1 bounce path", 6, 1, true, 0.1f),
                    };
                    foreach (var run in runs)
                    {
                        for (int i = 0; i < 3; i++) Shoot(target, run.mode, run.samples, 0, run.neighbours, 0.25f, 1 << 20, run.others);
                        Sync(target);
                        int n = s_Backend == "hardware" ? 20 : 6;
                        watch.Restart();
                        for (int i = 0; i < n; i++) Shoot(target, run.mode, run.samples, 0, run.neighbours, 0.25f, 1 << 20, run.others);
                        Sync(target);
                        double ms = watch.Elapsed.TotalMilliseconds / n;
                        float rays = MeanRays(target);
                        Log($"cost {s_Backend} {view.Name} {width}x{height}: {run.name}: {ms:0.00} ms, {rays:0.00} rays a pixel ({rays * width * height / 1e6:0.0} M rays, {rays * width * height / ms / 1e3:0} M rays/s)");
                        yield return null;
                    }
                }

                if (look)
                {
                    int tile = s_Backend == "hardware" ? 256 : 128;
                    float gain = 0f;
                    void Save(string name)
                    {
                        var pixels = Read(small);
                        if (gain <= 0f) gain = Gain(pixels);
                        SavePng(pixels, small.width, small.height, gain, Path.Combine(s_Dir, $"{view.Name}_{name}.png"));
                    }
                    // the truth: every fixture in reach, 16 rays each, four frames of them
                    for (int f = 0; f < 4; f++) Shoot(small, 1, 16, f, true, 0.25f, tile);
                    Save("a_reference");
                    yield return null;
                    // STEP=1: only the bake's first step as a picture — the shell from texels 10 cm apart, what stands in
                    // the room from a volume read without rays, at three sizes
                    if (Env("STEP", 0f) > 0.5f)
                    {
                        foreach (float volume in new[] { 0.5f, 0.25f, 0.125f })
                        {
                            cellB = volume;
                            for (int f = 0; f < 2; f++) { Shoot(small, 9, 9, f, true, 0.1f, tile / 4); yield return null; }
                            Save($"p_shell_100mm_rest_volume_{Mathf.RoundToInt(volume * 1000f):000}mm");
                            yield return null;
                        }
                        Log($"look {view.Name}: the first step's pictures written, gain {gain:0.000}");
                        continue;
                    }
                    Shoot(small, 1, 0, 0, true, 0.25f, tile);
                    Save("b_no_shadows");
                    for (int f = 0; f < 4; f++) Shoot(small, 1, 16, f, false, 0.25f, tile);
                    Save("c_own_room_only");
                    yield return null;
                    Shoot(small, 2, 1, 0, true, 0.25f, tile);
                    Save("d_1ray_raw");
                    for (int f = 0; f < 8; f++) Shoot(small, 2, 1, f, true, 0.25f, tile);
                    Save("e_1ray_8frames");
                    for (int f = 0; f < 32; f++) Shoot(small, 2, 1, f, true, 0.25f, tile);
                    Save("f_1ray_32frames");
                    Shoot(small, 2, 4, 0, true, 0.25f, tile);
                    Save("g_4rays_raw");
                    yield return null;
                    // the same one ray, sent to a fixture of another room ten times less often than its light alone asks
                    Shoot(small, 2, 1, 0, true, 0.25f, tile, 0.1f);
                    Save("d2_1ray_roomfirst_raw");
                    for (int f = 0; f < 8; f++) Shoot(small, 2, 1, f, true, 0.25f, tile, 0.1f);
                    Save("e2_1ray_roomfirst_8frames");
                    Shoot(small, 2, 2, 0, true, 0.25f, tile, 0.1f);
                    Save("g2_2rays_roomfirst_raw");
                    Shoot(small, 2, 4, 0, true, 0.25f, tile, 0.1f);
                    Save("g3_4rays_roomfirst_raw");
                    for (int f = 0; f < 8; f++) Shoot(small, 2, 4, f, true, 0.25f, tile, 0.1f);
                    Save("g4_4rays_roomfirst_8frames");
                    yield return null;
                    // one ray to the room's own fixtures alone (what other rooms send through doorways is lost)
                    Shoot(small, 2, 1, 0, false, 0.25f, tile, 0f);
                    Save("d3_1ray_ownroom_raw");
                    for (int f = 0; f < 8; f++) Shoot(small, 2, 1, f, false, 0.25f, tile, 0f);
                    Save("e3_1ray_ownroom_8frames");
                    yield return null;
                    // a baked volume read the way a machine without rays would read it: no ray to its corners, the light itself
                    // (not what each fixture sees) kept at each corner for the six axes
                    foreach (float cell in new[] { 0.5f, 0.25f, 0.125f })
                    {
                        for (int f = 0; f < 2; f++) { Shoot(small, 7, 9, f, true, cell, tile / 4); yield return null; }
                        Save($"n_volume_norays_{Mathf.RoundToInt(cell * 1000f):000}mm");
                        yield return null;
                    }
                    foreach (float cell in new[] { 0.5f, 0.25f, 0.125f })
                    {
                        for (int f = 0; f < 2; f++) { Shoot(small, 3, 9, f, true, cell, tile / 4); yield return null; }
                        Save($"h_volume_{Mathf.RoundToInt(cell * 1000f):000}mm");
                        yield return null;
                    }
                    foreach (float cell in new[] { 0.2f, 0.1f, 0.05f })
                    {
                        for (int f = 0; f < 2; f++) { Shoot(small, 4, 9, f, true, cell, tile / 2); yield return null; }
                        Save($"i_lightmap_{Mathf.RoundToInt(cell * 1000f):000}mm");
                        yield return null;
                    }
                    // the light after one bounce off grey (0.5) surfaces, by rays: what a traced bounce would add, and its noise
                    for (int f = 0; f < 96; f++) Shoot(small, 6, 1, f, true, 0.25f, tile, 0.1f);
                    Save("j_direct_and_bounce");
                    yield return null;
                    for (int f = 0; f < 96; f++) Shoot(small, 5, 1, f, true, 0.25f, tile, 0.1f);
                    Save("k_bounce_alone");
                    Shoot(small, 5, 1, 0, true, 0.25f, tile, 0.1f);
                    Save("l_bounce_1path_raw");
                    for (int f = 0; f < 8; f++) Shoot(small, 5, 1, f, true, 0.25f, tile, 0.1f);
                    Save("m_bounce_1path_8frames");
                    yield return null;
                    Shoot(small, 0, 0, 0, false, 0.25f, tile);
                    SavePng(Read(small), small.width, small.height, -1f, Path.Combine(s_Dir, $"{view.Name}_z_normals.png"));
                    Log($"look {view.Name}: pictures written, gain {gain:0.000}");
                }
            }
            target.Release();
            small.Release();
            Log("done");
        }

        /// <summary>Waits until the GPU has done everything asked of it so far.</summary>
        static void Sync(RenderTexture rt)
        {
            // (a read of a small texture of its own waits for everything before it all the same; a read of one pixel of a
            // big one takes a staging buffer of the whole of it, and hundreds of those in one editor tick ran the device
            // out of memory)
            if (s_Tiny == null)
            {
                s_Tiny = new RenderTexture(4, 4, 0, GraphicsFormat.R32G32B32A32_SFloat) { name = "RtSpikeSync" };
                s_Tiny.Create();
            }
            var request = AsyncGPUReadback.Request(s_Tiny, 0, GraphicsFormat.R32G32B32A32_SFloat);
            request.WaitForCompletion();
        }
        static RenderTexture s_Tiny;

        static float[] Read(RenderTexture rt)
        {
            var request = AsyncGPUReadback.Request(rt, 0, GraphicsFormat.R32G32B32A32_SFloat);
            request.WaitForCompletion();
            if (request.hasError) { Log("readback failed"); return new float[rt.width * rt.height * 4]; }
            return request.GetData<float>().ToArray();
        }

        static float MeanRays(RenderTexture rt)
        {
            var p = Read(rt);
            double sum = 0;
            for (int i = 3; i < p.Length; i += 4 * 97) sum += p[i];
            return (float)(sum / ((p.Length / 4 + 96) / 97));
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
            Object.DestroyImmediate(tex);
        }

        static byte ToByte(float linear) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(linear)) * 255f), 0, 255);
    }
}
