#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.UnifiedRayTracing;

namespace Stealth.Level
{
    /// <summary>
    /// The GPU side of the house's baked lamp shadows (<see cref="LampBake"/> feeds it; a test feeds it a room of its
    /// own): the software ray tracer's structure of the meshes given to it, the fixtures, and the map — one 3D texture,
    /// four bytes a point of <see cref="LampBakeGrid"/> — baked a box at a time (Art/Shaders/LampBake.urtshader) and
    /// filled where a point has no value of its own (LampBakeFill.compute). With doors (<see cref="LampBakeDoors"/>) a
    /// second map of the same size: the light through each room's openings from the rooms behind them. Needs compute
    /// shaders; nothing here waits for the GPU.
    /// </summary>
    public sealed class LampBaker : IDisposable
    {
        /// <summary>A ceiling fixture as the kernel takes it: its face (a rectangle looking down), what a square metre of it sends, its room.</summary>
        public struct Fixture
        {
            internal Vector3 Face;
            internal float HalfX, HalfZ;
            /// <summary>0: it does not burn, the room's share is found without it.</summary>
            internal float Weight;
            internal int Room;
            /// <summary>Its light's range (the doors' pass fades it as the lamp is drawn; 0: no light through a door).</summary>
            internal float Range;
        }

        /// <summary>Rays a fixture from a point at the most: a 4 × 4 grid over its face (the measured design; see <see cref="RaysOf"/>).</summary>
        public const int Rays = 16;
        /// <summary>The most points one dispatch takes (the scratch kept for it is 256 bytes a point).</summary>
        public const int RoomDispatch = 1 << 16;
        /// <summary>Rays that look for a solid round a point before any goes to a fixture (the kernel's six axes).</summary>
        public const int Probes = 6;

        static readonly int SamplesId = Shader.PropertyToID("_Samples"), FrameId = Shader.PropertyToID("_Frame"), PlanNXId = Shader.PropertyToID("_PlanNX"),
            PlanNZId = Shader.PropertyToID("_PlanNZ"), PlanCellId = Shader.PropertyToID("_PlanCell"), BoxXId = Shader.PropertyToID("_BoxX"),
            BoxLayerId = Shader.PropertyToID("_BoxLayer"), BoxZId = Shader.PropertyToID("_BoxZ"), BoxSizeZId = Shader.PropertyToID("_BoxSizeZ"),
            CellBaseId = Shader.PropertyToID("_CellBase"), SlabYId = Shader.PropertyToID("_SlabY"), GridMinId = Shader.PropertyToID("_GridMin"),
            FixturesId = Shader.PropertyToID("_Fixtures"), CellsId = Shader.PropertyToID("_Cells"), OutId = Shader.PropertyToID("_Out"),
            FromId = Shader.PropertyToID("_From"), ToId = Shader.PropertyToID("_To"), FromYId = Shader.PropertyToID("_FromY"), ToYId = Shader.PropertyToID("_ToY"),
            SizeXId = Shader.PropertyToID("_SizeX"), SizeLayersId = Shader.PropertyToID("_SizeLayers"), SizeZId = Shader.PropertyToID("_SizeZ"),
            GridXId = Shader.PropertyToID("_GridX"), GridLayersId = Shader.PropertyToID("_GridLayers"), GridZId = Shader.PropertyToID("_GridZ"),
            LastId = Shader.PropertyToID("_Last"), ModeId = Shader.PropertyToID("_Mode"), DoorMostId = Shader.PropertyToID("_DoorMost"),
            SidesId = Shader.PropertyToID("_Sides"), CellSidesId = Shader.PropertyToID("_CellSides"), IdsId = Shader.PropertyToID("_Ids"),
            OnlyRunId = Shader.PropertyToID("_OnlyRun"), OnlyKindId = Shader.PropertyToID("_OnlyKind"),
            CopyId = Shader.PropertyToID("_Copy"), SecondYId = Shader.PropertyToID("_SecondY"), FromSecondId = Shader.PropertyToID("_FromSecond"), ToSecondId = Shader.PropertyToID("_ToSecond"), PlanPerId = Shader.PropertyToID("_PlanPer");

        const GraphicsBuffer.Target Raw = GraphicsBuffer.Target.Raw;

        readonly LampBakeKit m_Kit;
        readonly LampBakeGrid m_Grid;
        readonly LightGrid m_Plan;
        RayTracingContext m_Context;
        IRayTracingShader m_Shader;
        IRayTracingAccelStruct m_Accel;
        readonly Dictionary<Mesh, bool> m_Meshes = new();
        readonly List<float> m_Gives = new(); // (RaysAPoint: what each fixture behind an opening gives)
        /// <summary>Fixtures a point only weighs, for the time of a ray.</summary>
        const int FixturesARay = 4;
        readonly HashSet<(Mesh, int)> m_Structured = new(); // (the submeshes that have a structure, or get one with the next Build)
        GraphicsBuffer m_Scratch, m_Fixtures, m_Cells, m_Sides, m_CellSides, m_Kind;
        // (a storey's plan cells for a room baked anew — what PlanAnew made of them, and the same on the device: 2 baked, 1 marked again, 0 not touched)
        readonly uint[] m_KindData;
        RenderTexture m_Map, m_Slab, m_DoorMap, m_Work;
        readonly Dictionary<int, Vector2Int> m_Runs = new(); // (each room's run of fixtures, as SetFixtures laid them)
        // a room baked anew a part a frame: each room's run of sides and the sides as SetDoors laid them (the room behind each);
        // where each fixture hangs, how far it lights, whether it burns and how big it is; the box in work, its pass and the room's run in that pass (-1: none)
        readonly Dictionary<int, Vector2Int> m_SideRuns = new();
        Vector3[] m_Faces = Array.Empty<Vector3>();
        float[] m_Ranges = Array.Empty<float>(), m_Weights = Array.Empty<float>(), m_Sizes = Array.Empty<float>(), m_Areas = Array.Empty<float>();
        LampBakeDoors.Side[] m_SideList = Array.Empty<LampBakeDoors.Side>();
        LampBakeGrid.Box m_AnewBox;
        int m_AnewMode = -1, m_AnewRun = -1;
        readonly bool m_Doors;
        int m_Fill = -1, m_Frame;
        uint m_NextId;

        public LampBakeGrid Grid => m_Grid;
        /// <summary>The map: x, storey × layers + layer, z; r, g, b the share for a surface facing up, across x, across z.</summary>
        public RenderTexture Map => m_Map;
        /// <summary>The doors' map (null without doors): r, g, b the light through the room's openings for a surface facing up, across x, across z (<see cref="LampBakeDoors.Encode"/>), a the opening's byte: the opening that gives a point the most and, <see cref="LampBakeGrid.NY"/> layers over it, the next one.</summary>
        public RenderTexture DoorMap => m_DoorMap;
        /// <summary>Submeshes in the structure, their triangles; submeshes whose mesh a compute shader cannot read (they cast nothing here).</summary>
        public int Instances { get; private set; }
        public long Triangles { get; private set; }
        public int Refused { get; private set; }
        /// <summary>The meshes refused, each with how many of its submeshes were asked for.</summary>
        public readonly Dictionary<Mesh, int> RefusedMeshes = new();

        /// <summary>Why this device or kit cannot bake (null: it can).</summary>
        public static string Unsupported(LampBakeKit kit)
        {
            if (kit == null || !kit.Whole) return "the kit of compute shaders is not whole (Resources/Lighting/LampBakeKit)";
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return "no compute shaders on this device";
            if (!SystemInfo.supports3DRenderTextures) return "no 3D render textures on this device";
            if (RayTracingContext.GetCapabilities(RayTracingBackend.Compute) == CapabilityMask.None) return "the software ray tracer does not run on this device";
            return null;
        }

        public LampBaker(LampBakeKit kit, LampBakeGrid grid, LightGrid plan, bool doors = false)
        {
            m_Kit = kit;
            m_Grid = grid;
            m_Plan = plan;
            m_Doors = doors;
            try
            {
                var resources = new RayTracingResources
                {
                    geometryPoolKernels = kit.GeometryPoolKernels, copyBuffer = kit.CopyBuffer, copyPositions = kit.CopyPositions, bitHistogram = kit.BitHistogram,
                    scatter = kit.Scatter, blockReducePart = kit.BlockReducePart, blockScan = kit.BlockScan, buildHlbvh = kit.BuildHlbvh, restructureBvh = kit.RestructureBvh,
                };
                m_Context = new RayTracingContext(RayTracingBackend.Compute, resources);
                m_Shader = m_Context.CreateRayTracingShader(kit.Kernel);
                m_Accel = m_Context.CreateAccelerationStructure(new AccelerationStructureOptions());
                m_Map = Volume("LampBake", grid.NX, grid.NY, grid.NZ);
                m_Slab = Volume("LampBake slab", grid.NX, doors ? grid.Layers * 2 : grid.Layers, grid.NZ); // (the doors' two halves go through it together)
                // (a storey's plan cells: the first fixture and the count of each cell's room, filled by SetFixtures)
                m_Cells = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, plan.NX * plan.NZ * plan.Floors), sizeof(uint)) { name = "LampBake cells" };
                m_KindData = new uint[Mathf.Max(1, plan.NX * plan.NZ)];
                m_Kind = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_KindData.Length, sizeof(uint)) { name = "LampBake kinds" };
                m_Kind.SetData(m_KindData);
                // (the kernel names the openings' buffers in either pass: without doors, one empty entry each)
                if (doors) m_DoorMap = Volume("LampBake doors", grid.NX, grid.NY * 2, grid.NZ);
                m_CellSides = new GraphicsBuffer(GraphicsBuffer.Target.Structured, doors ? m_Cells.count : 1, sizeof(uint)) { name = "LampBake cells' sides" };
                m_CellSides.SetData(new uint[m_CellSides.count]);
                m_Sides = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 3, 16) { name = "LampBake sides" };
                m_Sides.SetData(new Vector4[3]);
            }
            catch { Dispose(); throw; } // (a device that gives up half way keeps none of it)
        }

        static RenderTexture Volume(string name, int x, int y, int z)
        {
            var rt = new RenderTexture(x, y, 0, GraphicsFormat.R8G8B8A8_UNorm)
            {
                name = name, dimension = TextureDimension.Tex3D, volumeDepth = z, enableRandomWrite = true, useMipMap = false,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            rt.Create();
            return rt;
        }

        /// <summary>
        /// One submesh that stands still, to cast in the bake. False: its mesh's buffers cannot be read by a compute
        /// shader (a mesh imported for the GPU alone; a merged mesh must ask before its upload: <see cref="MeshBatcher.RawBuffers"/>).
        /// </summary>
        public bool Add(Mesh mesh, int submesh, Matrix4x4 localToWorld)
        {
            if (mesh == null) return false;
            if (!m_Meshes.TryGetValue(mesh, out bool ok)) m_Meshes[mesh] = ok = MakeRaw(mesh);
            if (!ok)
            {
                Refused++;
                RefusedMeshes[mesh] = RefusedMeshes.TryGetValue(mesh, out int n) ? n + 1 : 1;
                return false;
            }
            m_Accel.AddInstance(new MeshInstanceDesc(mesh, submesh) { localToWorldMatrix = localToWorld, instanceID = m_NextId++, enableTriangleCulling = false });
            Instances++;
            long triangles = mesh.GetIndexCount(submesh) / 3;
            Triangles += triangles;
            if (m_Structured.Add((mesh, submesh))) Unbuilt += triangles + SubmeshCost; // (the same mesh again is the same structure in another place)
            return true;
        }

        static bool MakeRaw(Mesh mesh)
        {
            try
            {
                if ((mesh.vertexBufferTarget & Raw) == 0 || (mesh.indexBufferTarget & Raw) == 0)
                {
                    mesh.vertexBufferTarget |= Raw;
                    mesh.indexBufferTarget |= Raw;
                }
                int stream = mesh.GetVertexAttributeStream(VertexAttribute.Position);
                using var vertices = stream >= 0 ? mesh.GetVertexBuffer(stream) : null;
                using var indices = mesh.GetIndexBuffer();
                return vertices != null && indices != null && (vertices.target & Raw) != 0 && (indices.target & Raw) != 0;
            }
            catch (Exception) { return false; } // (the engine refuses a mesh that lives on the GPU alone)
        }

        /// <summary>What a submesh's structure costs the card however few its triangles, in triangles: a big house has a thousand, most of them small.</summary>
        internal const long SubmeshCost = 20_000;
        /// <summary>Submeshes that have a structure of their own.</summary>
        internal int Structures => m_Structured.Count;

        /// <summary>What was added since the last <see cref="Build"/> and the next one builds a structure of, in triangles (<see cref="SubmeshCost"/>).</summary>
        public long Unbuilt { get; private set; }

        /// <summary>
        /// The structure of what was added since the last time, built on the GPU (a big house's in many goes: its
        /// thousand small submeshes in two held the picture for over a second each on the drive); after the last, boxes of up to <see cref="RoomDispatch"/> points can be baked.
        /// </summary>
        public void Build()
        {
            Unbuilt = 0;
            m_Scratch?.Dispose();
            m_Scratch = RayTracingHelper.CreateScratchBufferForBuildAndDispatch(m_Accel, m_Shader, RoomDispatch, 1, 1);
            using var cmd = new CommandBuffer { name = "LampBake structure" };
            m_Accel.Build(cmd, m_Scratch);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        /// <summary>The structure is built: the scratch shrinks to what a dispatch takes.</summary>
        public void Shrink()
        {
            m_Scratch?.Dispose();
            m_Scratch = RayTracingHelper.CreateScratchBufferForTrace(m_Shader, RoomDispatch, 1, 1);
        }

        /// <summary>
        /// The fixtures the next boxes are baked with, <b>sorted by room</b> (the kernel walks a room's run of them), and
        /// by them each plan cell's run. The same list in the same order with other weights is only its weights.
        /// </summary>
        public void SetFixtures(IReadOnlyList<Fixture> fixtures)
        {
            int n = Mathf.Max(1, fixtures.Count);
            if (m_Fixtures == null || m_Fixtures.count != n * 2)
            {
                m_Fixtures?.Dispose();
                m_Fixtures = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n * 2, 16) { name = "LampBake fixtures" };
                var range = m_Runs;
                range.Clear();
                for (int i = 0; i < fixtures.Count; i++)
                {
                    int room = fixtures[i].Room;
                    if (room < 0) continue; // (a lamp of no room lights no cell: −1 is also "outside")
                    if (i > 0 && fixtures[i - 1].Room > room) throw new ArgumentException("the fixtures are not sorted by room");
                    range[room] = range.TryGetValue(room, out var had) ? new Vector2Int(had.x, had.y + 1) : new Vector2Int(i, 1);
                }
                var cells = new uint[m_Cells.count];
                for (int f = 0; f < m_Plan.Floors; f++)
                    for (int z = 0; z < m_Plan.NZ; z++)
                        for (int x = 0; x < m_Plan.NX; x++)
                            if (range.TryGetValue(m_Plan.RoomAt(f, x, z), out var own))
                                cells[(f * m_Plan.NZ + z) * m_Plan.NX + x] = (uint)Mathf.Min(own.x, 0xFFFF) | (uint)Mathf.Min(own.y, 0xFFFF) << 16;
                m_Cells.SetData(cells);
            }
            var data = new Vector4[n * 2];
            if (m_Faces.Length != fixtures.Count)
            {
                m_Faces = new Vector3[fixtures.Count];
                m_Ranges = new float[fixtures.Count];
                m_Weights = new float[fixtures.Count];
                m_Sizes = new float[fixtures.Count];
                m_Areas = new float[fixtures.Count];
            }
            for (int i = 0; i < fixtures.Count; i++)
            {
                var f = fixtures[i];
                m_Faces[i] = f.Face;
                m_Ranges[i] = f.Range;
                m_Weights[i] = f.Weight;
                m_Areas[i] = 4f * f.HalfX * f.HalfZ;
                m_Sizes[i] = Mathf.Sqrt(f.HalfX * f.HalfX + f.HalfZ * f.HalfZ);
                data[i * 2] = new Vector4(f.Face.x, f.Face.y, f.Face.z, f.HalfX);
                data[i * 2 + 1] = new Vector4(f.HalfZ, f.Weight, f.Range, 0f);
            }
            // (the doors' pass counts a room's fixtures in the strongest one's weight: LampBakeDoors.Entry gives the rest)
            foreach (var run in m_Runs.Values)
            {
                float most = 0f;
                for (int i = run.x; i < run.x + run.y; i++) most = Mathf.Max(most, fixtures[i].Weight);
                if (most <= 0f) continue;
                for (int i = run.x; i < run.x + run.y; i++) data[i * 2 + 1].w = fixtures[i].Weight / most;
            }
            m_Fixtures.SetData(data);
        }

        /// <summary>
        /// The openings the doors' map is baked with, <b>sorted by the room they light</b> (<see cref="LampBakeDoors.Sides"/>),
        /// after <see cref="SetFixtures"/> (a side names the run of fixtures of the room behind it). Only a baker made with doors.
        /// </summary>
        public void SetDoors(IReadOnlyList<LampBakeDoors.Side> sides)
        {
            if (!m_Doors) throw new InvalidOperationException("this baker was made without doors");
            int n = Mathf.Max(1, sides.Count);
            m_Sides?.Dispose();
            m_Sides = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n * 3, 16) { name = "LampBake sides" };
            var data = new Vector4[n * 3];
            var range = new Dictionary<int, Vector2Int>();
            for (int i = 0; i < sides.Count; i++)
            {
                var s = sides[i];
                if (i > 0 && sides[i - 1].Room > s.Room) throw new ArgumentException("the sides are not sorted by room");
                range[s.Room] = range.TryGetValue(s.Room, out var had) ? new Vector2Int(had.x, had.y + 1) : new Vector2Int(i, 1);
                m_Runs.TryGetValue(s.Behind, out var behind);
                data[i * 3] = new Vector4(s.Centre.x, s.Centre.y, s.Along.x, s.Along.y);
                data[i * 3 + 1] = new Vector4(s.Half, s.Low, s.High, s.Byte);
                data[i * 3 + 2] = new Vector4(behind.x, behind.y, 0f, 0f);
            }
            m_Sides.SetData(data);
            m_SideRuns.Clear();
            foreach (var kv in range) m_SideRuns[kv.Key] = kv.Value;
            m_SideList = new LampBakeDoors.Side[sides.Count];
            for (int i = 0; i < sides.Count; i++) m_SideList[i] = sides[i];
            var cells = new uint[m_CellSides.count];
            for (int f = 0; f < m_Plan.Floors; f++)
                for (int z = 0; z < m_Plan.NZ; z++)
                    for (int x = 0; x < m_Plan.NX; x++)
                        if (range.TryGetValue(m_Plan.RoomAt(f, x, z), out var own))
                            cells[(f * m_Plan.NZ + z) * m_Plan.NX + x] = (uint)Mathf.Min(own.x, 0xFFFF) | (uint)Mathf.Min(own.y, 0xFFFF) << 16;
            m_CellSides.SetData(cells);
        }

        /// <summary>The house's maps: the rooms' own fixtures and, with doors, the light through the openings (a pass of the kernel each).</summary>
        public int Modes => m_DoorMap != null ? 2 : 1;

        /// <summary>
        /// A storey of the whole house in one pass, in parts of about <paramref name="most"/> rays (<see cref="LampBakeGrid.Units"/>):
        /// every point of it once, a tile counted by the rooms its plan cells are of (<see cref="RaysAPoint"/>); a point the
        /// kernel passes by — of no room, of a room with nothing in this pass — by a sixteenth of a ray.
        /// </summary>
        public void PlanWhole(int storey, int mode, long most, List<LampBakeGrid.Unit> into)
        {
            float per = HousePlan.Res / m_Grid.Cell; // (grid points a plan cell)
            var rooms = new Dictionary<int, int>();
            long RaysALayer(int x0, int z0, int sx, int sz)
            {
                rooms.Clear();
                int cells = 0;
                int cx1 = Mathf.FloorToInt((x0 + sx - 0.5f) / per), cz1 = Mathf.FloorToInt((z0 + sz - 0.5f) / per);
                for (int cz = Mathf.FloorToInt((z0 + 0.5f) / per); cz <= cz1; cz++)
                    for (int cx = Mathf.FloorToInt((x0 + 0.5f) / per); cx <= cx1; cx++, cells++)
                    {
                        int room = m_Plan.RoomAt(storey, cx, cz);
                        if (Bakes(room, mode)) rooms[room] = rooms.TryGetValue(room, out int n) ? n + 1 : 1;
                    }
                var area = new Rect(m_Grid.Origin.x + x0 * m_Grid.Cell, m_Grid.Origin.y + z0 * m_Grid.Cell, sx * m_Grid.Cell, sz * m_Grid.Cell);
                long rays = 0;
                foreach (var kv in rooms) rays += kv.Value * RaysAPoint(kv.Key, mode, area);
                return rays * sx * sz / Mathf.Max(1, cells) + sx * sz / 16 + 1; // (never nothing: a part that costs nothing is left out)
            }
            LampBakeGrid.Units(m_Grid.Storey(storey), Mathf.Max(1, Mathf.RoundToInt(8 * per)), RaysALayer, most, RoomDispatch, into);
        }

        /// <summary>Bakes a part of the house in one pass (<see cref="PlanWhole"/>): no more than <see cref="RoomDispatch"/> points.</summary>
        public void Bake(LampBakeGrid.Box box, int mode)
        {
            if (box.Points <= 0) return;
            using var cmd = new CommandBuffer { name = "LampBake" };
            Bake(cmd, box, mode, mode == 1 ? m_DoorMap : m_Map, box.Storey * m_Grid.Layers, -1);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        /// <summary>
        /// How far one sees from a place, every way, into a slice of <paramref name="into"/> (a square of ways, one float each;
        /// <see cref="GlassRooms"/>): up to <see cref="RoomDispatch"/> rays, so it goes with the scratch a room takes.
        /// </summary>
        public void See(Vector3 eye, RenderTexture into, int slice)
        {
            if (into.width * into.height > RoomDispatch) throw new ArgumentException("more ways than a dispatch takes");
            using var cmd = new CommandBuffer { name = "Glass depth" };
            Name(cmd, 2, slice, -1, into);
            m_Shader.SetIntParam(cmd, BoxXId, 0);
            m_Shader.SetIntParam(cmd, BoxLayerId, 0);
            m_Shader.SetIntParam(cmd, BoxZId, 0);
            m_Shader.SetIntParam(cmd, BoxSizeZId, into.width);
            m_Shader.SetIntParam(cmd, CellBaseId, 0);
            m_Shader.SetIntParam(cmd, SecondYId, 0);
            m_Shader.SetVectorParam(cmd, GridMinId, eye);
            m_Shader.Dispatch(cmd, m_Scratch, (uint)into.width, (uint)into.height, 1);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        void Bake(CommandBuffer cmd, LampBakeGrid.Box box)
        {
            if (box.Points <= 0) return;
            Bake(cmd, box, 0, m_Map, box.Storey * m_Grid.Layers, -1);
            if (m_DoorMap != null) Bake(cmd, box, 1, m_DoorMap, box.Storey * m_Grid.Layers, -1);
        }

        /// <summary><paramref name="slabY"/>: the storey's first layer in <paramref name="into"/>; <paramref name="only"/>: under 0 every point, else those the cells' kinds name (<see cref="PlanAnew"/>).</summary>
        void Bake(CommandBuffer cmd, LampBakeGrid.Box box, int mode, RenderTexture into, int slabY, int only)
        {
            var min = m_Grid.SlabMin(box.Storey);
            Name(cmd, mode, slabY, only, into);
            m_Shader.SetIntParam(cmd, BoxXId, box.Min.x);
            m_Shader.SetIntParam(cmd, BoxLayerId, box.Min.y);
            m_Shader.SetIntParam(cmd, BoxZId, box.Min.z);
            m_Shader.SetIntParam(cmd, BoxSizeZId, box.Size.z);
            m_Shader.SetIntParam(cmd, CellBaseId, box.Storey * m_Plan.NX * m_Plan.NZ);
            m_Shader.SetIntParam(cmd, SecondYId, SecondOf(into));
            m_Shader.SetVectorParam(cmd, GridMinId, new Vector4(min.x, min.y, min.z, m_Grid.Cell));
            // (laid flat: a thread's y counts the box's points along z, layer after layer)
            m_Shader.Dispatch(cmd, m_Scratch, (uint)box.Size.x, (uint)(box.Size.z * box.Size.y), 1);
        }

        /// <summary>What every run of the kernel names, asked for or not: one with a buffer unset does not run.</summary>
        void Name(CommandBuffer cmd, int mode, int slabY, int only, RenderTexture into)
        {
            m_Shader.SetAccelerationStructure(cmd, "_AccelStruct", m_Accel);
            m_Shader.SetIntParam(cmd, SamplesId, Rays);
            m_Shader.SetIntParam(cmd, FrameId, m_Frame++);
            m_Shader.SetIntParam(cmd, PlanNXId, m_Plan.NX);
            m_Shader.SetIntParam(cmd, PlanNZId, m_Plan.NZ);
            m_Shader.SetFloatParam(cmd, PlanCellId, HousePlan.Res);
            m_Shader.SetIntParam(cmd, SlabYId, slabY);
            m_Shader.SetIntParam(cmd, OnlyRunId, only);
            m_Shader.SetBufferParam(cmd, OnlyKindId, m_Kind);
            m_Shader.SetBufferParam(cmd, FixturesId, m_Fixtures);
            m_Shader.SetBufferParam(cmd, CellsId, m_Cells);
            m_Shader.SetIntParam(cmd, ModeId, mode);
            m_Shader.SetFloatParam(cmd, DoorMostId, LampBakeDoors.Most);
            m_Shader.SetBufferParam(cmd, SidesId, m_Sides);
            m_Shader.SetBufferParam(cmd, CellSidesId, m_CellSides);
            m_Shader.SetTextureParam(cmd, OutId, into);
        }

        /// <summary>The runs a storey's <see cref="Fill(LampBakeGrid.Box,int)"/> takes: two a map.</summary>
        public int FillRuns => 2 * Modes;

        /// <summary>
        /// Gives the points of a baked storey that have no value their neighbours' (twice over), and the rest of them a full
        /// share: a part of one of its <see cref="FillRuns"/> runs. A run goes over the whole storey, in any parts, before
        /// the next begins (each reads what the one before it wrote, a point round itself).
        /// </summary>
        public void Fill(LampBakeGrid.Box box, int run)
        {
            if (box.Points <= 0) return;
            int slab = box.Storey * m_Grid.Layers;
            bool ids = run >= 2;
            var map = ids ? m_DoorMap : m_Map;
            using var cmd = new CommandBuffer { name = "LampBake fill" };
            if (run % 2 == 0) FillPass(cmd, map, slab, m_Slab, 0, box, false, ids, -1, false);
            else FillPass(cmd, m_Slab, 0, map, slab, box, true, ids, -1, false);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        void Fill(CommandBuffer cmd, LampBakeGrid.Box box)
        {
            if (box.Points <= 0) return;
            int slab = box.Storey * m_Grid.Layers;
            FillPass(cmd, m_Map, slab, m_Slab, 0, m_Grid.Wider(box), false, false, -1, false);
            FillPass(cmd, m_Slab, 0, m_Map, slab, box, true, false, -1, false);
            if (m_DoorMap == null) return;
            FillPass(cmd, m_DoorMap, slab, m_Slab, 0, m_Grid.Wider(box), false, true, -1, false);
            FillPass(cmd, m_Slab, 0, m_DoorMap, slab, box, true, true, -1, false);
        }

        /// <summary>How many layers over a point's strongest opening its next one is kept in a doors' map (the house's) or in a scratch (a storey's).</summary>
        int SecondOf(RenderTexture doors) => doors == m_DoorMap ? m_Grid.NY : m_Grid.Layers;

        /// <summary><paramref name="only"/>: under 0 every point is filled, else those the cells' kinds name; <paramref name="copy"/>: the box as it is.</summary>
        void FillPass(CommandBuffer cmd, RenderTexture from, int fromY, RenderTexture to, int toY, LampBakeGrid.Box box, bool last, bool ids, int only, bool copy)
        {
            if (m_Fill < 0) m_Fill = m_Kit.Fill.FindKernel("Fill");
            var fill = m_Kit.Fill;
            cmd.SetComputeIntParam(fill, CopyId, copy ? 1 : 0);
            cmd.SetComputeIntParam(fill, OnlyRunId, only);
            // (the buffer is named in every run: a kernel asked to run with one of its buffers unset does not run)
            cmd.SetComputeBufferParam(fill, m_Fill, OnlyKindId, m_Kind);
            cmd.SetComputeIntParam(fill, PlanNXId, m_Plan.NX);
            cmd.SetComputeIntParam(fill, PlanNZId, m_Plan.NZ);
            cmd.SetComputeFloatParam(fill, PlanPerId, HousePlan.Res / m_Grid.Cell);
            cmd.SetComputeIntParam(fill, IdsId, ids ? 1 : 0);
            cmd.SetComputeTextureParam(fill, m_Fill, FromId, from);
            cmd.SetComputeTextureParam(fill, m_Fill, ToId, to);
            cmd.SetComputeIntParam(fill, FromYId, fromY);
            cmd.SetComputeIntParam(fill, ToYId, toY);
            cmd.SetComputeIntParam(fill, FromSecondId, SecondOf(from));
            cmd.SetComputeIntParam(fill, ToSecondId, SecondOf(to));
            cmd.SetComputeIntParam(fill, BoxXId, box.Min.x);
            cmd.SetComputeIntParam(fill, BoxLayerId, box.Min.y);
            cmd.SetComputeIntParam(fill, BoxZId, box.Min.z);
            cmd.SetComputeIntParam(fill, SizeXId, box.Size.x);
            cmd.SetComputeIntParam(fill, SizeLayersId, box.Size.y);
            cmd.SetComputeIntParam(fill, SizeZId, box.Size.z);
            cmd.SetComputeIntParam(fill, GridXId, m_Grid.NX);
            cmd.SetComputeIntParam(fill, GridLayersId, m_Grid.Layers);
            cmd.SetComputeIntParam(fill, GridZId, m_Grid.NZ);
            cmd.SetComputeIntParam(fill, LastId, last ? 1 : 0);
            cmd.DispatchCompute(fill, m_Fill, (box.Size.x + 3) / 4, (box.Size.y + 3) / 4, (box.Size.z + 3) / 4);
        }

        /// <summary>A box baked anew and filled in one go (a room whose lamps changed): no frame shows it half done.</summary>
        public void Rebake(LampBakeGrid.Box box)
        {
            if (box.Points <= 0) return;
            var pieces = new List<LampBakeGrid.Box>();
            LampBakeGrid.Split(box, RoomDispatch, pieces);
            using var cmd = new CommandBuffer { name = "LampBake room" };
            foreach (var piece in pieces) Bake(cmd, piece);
            Fill(cmd, box);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        /// <summary>Whether a room has anything in a pass's map: fixtures of its own (0), openings light comes through (1, only with doors).</summary>
        public bool Bakes(int room, int mode) => mode == 1 ? m_DoorMap != null && m_SideRuns.ContainsKey(room) : m_Runs.ContainsKey(room);

        /// <summary>
        /// The rays a fixture gets from a point where it gives this share of the light a surface there could get (the most of
        /// the six ways one can face): the kernel's own rule. One that gives a fiftieth moves the point's value by no more
        /// than that whatever its ray meets, and one that gives less than a five-hundredth is left out (a long corridor has two
        /// hundred fixtures, and a dozen light a point); a point's rays are cast one after another, so their number is a frame's length.
        /// </summary>
        public static int RaysOf(float share) => share >= 0.2f ? Rays : share >= 0.08f ? 9 : share >= 0.02f ? 4 : share >= 0.002f ? 1 : 0;

        /// <summary>
        /// The rays a point of a room is counted to cost in a pass, for points over <paramref name="area"/> (a rectangle on
        /// the plan, x and z) — the six that look for a solid round it and <see cref="Rays"/> a fixture the kernel goes to
        /// (fewer for one that gives little, <see cref="RaysOf"/>): the room's own that burn, or (pass 1) those behind its openings that burn, light as far as the area and
        /// have a straight way to it through their opening — the kernel's own test, at the area's middle, as loose as the
        /// area is wide.
        /// </summary>
        public long RaysAPoint(int room, int mode, Rect area)
        {
            if (mode != 1)
            {
                if (!m_Runs.TryGetValue(room, out var own)) return Probes;
                // (what a fixture gives each way at the area's middle, a metre and a half under its face, as from a point)
                Vector2 Gives(int k, out float down)
                {
                    float dx = m_Faces[k].x - area.center.x, dz = m_Faces[k].z - area.center.y, d2 = dx * dx + dz * dz + 1.5f * 1.5f;
                    float e = m_Weights[k] * m_Areas[k] * 1.5f / (d2 * d2);
                    down = e * 1.5f;
                    return new Vector2(e * dx, e * dz);
                }
                float up = 0f, xp = 0f, xm = 0f, zp = 0f, zm = 0f;
                int to = Mathf.Min(own.x + own.y, m_Weights.Length);
                for (int k = own.x; k < to; k++)
                {
                    var e = Gives(k, out float down);
                    up += down;
                    if (e.x > 0f) xp += e.x; else xm -= e.x;
                    if (e.y > 0f) zp += e.y; else zm -= e.y;
                }
                long rays = Probes;
                for (int k = own.x; k < to; k++)
                {
                    if (!(m_Weights[k] > 0f)) continue;
                    var e = Gives(k, out float down);
                    float share = Mathf.Max(down / Mathf.Max(up, 1e-12f), Mathf.Abs(e.x) / Mathf.Max(e.x > 0f ? xp : xm, 1e-12f), Mathf.Abs(e.y) / Mathf.Max(e.y > 0f ? zp : zm, 1e-12f));
                    rays += RaysOf(share);
                }
                return rays + own.y / FixturesARay;
            }
            if (!m_SideRuns.TryGetValue(room, out var sides)) return Probes;
            Vector2 p = area.center;
            float slack = 0.5f * Mathf.Sqrt(area.width * area.width + area.height * area.height);
            long cast = Probes;
            for (int s = sides.x; s < sides.x + sides.y && s < m_SideList.Length; s++)
            {
                var side = m_SideList[s];
                if (side.Byte == 0 || !m_Runs.TryGetValue(side.Behind, out var behind)) continue; // (the kernel passes by a side without a byte)
                m_Gives.Clear();
                float most = 0f;
                var n = new Vector2(-side.Along.y, side.Along.x);
                float mine = Vector2.Dot(side.Centre - p, n);
                for (int k = behind.x; k < behind.x + behind.y && k < m_Faces.Length; k++)
                {
                    if (!(m_Weights[k] > 0f)) continue;
                    var c = new Vector2(m_Faces[k].x, m_Faces[k].z);
                    float dx = Mathf.Max(0f, Mathf.Max(area.xMin - c.x, c.x - area.xMax)), dz = Mathf.Max(0f, Mathf.Max(area.yMin - c.y, c.y - area.yMax));
                    if (!(dx * dx + dz * dz < m_Ranges[k] * m_Ranges[k])) continue;
                    // (the fixture is past the wall the area is before, and the way to it crosses the wall at the opening)
                    float across = Vector2.Dot(c - p, n);
                    float t = Mathf.Abs(across) > 1e-5f ? mine / across : -1f;
                    if ((t <= 0f || t >= 1f) && Mathf.Abs(mine) > slack) continue;
                    float along = Vector2.Dot(p + (c - p) * Mathf.Clamp01(t) - side.Centre, side.Along);
                    if (Mathf.Abs(along) > side.Half + m_Sizes[k] + slack) continue;
                    float d2 = (c - p).sqrMagnitude + 1.5f * 1.5f, gives = m_Weights[k] * m_Areas[k] / (d2 * Mathf.Sqrt(d2));
                    m_Gives.Add(gives);
                    most += gives;
                }
                foreach (float gives in m_Gives) cast += RaysOf(gives / most);
                cast += behind.y / FixturesARay;
            }
            return cast;
        }

        /// <summary>
        /// What is baked anew of a room on one storey, and in what parts (<see cref="LampBakeGrid.Units"/>). The plan cells
        /// of <paramref name="box"/> (the room's, <see cref="LampBakeGrid.RoomBox"/>) each get a kind — 2: its points are
        /// baked: the room's own cells, in the doors' pass with a <paramref name="cause"/> (the one room behind an opening
        /// whose fixtures changed; −1: any) only those a fixture of that room can light through an opening
        /// (<see cref="LampBakeDoors.Reaches"/>); 1: a cell within <see cref="LampBakeGrid.RoomMargin"/> points of one of
        /// those, whose points cost only their probes; 0: not touched. Returns the box round the cells that are touched
        /// (no points: nothing to bake) and adds its parts: tiles of such cells in runs of layers of about
        /// <paramref name="most"/> rays, a tile counted by what its own points cost (<see cref="RaysAPoint"/>).
        /// </summary>
        public LampBakeGrid.Box PlanAnew(LampBakeGrid.Box box, int room, int mode, int cause, long most, List<LampBakeGrid.Unit> into)
        {
            var none = new LampBakeGrid.Box(box.Storey, box.Min, Vector3Int.zero);
            if (box.Points <= 0) return none;
            int nx = m_Plan.NX, nz = m_Plan.NZ;
            float per = HousePlan.Res / m_Grid.Cell; // (grid points a plan cell)
            int reach = Mathf.Max(1, Mathf.CeilToInt(LampBakeGrid.RoomMargin / per));
            int Cell(int p) => Mathf.FloorToInt((p + 0.5f) / per);
            int cx0 = Mathf.Clamp(Cell(box.Min.x), 0, nx - 1), cx1 = Mathf.Clamp(Cell(box.Min.x + box.Size.x - 1), 0, nx - 1);
            int cz0 = Mathf.Clamp(Cell(box.Min.z), 0, nz - 1), cz1 = Mathf.Clamp(Cell(box.Min.z + box.Size.z - 1), 0, nz - 1);
            Array.Clear(m_KindData, 0, m_KindData.Length);
            // (the sides of the room the cause stands behind, and the cause's fixtures: where they cannot reach, nothing changed)
            Vector2Int sides = default, behind = default;
            bool narrowed = mode == 1 && cause >= 0 && m_SideRuns.TryGetValue(room, out sides) && m_Runs.TryGetValue(cause, out behind);
            int ax0 = int.MaxValue, ax1 = int.MinValue, az0 = int.MaxValue, az1 = int.MinValue;
            for (int z = cz0; z <= cz1; z++)
                for (int x = cx0; x <= cx1; x++)
                {
                    if (m_Plan.RoomAt(box.Storey, x, z) != room) continue;
                    if (narrowed)
                    {
                        var cell = new Rect(m_Grid.Origin.x + x * HousePlan.Res, m_Grid.Origin.y + z * HousePlan.Res, HousePlan.Res, HousePlan.Res);
                        bool lit = false;
                        for (int s = sides.x; s < sides.x + sides.y && s < m_SideList.Length && !lit; s++)
                        {
                            if (m_SideList[s].Byte == 0 || m_SideList[s].Behind != cause) continue;
                            for (int k = behind.x; k < behind.x + behind.y && k < m_Faces.Length && !lit; k++)
                                lit = LampBakeDoors.Reaches(m_SideList[s], new Vector2(m_Faces[k].x, m_Faces[k].z), m_Sizes[k], m_Ranges[k], cell);
                        }
                        if (!lit) continue;
                    }
                    m_KindData[z * nx + x] = 2;
                    ax0 = Mathf.Min(ax0, x); ax1 = Mathf.Max(ax1, x); az0 = Mathf.Min(az0, z); az1 = Mathf.Max(az1, z);
                }
            if (ax1 < ax0) return none;
            // (the cells by them, as far as the fill reads: a cell at the least — the kernel asks cell by cell)
            int bx0 = Mathf.Max(cx0, ax0 - reach), bx1 = Mathf.Min(cx1, ax1 + reach), bz0 = Mathf.Max(cz0, az0 - reach), bz1 = Mathf.Min(cz1, az1 + reach);
            for (int z = bz0; z <= bz1; z++)
                for (int x = bx0; x <= bx1; x++)
                {
                    if (m_KindData[z * nx + x] != 0) continue;
                    bool by = false;
                    for (int dz = -reach; dz <= reach && !by; dz++)
                        for (int dx = -reach; dx <= reach && !by; dx++)
                        {
                            int ox = x + dx, oz = z + dz;
                            by = ox >= 0 && oz >= 0 && ox < nx && oz < nz && m_KindData[oz * nx + ox] == 2;
                        }
                    if (by) m_KindData[z * nx + x] = 1;
                }
            // (the points of those cells, inside the room's box: a point p stands in the cell (p + 0.5) / per)
            int px0 = Mathf.Max(box.Min.x, Mathf.CeilToInt(bx0 * per - 0.5f)), px1 = Mathf.Min(box.Min.x + box.Size.x, Mathf.CeilToInt((bx1 + 1) * per - 0.5f));
            int pz0 = Mathf.Max(box.Min.z, Mathf.CeilToInt(bz0 * per - 0.5f)), pz1 = Mathf.Min(box.Min.z + box.Size.z, Mathf.CeilToInt((bz1 + 1) * per - 0.5f));
            if (px1 <= px0 || pz1 <= pz0) return none;
            var tight = new LampBakeGrid.Box(box.Storey, new Vector3Int(px0, box.Min.y, pz0), new Vector3Int(px1 - px0, box.Size.y, pz1 - pz0));
            long RaysALayer(int x0, int z0, int sx, int sz)
            {
                int own = 0, near = 0;
                for (int z = z0; z < z0 + sz; z++)
                    for (int x = x0; x < x0 + sx; x++)
                    {
                        int cx = Cell(x), cz = Cell(z);
                        uint k = cx >= 0 && cz >= 0 && cx < nx && cz < nz ? m_KindData[cz * nx + cx] : 0u;
                        if (k == 2) own++;
                        else if (k == 1) near++;
                    }
                long rays = (long)near * Probes;
                if (own > 0) rays += own * RaysAPoint(room, mode, new Rect(m_Grid.Origin.x + x0 * m_Grid.Cell, m_Grid.Origin.y + z0 * m_Grid.Cell, sx * m_Grid.Cell, sz * m_Grid.Cell));
                return rays;
            }
            // (a tile of four plan cells a side; smaller where a single layer of one would be more than is asked for)
            int from = into.Count;
            for (int cells = 4; cells >= 1; cells /= 2)
            {
                into.RemoveRange(from, into.Count - from);
                LampBakeGrid.Units(tight, Mathf.Max(1, Mathf.RoundToInt(cells * per)), RaysALayer, most, RoomDispatch, into);
                bool over = false;
                for (int i = from; i < into.Count && !over; i++) over = into[i].Rays > most;
                if (!over) break;
            }
            return tight;
        }

        /// <summary>
        /// A room is about to be baked anew a part a frame (<see cref="BakeAnew"/>, then <see cref="EndAnew"/>), as
        /// <see cref="PlanAnew"/> has just laid it out (<paramref name="box"/>: the box it gave): the map round the box goes
        /// into a storey's scratch, where the parts are baked — the map itself shows the room as it was until the last
        /// part is done, never half of it. One room and pass at a time.
        /// </summary>
        public void BeginAnew(LampBakeGrid.Box box, int room, int mode)
        {
            if (!Bakes(room, mode)) throw new InvalidOperationException($"room {room} has nothing in pass {mode}");
            if (m_Work == null) m_Work = Volume("LampBake work", m_Grid.NX, m_Doors ? m_Grid.Layers * 2 : m_Grid.Layers, m_Grid.NZ);
            m_AnewBox = box;
            m_AnewMode = mode;
            m_AnewRun = 0;
            m_Kind.SetData(m_KindData);
            using var cmd = new CommandBuffer { name = "LampBake room begins" };
            // (two points wider: the fill's first run goes a point past the box and reads a point past that)
            FillPass(cmd, mode == 1 ? m_DoorMap : m_Map, box.Storey * m_Grid.Layers, m_Work, 0, m_Grid.Wider(m_Grid.Wider(box)), false, mode == 1, -1, true);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        /// <summary>A part of the room in work (<see cref="PlanAnew"/>), into the scratch.</summary>
        public void BakeAnew(LampBakeGrid.Box part)
        {
            if (m_AnewRun < 0) throw new InvalidOperationException("no room is being baked anew");
            if (part.Points <= 0) return;
            using var cmd = new CommandBuffer { name = "LampBake room" };
            Bake(cmd, part, m_AnewMode, m_Work, 0, m_AnewRun);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        /// <summary>The room in work is whole: its points are filled and go into the map, the points of other rooms stay as the map has them.</summary>
        public void EndAnew()
        {
            if (m_AnewRun < 0) throw new InvalidOperationException("no room is being baked anew");
            var box = m_AnewBox;
            bool ids = m_AnewMode == 1;
            using var cmd = new CommandBuffer { name = "LampBake room ends" };
            FillPass(cmd, m_Work, 0, m_Slab, 0, m_Grid.Wider(box), false, ids, m_AnewRun, false);
            FillPass(cmd, m_Slab, 0, ids ? m_DoorMap : m_Map, box.Storey * m_Grid.Layers, box, true, ids, m_AnewRun, false);
            Graphics.ExecuteCommandBuffer(cmd);
            m_AnewRun = m_AnewMode = -1;
        }

        public void Dispose()
        {
            m_Scratch?.Dispose();
            m_Fixtures?.Dispose();
            m_Cells?.Dispose();
            m_Sides?.Dispose();
            m_CellSides?.Dispose();
            m_Kind?.Dispose();
            m_Scratch = m_Fixtures = m_Cells = m_Sides = m_CellSides = m_Kind = null;
            m_Accel?.Dispose();
            m_Context?.Dispose();
            m_Accel = null;
            m_Context = null;
            Drop(ref m_Map);
            Drop(ref m_Slab);
            Drop(ref m_DoorMap);
            Drop(ref m_Work);
        }

        static void Drop(ref RenderTexture rt)
        {
            if (rt == null) return;
            rt.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(rt); else UnityEngine.Object.DestroyImmediate(rt);
            rt = null;
        }
    }
}
#endif
