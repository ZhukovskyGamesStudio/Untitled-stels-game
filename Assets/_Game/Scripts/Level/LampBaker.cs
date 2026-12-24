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

        /// <summary>Rays a fixture from a point: a 4 × 4 grid over its face (the measured design).</summary>
        public const int Rays = 16;
        /// <summary>The points one dispatch takes when a room is baked anew (the scratch kept for it is 256 bytes a point).</summary>
        public const int RoomDispatch = 1 << 16;

        static readonly int SamplesId = Shader.PropertyToID("_Samples"), FrameId = Shader.PropertyToID("_Frame"), PlanNXId = Shader.PropertyToID("_PlanNX"),
            PlanNZId = Shader.PropertyToID("_PlanNZ"), PlanCellId = Shader.PropertyToID("_PlanCell"), BoxXId = Shader.PropertyToID("_BoxX"),
            BoxLayerId = Shader.PropertyToID("_BoxLayer"), BoxZId = Shader.PropertyToID("_BoxZ"), BoxSizeZId = Shader.PropertyToID("_BoxSizeZ"),
            CellBaseId = Shader.PropertyToID("_CellBase"), SlabYId = Shader.PropertyToID("_SlabY"), GridMinId = Shader.PropertyToID("_GridMin"),
            FixturesId = Shader.PropertyToID("_Fixtures"), CellsId = Shader.PropertyToID("_Cells"), OutId = Shader.PropertyToID("_Out"),
            FromId = Shader.PropertyToID("_From"), ToId = Shader.PropertyToID("_To"), FromYId = Shader.PropertyToID("_FromY"), ToYId = Shader.PropertyToID("_ToY"),
            SizeXId = Shader.PropertyToID("_SizeX"), SizeLayersId = Shader.PropertyToID("_SizeLayers"), SizeZId = Shader.PropertyToID("_SizeZ"),
            GridXId = Shader.PropertyToID("_GridX"), GridLayersId = Shader.PropertyToID("_GridLayers"), GridZId = Shader.PropertyToID("_GridZ"),
            LastId = Shader.PropertyToID("_Last"), ModeId = Shader.PropertyToID("_Mode"), DoorMostId = Shader.PropertyToID("_DoorMost"),
            SidesId = Shader.PropertyToID("_Sides"), CellSidesId = Shader.PropertyToID("_CellSides"), IdsId = Shader.PropertyToID("_Ids");

        const GraphicsBuffer.Target Raw = GraphicsBuffer.Target.Raw;

        readonly LampBakeKit m_Kit;
        readonly LampBakeGrid m_Grid;
        readonly LightGrid m_Plan;
        RayTracingContext m_Context;
        IRayTracingShader m_Shader;
        IRayTracingAccelStruct m_Accel;
        readonly Dictionary<Mesh, bool> m_Meshes = new();
        GraphicsBuffer m_Scratch, m_Fixtures, m_Cells, m_Sides, m_CellSides;
        RenderTexture m_Map, m_Slab, m_DoorMap;
        readonly Dictionary<int, Vector2Int> m_Runs = new(); // (each room's run of fixtures, as SetFixtures laid them)
        readonly bool m_Doors;
        int m_Fill = -1, m_Frame;
        uint m_NextId;

        public LampBakeGrid Grid => m_Grid;
        /// <summary>The map: x, storey × layers + layer, z; r, g, b the share for a surface facing up, across x, across z.</summary>
        public RenderTexture Map => m_Map;
        /// <summary>The doors' map (null without doors): r, g, b the light through the room's openings for a surface facing up, across x, across z (<see cref="LampBakeDoors.Encode"/>), a the opening's byte.</summary>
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
                m_Slab = Volume("LampBake slab", grid.NX, grid.Layers, grid.NZ);
                // (a storey's plan cells: the first fixture and the count of each cell's room, filled by SetFixtures)
                m_Cells = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, plan.NX * plan.NZ * plan.Floors), sizeof(uint)) { name = "LampBake cells" };
                // (the kernel names the openings' buffers in either pass: without doors, one empty entry each)
                if (doors) m_DoorMap = Volume("LampBake doors", grid.NX, grid.NY, grid.NZ);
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
            Triangles += mesh.GetIndexCount(submesh) / 3;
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

        /// <summary>The structure of what was added, built on the GPU; after it boxes of up to <paramref name="dispatch"/> points can be baked.</summary>
        public void Build(int dispatch = LampBakeGrid.MostInADispatch)
        {
            m_Scratch?.Dispose();
            m_Scratch = RayTracingHelper.CreateScratchBufferForBuildAndDispatch(m_Accel, m_Shader, (uint)Mathf.Max(dispatch, 1), 1, 1);
            using var cmd = new CommandBuffer { name = "LampBake structure" };
            m_Accel.Build(cmd, m_Scratch);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        /// <summary>The whole map is baked: the scratch shrinks to what a room baked anew takes (the first is 256 MB a million points).</summary>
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
            for (int i = 0; i < fixtures.Count; i++)
            {
                var f = fixtures[i];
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
            var cells = new uint[m_CellSides.count];
            for (int f = 0; f < m_Plan.Floors; f++)
                for (int z = 0; z < m_Plan.NZ; z++)
                    for (int x = 0; x < m_Plan.NX; x++)
                        if (range.TryGetValue(m_Plan.RoomAt(f, x, z), out var own))
                            cells[(f * m_Plan.NZ + z) * m_Plan.NX + x] = (uint)Mathf.Min(own.x, 0xFFFF) | (uint)Mathf.Min(own.y, 0xFFFF) << 16;
            m_CellSides.SetData(cells);
        }

        /// <summary>Bakes a box of points (no more than the structure was built for, or after <see cref="Shrink"/> <see cref="RoomDispatch"/>).</summary>
        public void Bake(LampBakeGrid.Box box)
        {
            using var cmd = new CommandBuffer { name = "LampBake" };
            Bake(cmd, box);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        void Bake(CommandBuffer cmd, LampBakeGrid.Box box)
        {
            if (box.Points <= 0) return;
            Bake(cmd, box, 0, m_Map);
            if (m_DoorMap != null) Bake(cmd, box, 1, m_DoorMap);
        }

        void Bake(CommandBuffer cmd, LampBakeGrid.Box box, int mode, RenderTexture into)
        {
            var min = m_Grid.SlabMin(box.Storey);
            m_Shader.SetAccelerationStructure(cmd, "_AccelStruct", m_Accel);
            m_Shader.SetIntParam(cmd, SamplesId, Rays);
            m_Shader.SetIntParam(cmd, FrameId, m_Frame++);
            m_Shader.SetIntParam(cmd, PlanNXId, m_Plan.NX);
            m_Shader.SetIntParam(cmd, PlanNZId, m_Plan.NZ);
            m_Shader.SetFloatParam(cmd, PlanCellId, HousePlan.Res);
            m_Shader.SetIntParam(cmd, BoxXId, box.Min.x);
            m_Shader.SetIntParam(cmd, BoxLayerId, box.Min.y);
            m_Shader.SetIntParam(cmd, BoxZId, box.Min.z);
            m_Shader.SetIntParam(cmd, BoxSizeZId, box.Size.z);
            m_Shader.SetIntParam(cmd, CellBaseId, box.Storey * m_Plan.NX * m_Plan.NZ);
            m_Shader.SetIntParam(cmd, SlabYId, box.Storey * m_Grid.Layers);
            m_Shader.SetVectorParam(cmd, GridMinId, new Vector4(min.x, min.y, min.z, m_Grid.Cell));
            m_Shader.SetBufferParam(cmd, FixturesId, m_Fixtures);
            m_Shader.SetBufferParam(cmd, CellsId, m_Cells);
            m_Shader.SetIntParam(cmd, ModeId, mode);
            m_Shader.SetFloatParam(cmd, DoorMostId, LampBakeDoors.Most);
            m_Shader.SetBufferParam(cmd, SidesId, m_Sides);
            m_Shader.SetBufferParam(cmd, CellSidesId, m_CellSides);
            m_Shader.SetTextureParam(cmd, OutId, into);
            // (laid flat: a thread's y counts the box's points along z, layer after layer)
            m_Shader.Dispatch(cmd, m_Scratch, (uint)box.Size.x, (uint)(box.Size.z * box.Size.y), 1);
        }

        /// <summary>Gives the points of a box that have no value their neighbours' (twice over), and the rest of them a full share.</summary>
        public void Fill(LampBakeGrid.Box box)
        {
            using var cmd = new CommandBuffer { name = "LampBake fill" };
            Fill(cmd, box);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        void Fill(CommandBuffer cmd, LampBakeGrid.Box box)
        {
            if (box.Points <= 0) return;
            if (m_Fill < 0) m_Fill = m_Kit.Fill.FindKernel("Fill");
            int slab = box.Storey * m_Grid.Layers;
            FillPass(cmd, m_Map, slab, m_Slab, 0, m_Grid.Wider(box), false, false);
            FillPass(cmd, m_Slab, 0, m_Map, slab, box, true, false);
            if (m_DoorMap == null) return;
            FillPass(cmd, m_DoorMap, slab, m_Slab, 0, m_Grid.Wider(box), false, true);
            FillPass(cmd, m_Slab, 0, m_DoorMap, slab, box, true, true);
        }

        void FillPass(CommandBuffer cmd, RenderTexture from, int fromY, RenderTexture to, int toY, LampBakeGrid.Box box, bool last, bool ids)
        {
            var fill = m_Kit.Fill;
            cmd.SetComputeIntParam(fill, IdsId, ids ? 1 : 0);
            cmd.SetComputeTextureParam(fill, m_Fill, FromId, from);
            cmd.SetComputeTextureParam(fill, m_Fill, ToId, to);
            cmd.SetComputeIntParam(fill, FromYId, fromY);
            cmd.SetComputeIntParam(fill, ToYId, toY);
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

        public void Dispose()
        {
            m_Scratch?.Dispose();
            m_Fixtures?.Dispose();
            m_Cells?.Dispose();
            m_Sides?.Dispose();
            m_CellSides?.Dispose();
            m_Scratch = m_Fixtures = m_Cells = m_Sides = m_CellSides = null;
            m_Accel?.Dispose();
            m_Context?.Dispose();
            m_Accel = null;
            m_Context = null;
            Drop(ref m_Map);
            Drop(ref m_Slab);
            Drop(ref m_DoorMap);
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
