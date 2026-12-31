using System.Buffers;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// A mesh worked out on a worker thread (the house's merged furniture and finishes, the town): its vertices as the card
    /// reads them and its triangles in plain arrays, so the main thread only copies them into the <see cref="Mesh"/>
    /// (<see cref="ToMesh"/>). The same mesh as lists set one by one make — position, normal, tangent, texture coordinates, in
    /// this order in one stream — without their repacking and checking of every index.
    /// </summary>
    public sealed class MeshFill
    {
        const MeshUpdateFlags Unchecked = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        /// <summary>More vertices than this need 32-bit indices.</summary>
        const int Short = 65000;

        /// <summary>The arrays of a run of meshes, used again mesh after mesh (a house's are ~1 GB in all: garbage would stop the game).</summary>
        public sealed class Arrays
        {
            internal readonly ArrayPool<float> Vertices = ArrayPool<float>.Create(1 << 26, 16);
            internal readonly ArrayPool<ushort> Short = ArrayPool<ushort>.Create(1 << 24, 16);
            internal readonly ArrayPool<int> Long = ArrayPool<int>.Create(1 << 24, 16);
        }

        Arrays m_From;
        float[] m_Vertices;
        ushort[] m_Short;
        int[] m_Long;
        VertexAttributeDescriptor[] m_Layout;
        SubMeshDescriptor[] m_Parts;
        Bounds m_Bounds;

        int m_Floats, m_Indices; // (of the arrays: a borrowed one is longer)

        public int VertexCount { get; private set; }

        /// <summary>
        /// Packs the lists (any thread; they may be used again after it). <paramref name="normals"/>, <paramref name="tangents"/> and the texture
        /// coordinates may be null: the mesh goes without them (<paramref name="uv1"/> and <paramref name="uv3"/>: its second and fourth
        /// sets). <paramref name="from"/>: arrays to borrow (one worker at a time).
        /// </summary>
        public static MeshFill Of(List<Vector3> vertices, List<Vector3> normals, List<Vector4> tangents, List<Vector2> uv, List<Vector2> uv1, List<Vector2> uv3,
            IReadOnlyList<List<int>> triangles, Arrays from = null)
        {
            int count = vertices.Count, stride = 0;
            var layout = new List<VertexAttributeDescriptor>();
            void Has(VertexAttribute what, int size)
            {
                layout.Add(new VertexAttributeDescriptor(what, VertexAttributeFormat.Float32, size));
                stride += size;
            }
            Has(VertexAttribute.Position, 3);
            if (normals != null) Has(VertexAttribute.Normal, 3);
            if (tangents != null) Has(VertexAttribute.Tangent, 4);
            if (uv != null) Has(VertexAttribute.TexCoord0, 2);
            if (uv1 != null) Has(VertexAttribute.TexCoord1, 2);
            if (uv3 != null) Has(VertexAttribute.TexCoord3, 2);
            var data = from != null ? from.Vertices.Rent(count * stride) : new float[count * stride];
            for (int i = 0, k = 0; i < count; i++)
            {
                var v = vertices[i];
                data[k++] = v.x; data[k++] = v.y; data[k++] = v.z;
                if (normals != null)
                {
                    var n = normals[i];
                    data[k++] = n.x; data[k++] = n.y; data[k++] = n.z;
                }
                if (tangents != null)
                {
                    var t = tangents[i];
                    data[k++] = t.x; data[k++] = t.y; data[k++] = t.z; data[k++] = t.w;
                }
                if (uv != null) { data[k++] = uv[i].x; data[k++] = uv[i].y; }
                if (uv1 != null) { data[k++] = uv1[i].x; data[k++] = uv1[i].y; }
                if (uv3 != null) { data[k++] = uv3[i].x; data[k++] = uv3[i].y; }
            }
            int total = 0;
            foreach (var t in triangles) total += t.Count;
            bool wide = count > Short;
            var shorts = wide ? null : from != null ? from.Short.Rent(total) : new ushort[total];
            var longs = !wide ? null : from != null ? from.Long.Rent(total) : new int[total];
            var parts = new SubMeshDescriptor[triangles.Count];
            int at = 0;
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            for (int s = 0; s < parts.Length; s++)
            {
                int start = at, first = int.MaxValue, last = 0;
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                foreach (int i in triangles[s])
                {
                    if (wide) longs[at++] = i; else shorts[at++] = (ushort)i;
                    if (i < first) first = i;
                    if (i > last) last = i;
                    min = Vector3.Min(min, vertices[i]);
                    max = Vector3.Max(max, vertices[i]);
                }
                bool none = at == start;
                low = Vector3.Min(low, min);
                high = Vector3.Max(high, max);
                parts[s] = new SubMeshDescriptor(start, at - start)
                {
                    firstVertex = none ? 0 : first, vertexCount = none ? 0 : last - first + 1, bounds = none ? default : Box(min, max),
                };
            }
            return new MeshFill
            {
                VertexCount = count, m_From = from, m_Floats = count * stride, m_Indices = total, m_Vertices = data, m_Short = shorts, m_Long = longs, m_Layout = layout.ToArray(), m_Parts = parts, m_Bounds = at > 0 ? Box(low, high) : default,
            };
        }

        static Bounds Box(Vector3 low, Vector3 high) => new((low + high) / 2f, high - low);

        /// <summary>The mesh itself (the main thread: it is copied in as it is), once: its arrays go back to where they came from.</summary>
        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertexBufferParams(VertexCount, m_Layout);
            mesh.SetVertexBufferData(m_Vertices, 0, 0, m_Floats, 0, Unchecked);
            mesh.SetIndexBufferParams(m_Indices, m_Short != null ? IndexFormat.UInt16 : IndexFormat.UInt32);
            if (m_Short != null) mesh.SetIndexBufferData(m_Short, 0, 0, m_Indices, Unchecked);
            else mesh.SetIndexBufferData(m_Long, 0, 0, m_Indices, Unchecked);
            mesh.subMeshCount = m_Parts.Length;
            for (int s = 0; s < m_Parts.Length; s++) mesh.SetSubMesh(s, m_Parts[s], Unchecked);
            mesh.bounds = m_Bounds;
            if (m_From != null)
            {
                m_From.Vertices.Return(m_Vertices);
                if (m_Short != null) m_From.Short.Return(m_Short);
                if (m_Long != null) m_From.Long.Return(m_Long);
            }
            m_Vertices = null;
            m_Short = null;
            m_Long = null;
            return mesh;
        }
    }
}
