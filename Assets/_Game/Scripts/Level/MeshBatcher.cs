using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>How a merged renderer draws: parts are merged only with parts that draw the same way.</summary>
    public struct BatchLook : System.IEquatable<BatchLook>
    {
        public int Layer { get; private set; }
        internal ShadowCastingMode Shadows;
        public bool ReceiveShadows { get; init; }
        public uint RenderingLayers { get; private set; }

        public static BatchLook Of(Renderer r) => new()
        {
            Layer = r.gameObject.layer, Shadows = r.shadowCastingMode, ReceiveShadows = r.receiveShadows, RenderingLayers = r.renderingLayerMask & ~XrayPasses.AnyMask, // (nor a mark put on it just now)
        };

        public bool Equals(BatchLook o) => Layer == o.Layer && Shadows == o.Shadows && ReceiveShadows == o.ReceiveShadows && RenderingLayers == o.RenderingLayers;
        public override bool Equals(object obj) => obj is BatchLook o && Equals(o);
        public override int GetHashCode() => (Layer * 397 ^ (int)Shadows * 31 ^ (ReceiveShadows ? 17 : 0)) ^ (int)RenderingLayers;
    }

    /// <summary>One merged mesh: a submesh per material, drawn the way <see cref="Look"/> says.</summary>
    public struct BakedBatch
    {
        /// <summary>Its vertices name the models' own baked maps (<see cref="ShapeMaps"/>): the renderer must say so to the shader.</summary>
        public bool Shaped { get; init; }
        internal Mesh Mesh;
        public Material[] Materials { get; init; }
        public BatchLook Look { get; init; }
        public Vector3Int Chunk { get; init; }
    }

    /// <summary>
    /// Merges the static geometry of the house (style architecture, furniture) into a few big meshes: one per room cell
    /// and floor (so frustum culling still drops what is out of view) with one submesh per material. Thousands of small
    /// renderers cost far more CPU than their triangles; merged, a room is a handful of draws. Every part is baked exactly
    /// as Unity draws it — vertices, normals and tangents through the part's matrix (inverse transpose for normals,
    /// winding and bitangent sign flipped under a mirroring scale), texture tiling folded into the UVs — so the picture
    /// does not change. Only what draws the same way is merged: <see cref="BatchLook"/> (layer, shadows) and the material.
    /// </summary>
    public sealed class MeshBatcher
    {
        struct Part
        {
            public Mesh Mesh { get; init; }
            public int SubMesh { get; init; }
            public Matrix4x4 Matrix { get; init; }
            public bool Tiled { get; init; }
            public Vector4 Tiling { get; init; }
            public bool Projected { get; init; }
            public WallProjection Projection { get; init; }
            public Matrix4x4 World { get; init; }
            /// <summary>The slice of the model's own baked maps (<see cref="ShapeMaps"/>), −1: none; and the UV set of the mesh they lie over.</summary>
            public int Slice { get; init; }
            public int ShapeChannel { get; init; }
            /// <summary>The piece's own shade, −1…1 (<see cref="PieceHue"/>; 0 none: the house's shell and finishes, whose pieces must meet without a seam).</summary>
            public float Hue { get; init; }
        }

        sealed class Source
        {
            internal Vector3[] Vertices, Normals;
            internal Vector4[] Tangents;
            internal Vector2[] Uv, Uv2, Uv3;
            public int[][] Indices { get; init; }
            /// <summary>Per submesh: the vertices its triangles use (first, count).</summary>
            public (int first, int count)[] Ranges { get; init; }
        }

        readonly Matrix4x4 m_ToRoot;
        readonly Dictionary<(Vector3Int chunk, BatchLook look), Dictionary<Material, List<Part>>> m_Groups = new();
        readonly List<(Vector3Int chunk, BatchLook look)> m_Order = new();
        readonly Dictionary<Mesh, Source> m_Sources = new();
        static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");

        /// <param name="toRoot">World → space of the object the merged meshes will hang under.</param>
        public MeshBatcher(Matrix4x4 toRoot) => m_ToRoot = toRoot;

        /// <summary>Parts added so far.</summary>
        public int Parts { get; private set; }

        /// <summary>The room cell and floor a point belongs to (merged meshes are cut along these).</summary>
        public static Vector3Int ChunkOf(Vector3 world) =>
            new(Mathf.FloorToInt(world.x / LevelMetrics.Cell), LevelLayout.FloorOf(world.y), Mathf.FloorToInt(world.z / LevelMetrics.Cell));

        /// <summary>A mesh can be merged: readable from script and made of triangles.</summary>
        public static bool CanMerge(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable) return false;
            for (int i = 0; i < mesh.subMeshCount; i++)
                if (mesh.GetTopology(i) != MeshTopology.Triangles) return false;
            return true;
        }

        /// <summary>
        /// The renderer draws itself: it was kept apart (<see cref="KeepApart"/>: a door or drawer that moves, a lamp whose
        /// glow changes), or it has a property block of its own (a shade that glows by its bulb). The blocks on its
        /// materials are another matter — there a model's own baked maps are named (<see cref="ShapeMaps"/>), and the
        /// merged mesh carries those in its vertices.
        /// </summary>
        public static bool DrawsItself(Renderer r)
        {
            if (s_Apart.Contains(r)) return true;
            if (!r.HasPropertyBlock()) return false;
            r.GetPropertyBlock(s_Probe);
            return !s_Probe.isEmpty;
        }

        static readonly MaterialPropertyBlock s_Probe = new();

        /// <summary>
        /// The renderers that are never merged into a room's mesh. A property block used to say so (2026-12-02: but a block
        /// takes the renderer out of the SRP Batcher — 102 furniture doors and drawers, a slow draw each, set up on its own).
        /// </summary>
        static readonly System.Collections.Generic.HashSet<Renderer> s_Apart = new();

        /// <summary>This renderer is never merged: it moves, or changes how it looks, on its own.</summary>
        public static void KeepApart(Renderer r)
        {
            if (r != null) s_Apart.Add(r);
        }

        /// <summary>Forgets the renderers that are gone (a house was taken down).</summary>
        public static void PruneApart() => s_Apart.RemoveWhere(r => r == null);

        /// <summary>A renderer as it is drawn now can be merged (its mesh can, no material is see-through, nothing animates it).</summary>
        public static bool CanMerge(MeshRenderer r, out Mesh mesh)
        {
            mesh = null;
            if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || r.isPartOfStaticBatch || DrawsItself(r)) return false;
            if (!r.TryGetComponent<MeshFilter>(out var mf) || !CanMerge(mf.sharedMesh)) return false;
            foreach (var m in r.sharedMaterials)
                if (m == null || m.renderQueue >= (int)RenderQueue.Transparent) return false;
            mesh = mf.sharedMesh;
            return true;
        }

        /// <summary>Adds one submesh of <paramref name="mesh"/> placed by <paramref name="world"/>.</summary>
        /// <param name="tiling">Texture tiling of this part (as a _BaseMap_ST); folded into the UVs against the material's own.</param>
        /// <param name="projection">UVs from the world like the wall finish (instead of the mesh's own).</param>
        public void Add(Vector3Int chunk, BatchLook look, Material material, Mesh mesh, int subMesh, Matrix4x4 world, Vector4? tiling = null,
            WallProjection? projection = null, int slice = -1, int shapeChannel = 1, float hue = 0f)
        {
            if (material == null || mesh == null || Mathf.Abs(world.determinant) < 1e-12f) return;
            var key = (chunk, look);
            if (!m_Groups.TryGetValue(key, out var byMaterial))
            {
                m_Groups[key] = byMaterial = new Dictionary<Material, List<Part>>();
                m_Order.Add(key);
            }
            if (!byMaterial.TryGetValue(material, out var parts)) byMaterial[material] = parts = new List<Part>();
            parts.Add(new Part
            {
                Mesh = mesh, SubMesh = Mathf.Clamp(subMesh, 0, mesh.subMeshCount - 1), Matrix = m_ToRoot * world,
                Tiled = tiling.HasValue, Tiling = tiling ?? default,
                Projected = projection.HasValue, Projection = projection ?? default, World = world, Slice = slice, ShapeChannel = shapeChannel, Hue = hue,
            });
            Parts++;
        }

        /// <summary>Adds a renderer the way it draws now (every material on its submesh); see <see cref="CanMerge(MeshRenderer, out Mesh)"/>.</summary>
        public void Add(MeshRenderer r, Mesh mesh) => Add(r, mesh, ChunkOf(r.bounds.center));

        /// <summary>The same into a group the caller names (<paramref name="chunk"/> is only its key).</summary>
        public void Add(MeshRenderer r, Mesh mesh, Vector3Int chunk, float hue = 0f)
        {
            var mats = r.sharedMaterials;
            var look = BatchLook.Of(r);
            var m = r.transform.localToWorldMatrix;
            int slice = ShapeMaps.SliceOf(r), channel = ShapeMaps.ChannelOf(r);
            for (int i = 0; i < mats.Length; i++) Add(chunk, look, mats[i], mesh, i, m, null, null, slice, channel, hue);
        }

        /// <summary>The merged meshes (the caller owns them and destroys them with the level).</summary>
        public List<BakedBatch> Bake()
        {
            var result = new List<BakedBatch>();
            foreach (var _ in BakeSteps(result, false)) { }
            return result;
        }

        /// <summary>
        /// <see cref="Bake"/> a group at a time into <paramref name="result"/>, yielding whenever the frame's budget is spent
        /// (<see cref="FrameBudget"/>, <paramref name="stepped"/>): a whole house's furniture in one call was a frame of
        /// 0.3–0.6 s on the drive (2026-12-21 play log). The same meshes as in one go.
        /// </summary>
        public IEnumerable<bool> BakeSteps(List<BakedBatch> result, bool stepped = true)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var uv2 = new List<Vector2>();   // the models' own maps: where each vertex lies on its model's pictures…
            var shape = new List<Vector2>(); // …and which pictures (x: slice + 1, 0 none; y: ±2, −2 where the part is mirrored)
            foreach (var key in m_Order)
            {
                if (stepped && FrameBudget.Over) yield return true;
                vertices.Clear(); normals.Clear(); tangents.Clear(); uv.Clear(); uv2.Clear(); shape.Clear();
                bool shaped = false, varied = false;
                var subMeshes = new List<List<int>>();
                var materials = new List<Material>();
                foreach (var (material, parts) in m_Groups[key])
                {
                    var indices = new List<int>();
                    var materialTiling = material.HasProperty(BaseMapSt) ? material.GetVector(BaseMapSt) : new Vector4(1, 1, 0, 0);
                    foreach (var p in parts)
                    {
                        Append(p, materialTiling, vertices, normals, tangents, uv, indices);
                        shaped |= AppendShape(p, uv2, shape);
                        varied |= p.Hue != 0f;
                    }
                    if (indices.Count == 0) continue;
                    subMeshes.Add(indices);
                    materials.Add(material);
                }
                if (subMeshes.Count == 0) continue;
                var mesh = new Mesh
                {
                    name = $"Batch {key.chunk}",
                    indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTangents(tangents);
                mesh.SetUVs(0, uv);
                if (shaped || varied)
                {
                    mesh.SetUVs(1, uv2);
                    mesh.SetUVs(3, shape);
                }
                mesh.subMeshCount = subMeshes.Count;
                for (int i = 0; i < subMeshes.Count; i++) mesh.SetTriangles(subMeshes[i], i, false);
                mesh.RecalculateBounds();
                mesh.RecalculateUVDistributionMetrics(); // (mipmap streaming picks a texture's level by it: a mesh made here has none)
                result.Add(new BakedBatch { Mesh = mesh, Materials = materials.ToArray(), Look = key.look, Chunk = key.chunk, Shaped = shaped || varied });
            }
            m_Sources.Clear();
        }

        /// <summary>
        /// A material that casts like a solid: not cut out by its texture (leaves, grilles cast the shape of their holes —
        /// those keep casting themselves).
        /// </summary>
        public static bool CastsSolid(Material m) =>
            m != null && !m.IsKeywordEnabled("_ALPHATEST_ON") && !(m.HasProperty(AlphaClipId) && m.GetFloat(AlphaClipId) > 0.5f);

        static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");

        /// <summary>
        /// The shadows of merged meshes as one mesh a group (shadow proxies, 2026-12-01): a merged mesh is still one draw
        /// per material in each lamp's shadow views — hundreds a view, the frame's longest CPU work — while a shadow needs
        /// only the shape. Every submesh of the group that casts and casts solid (<see cref="CastsSolid"/>) goes into one mesh
        /// of positions and normals (the normals for the shadow's bias), one submesh — two a group at most: what casts by
        /// its front faces and what casts by both (walls of a single quad, TwoSided: drawn with a material that culls nothing). <paramref name="absorbed"/>[i]: every casting submesh of batch i went in — it need cast no more. Call
        /// before <see cref="Spawn"/> (the batches must still be readable).
        /// </summary>
        public static List<(Vector3Int chunk, Mesh mesh, bool twoSided)> BakeShadows(IReadOnlyList<BakedBatch> baked, bool[] absorbed)
        {
            var result = new List<(Vector3Int, Mesh, bool)>();
            foreach (var _ in BakeShadowsSteps(baked, absorbed, result, false)) { }
            return result;
        }

        /// <summary><see cref="BakeShadows"/> a group at a time into <paramref name="result"/>, yielding whenever the frame's budget is spent.</summary>
        public static IEnumerable<bool> BakeShadowsSteps(IReadOnlyList<BakedBatch> baked, bool[] absorbed, List<(Vector3Int chunk, Mesh mesh, bool twoSided)> result, bool stepped = true)
        {
            var order = new List<(Vector3Int, bool)>();
            var groups = new Dictionary<(Vector3Int, bool), List<int>>();
            for (int i = 0; i < baked.Count; i++)
            {
                absorbed[i] = false;
                if (baked[i].Mesh == null || baked[i].Look.Shadows == ShadowCastingMode.Off || !baked[i].Mesh.isReadable) continue;
                var key = (baked[i].Chunk, baked[i].Look.Shadows == ShadowCastingMode.TwoSided);
                if (!groups.TryGetValue(key, out var list)) { groups[key] = list = new List<int>(); order.Add(key); }
                list.Add(i);
            }
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            var src = new List<Vector3>();
            var srcNormals = new List<Vector3>();
            var tris = new List<int>();
            foreach (var key in order)
            {
                if (stepped && FrameBudget.Over) yield return true;
                var (chunk, twoSided) = key;
                vertices.Clear(); normals.Clear(); indices.Clear();
                foreach (int i in groups[key])
                {
                    var b = baked[i];
                    b.Mesh.GetVertices(src);
                    b.Mesh.GetNormals(srcNormals);
                    bool all = true;
                    int start = vertices.Count;
                    bool used = false;
                    for (int s = 0; s < b.Mesh.subMeshCount; s++)
                    {
                        var mat = s < b.Materials.Length ? b.Materials[s] : null;
                        if (!CastsSolid(mat)) { all = false; continue; }
                        b.Mesh.GetTriangles(tris, s);
                        foreach (int t in tris) indices.Add(start + t);
                        used = true;
                    }
                    if (used)
                    {
                        vertices.AddRange(src);
                        if (srcNormals.Count == src.Count) normals.AddRange(srcNormals);
                        else for (int k = 0; k < src.Count; k++) normals.Add(Vector3.up);
                    }
                    absorbed[i] = all;
                }
                if (indices.Count == 0) continue;
                var mesh = new Mesh { name = $"Shadow {chunk}{(twoSided ? " both faces" : "")}", indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(indices, 0, true);
                result.Add((chunk, mesh, twoSided));
            }
        }

        /// <summary>
        /// Puts the shadow meshes (<see cref="BakeShadows"/>) in the house: drawn only into shadow maps (<paramref name="caster"/>,
        /// a plain solid material; <paramref name="casterTwoSided"/> the same culling nothing, for what casts by both faces), and the merged meshes they stand for stop casting (<paramref name="absorbed"/>; one that
        /// only cast shadows goes off). Call after <see cref="Spawn"/>; <paramref name="spawned"/> are its objects, in order.
        /// </summary>
        public static void SpawnShadows(List<(Vector3Int chunk, Mesh mesh, bool twoSided)> shadows, IReadOnlyList<BakedBatch> baked, bool[] absorbed, IReadOnlyList<GameObject> spawned,
            GameObject holder, Material caster, Material casterTwoSided, Transform parent, string name, List<GameObject> objects, List<(Vector3Int chunk, MeshRenderer renderer)> made = null)
        {
            if (caster == null || casterTwoSided == null || shadows.Count == 0) return;
            for (int i = 0; i < baked.Count && i < spawned.Count; i++)
            {
                if (!absorbed[i] || spawned[i] == null || !spawned[i].TryGetComponent<MeshRenderer>(out var r)) continue;
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) r.enabled = false;
                else r.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var (chunk, mesh, twoSided) in shadows)
            {
                if (RawBuffers) AskRaw(mesh);
                mesh.UploadMeshData(!KeepReadable);
                var go = Object.Instantiate(holder, parent);
                go.name = $"{name}Shadow_{chunk.y}_{chunk.x}_{chunk.z}";
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = twoSided ? casterTwoSided : caster;
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                r.receiveShadows = false;
                if (ShadowCache.Enabled)
                {
                    go.layer = ShadowCache.Layer; // (the room lamps leave it to the cache: ShadowCache)
                    ShadowCache.Add(r);
                }
                objects.Add(go);
                made?.Add((chunk, r));
            }
        }

        /// <summary>The merged meshes keep their copy in system memory (development: the scenario "roomexport" reads them back).</summary>
        public static bool KeepReadable;

        /// <summary>
        /// The merged meshes' buffers can be read by compute shaders (development: the scenario "rtproof" puts them into
        /// the software ray tracer's structure, which copies the positions on the GPU; so does the house's bake of its lamp
        /// shadows, <see cref="LampBake"/>, when it is wanted).
        /// </summary>
        public static bool RawBuffers { get => s_RawBuffers || LampBake.Wanted; set => s_RawBuffers = value; }
        static bool s_RawBuffers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { KeepReadable = default; s_RawBuffers = default; }

        /// <summary>Asked before the mesh's first upload: its buffers are made once, with this use among theirs.</summary>
        static void AskRaw(Mesh mesh)
        {
            mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
            mesh.indexBufferTarget |= GraphicsBuffer.Target.Raw;
        }

        /// <summary>Puts the merged meshes on screen: one <paramref name="holder"/> (MeshFilter + MeshRenderer) each, under <paramref name="parent"/>.</summary>
        public static void Spawn(List<BakedBatch> batches, GameObject holder, Transform parent, string name, List<GameObject> objects)
        {
            foreach (var b in batches)
            {
                if (RawBuffers) AskRaw(b.Mesh);
                b.Mesh.UploadMeshData(!KeepReadable); // the CPU copy is not needed any more
                var go = Object.Instantiate(holder, parent);
                go.name = $"{name}_{b.Chunk.y}_{b.Chunk.x}_{b.Chunk.z}";
                go.layer = b.Look.Layer;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                go.GetComponent<MeshFilter>().sharedMesh = b.Mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterials = b.Materials;
                if (b.Shaped) ShapeMaps.MarkMerged(r);
                r.shadowCastingMode = b.Look.Shadows;
                r.receiveShadows = b.Look.ReceiveShadows;
                r.renderingLayerMask = b.Look.RenderingLayers;
                objects.Add(go);
            }
        }

        void Append(Part p, Vector4 materialTiling, List<Vector3> vertices, List<Vector3> normals, List<Vector4> tangents, List<Vector2> uv, List<int> indices)
        {
            var s = SourceOf(p.Mesh);
            var (first, count) = s.Ranges[p.SubMesh];
            var m = p.Matrix;
            var n = m.inverse.transpose;
            bool mirrored = m.determinant < 0f;
            // (a picture laid from right to left runs against the mesh's tangent: its relief would be lit from the wrong side)
            bool turned = p.Tiled && p.Tiling.x < 0f;
            int start = vertices.Count - first;
            // UVs: the shader scales them by the material's tiling; the part's own tiling (a property block before) goes in first.
            float sx = Mathf.Abs(materialTiling.x) > 1e-6f ? materialTiling.x : 1f, sy = Mathf.Abs(materialTiling.y) > 1e-6f ? materialTiling.y : 1f;
            for (int i = first; i < first + count; i++)
            {
                vertices.Add(m.MultiplyPoint3x4(s.Vertices[i]));
                normals.Add(s.Normals != null ? n.MultiplyVector(s.Normals[i]).normalized : Vector3.up);
                if (s.Tangents != null)
                {
                    var t = s.Tangents[i];
                    var dir = m.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                    if (turned) dir = -dir;
                    tangents.Add(new Vector4(dir.x, dir.y, dir.z, mirrored != turned ? -t.w : t.w));
                }
                else tangents.Add(new Vector4(1f, 0f, 0f, 1f));
                var c = s.Uv != null ? s.Uv[i] : Vector2.zero;
                if (p.Projected)
                {
                    var w = p.World.MultiplyPoint3x4(s.Vertices[i]);
                    var wn = s.Normals != null ? p.World.inverse.transpose.MultiplyVector(s.Normals[i]) : p.Projection.Normal;
                    var want = Project(p.Projection, w, wn);
                    c = new Vector2((want.x - materialTiling.z) / sx, (want.y - materialTiling.w) / sy);
                }
                else if (p.Tiled)
                    c = new Vector2((c.x * p.Tiling.x + p.Tiling.z - materialTiling.z) / sx, (c.y * p.Tiling.y + p.Tiling.w - materialTiling.w) / sy);
                uv.Add(c);
            }
            var src = s.Indices[p.SubMesh];
            for (int i = 0; i + 2 < src.Length; i += 3)
            {
                indices.Add(start + src[i]);
                if (mirrored) { indices.Add(start + src[i + 2]); indices.Add(start + src[i + 1]); }
                else { indices.Add(start + src[i + 1]); indices.Add(start + src[i + 2]); }
            }
        }

        /// <summary>The part's second UV set and its maps' slice, vertex for vertex with <see cref="Append"/>; false: it has no maps of its own.</summary>
        /// <summary>What a merged vertex that names its model's maps carries beside the slice (negative: the part is mirrored); the shader knows it.</summary>
        public const float ShapeSign = 2f;

        bool AppendShape(Part p, List<Vector2> uv2, List<Vector2> shape)
        {
            var s = SourceOf(p.Mesh);
            var (first, count) = s.Ranges[p.SubMesh];
            var own = p.ShapeChannel == 2 ? s.Uv3 : s.Uv2;        // (the set the model's maps were baked over)
            bool has = p.Slice >= 0 && own != null;
            // (the sign is two, not one: a stream a mesh does not have may read as ones — that must not name the first model)
            // (x: the part's slot in the maps' arrays + 1 — ShapeLibrary.SlotFor; slots are never renumbered while it stands)
            var id = has ? new Vector2(ShapeLibrary.SlotFor(p.Slice) + 1, p.Matrix.determinant < 0f ? -ShapeSign : ShapeSign) : Vector2.zero;
            id.y = PieceHue.Encode(id.y, p.Hue); // (the piece's shade rides in the sign's fraction: Stealth/Surface reads it back)
            for (int i = first; i < first + count; i++)
            {
                uv2.Add(has ? own[i] : Vector2.zero);
                shape.Add(id);
            }
            return has;
        }

        /// <summary>The texture coordinate of a world point (with its normal) under a wall projection (before the material's tiling).</summary>
        public static Vector2 Project(WallProjection p, Vector3 world, Vector3 normal)
        {
            float tile = Mathf.Max(0.05f, p.Tile);
            float u = Vector3.Dot(world, p.Right), v = world.y - p.FloorY, d = Vector3.Dot(world, p.Across);
            float face = Mathf.Abs(Vector3.Dot(normal, p.Normal)), up = Mathf.Abs(normal.y), side = Mathf.Abs(Vector3.Dot(normal, p.Right));
            if (face >= up && face >= side) return new Vector2(u, v) / tile; // on the wall: exactly as the finish quads
            return up >= side ? new Vector2(u, d) / tile : new Vector2(d, v) / tile;
        }

        /// <summary>A part copies the vertices its submesh uses (the descriptor's range) and its triangles.</summary>
        Source SourceOf(Mesh mesh)
        {
            if (m_Sources.TryGetValue(mesh, out var s)) return s;
            s = new Source { Vertices = mesh.vertices, Indices = new int[mesh.subMeshCount][], Ranges = new (int, int)[mesh.subMeshCount] };
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var uv = mesh.uv;
            s.Normals = normals.Length == s.Vertices.Length ? normals : null;
            s.Tangents = tangents.Length == s.Vertices.Length ? tangents : null;
            s.Uv = uv.Length == s.Vertices.Length ? uv : null;
            var second = mesh.uv2;
            s.Uv2 = second.Length == s.Vertices.Length ? second : null;
            var third = mesh.uv3;
            s.Uv3 = third.Length == s.Vertices.Length ? third : null;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                s.Indices[i] = mesh.GetIndices(i); // with the base vertex applied: indices into the whole buffer
                int lo = int.MaxValue, hi = -1;
                foreach (int k in s.Indices[i]) { if (k < lo) lo = k; if (k > hi) hi = k; }
                s.Ranges[i] = hi < 0 ? (0, 0) : (lo, hi - lo + 1);
            }
            m_Sources[mesh] = s;
            return s;
        }
    }
}
