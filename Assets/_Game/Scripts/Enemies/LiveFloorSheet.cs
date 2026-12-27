using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>The glow of a floor of sensors: one mesh over the room (<see cref="LiveFloorMesh"/>), drawn by Stealth/LiveFloor.</summary>
    public class LiveFloorSheet : MonoBehaviour
    {
        [SerializeField] internal MeshFilter Filter;
        [SerializeField] internal MeshRenderer Shown;

        static readonly int s_Glow = Shader.PropertyToID("_Glow"), s_Armed = Shader.PropertyToID("_Armed"),
            s_Alarm = Shader.PropertyToID("_Alarm"), s_Clock = Shader.PropertyToID("_Clock");

        Mesh m_Mesh;
        MaterialPropertyBlock m_Block;

        internal void Lay(LiveFloorMesh made)
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // (its places are the world's)
            if (m_Mesh == null) m_Mesh = new Mesh { name = "LiveFloor", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m_Mesh.Clear();
            m_Mesh.SetVertices(made.Places);
            m_Mesh.SetUVs(0, made.Edge);
            m_Mesh.SetTriangles(made.Triangles, 0);
            Filter.sharedMesh = m_Mesh;
        }

        /// <summary><paramref name="glow"/>: how brightly it shines now; <paramref name="armed"/>: 0 hacked, all dark.</summary>
        internal void Show(float glow, float armed, bool alarm, double clock)
        {
            Shown.enabled = armed > 0f;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(s_Glow, glow);
            m_Block.SetFloat(s_Armed, armed);
            m_Block.SetFloat(s_Alarm, alarm ? 1f : 0f);
            m_Block.SetFloat(s_Clock, (float)(clock % 1000.0));
            Shown.SetPropertyBlock(m_Block);
        }

        void OnDestroy()
        {
            if (m_Mesh == null) return;
            if (Application.isPlaying) Destroy(m_Mesh);
            else DestroyImmediate(m_Mesh);
        }
    }
}
