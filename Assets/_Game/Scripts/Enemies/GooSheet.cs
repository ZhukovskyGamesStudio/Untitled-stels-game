using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The house's goo on this peer: one liquid (<see cref="GooFlow"/>) that every polluter pours into, and the one mesh it is
    /// drawn with (Stealth/Goo). Every peer lets it run by itself — by the same rule, over the same house, from the same
    /// pulses. It is there only while there is goo.
    /// </summary>
    public class GooSheet : MonoBehaviour
    {
        [SerializeField] internal MeshFilter Filter;
        [SerializeField] internal MeshRenderer Shown;

        /// <summary>One house's goo.</summary>
        internal sealed class HouseGoo
        {
            public readonly GooFlow Flow;
            public GooSheet Sheet;
            public HouseGoo(LevelLayout house) => Flow = new GooFlow(new GooGround(house));
        }

        static readonly Scoped<HouseGoo> s_Goo = new(Scope.House, () => new HouseGoo(ActiveLevel.Layout));
        static readonly System.Func<int, bool> s_Open = door => AutoDoor.ByIndex(door) is not { } d || !d.Shut;
        static readonly int s_Between = Shader.PropertyToID("_Between"), s_Clock = Shader.PropertyToID("_Clock");

        /// <summary>This house's goo (a test and a tool look at it).</summary>
        internal static HouseGoo Now => s_Goo.Value;

        readonly GooMesh m_Made = new();
        MaterialPropertyBlock m_Block;
        Mesh m_Mesh;
        HouseGoo m_Goo;
        float m_Since, m_Clock;
        int m_Drawn = -1;

        /// <summary>Someone whose feet are here stands in it.</summary>
        public static bool At(Vector3 feet) => s_Goo.Value.Flow.At(feet);

        /// <summary>Every peer: goo comes down at <paramref name="at"/> out of a robot whose feet are at <paramref name="feet"/> (<see cref="GooFlow.Pour"/>).</summary>
        internal static void Pour(GooSheet prefab, Vector3 feet, Vector3 at, float volume, float lasts)
        {
            var goo = s_Goo.Value;
            goo.Flow.Pour(feet, at, volume, lasts);
            if (goo.Sheet == null) Lay(prefab, goo, ActiveLevel.Root != null ? ActiveLevel.Root.transform : null);
        }

        /// <summary>The sheet of this goo.</summary>
        internal static GooSheet Lay(GooSheet prefab, HouseGoo goo, Transform under)
        {
            goo.Sheet = Instantiate(prefab, under);
            goo.Sheet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            goo.Sheet.m_Goo = goo;
            return goo.Sheet;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("GooSheet.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (m_Goo == null || m_Goo != s_Goo.Value || !Tick(Time.deltaTime)) Destroy(gameObject);
        }

        /// <summary>One frame of it (a still picture's tool steps it itself); false: it has all dried up.</summary>
        internal bool Tick(float dt)
        {
            var flow = m_Goo.Flow;
            m_Clock += dt;
            // (a long frame is not caught up at once: the goo stops with the game, it does not jump)
            m_Since = Mathf.Min(m_Since + dt, GooFlow.Step * 3f);
            while (m_Since >= GooFlow.Step)
            {
                m_Since -= GooFlow.Step;
                flow.Follow(ActiveLevel.Shell?.FloorHoles);
                flow.Advance(s_Open);
            }
            if (flow.Wet.Count == 0) return false;
            if (m_Drawn != flow.Version) Draw(flow);
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(s_Between, m_Since / GooFlow.Step);
            m_Block.SetFloat(s_Clock, m_Clock);
            Shown.SetPropertyBlock(m_Block);
            return true;
        }

        static readonly Unity.Profiling.ProfilerMarker s_DrawMark = new("GooSheet.Draw");
        void Draw(GooFlow flow)
        {
            using var drawMark = s_DrawMark.Auto();
            m_Drawn = flow.Version;
            if (m_Mesh == null)
            {
                m_Mesh = new Mesh { name = "Goo", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m_Mesh.MarkDynamic();
                Filter.sharedMesh = m_Mesh;
            }
            m_Made.Build(flow);
            m_Mesh.Clear();
            m_Mesh.SetVertices(m_Made.Places);
            m_Mesh.SetNormals(m_Made.Normals);
            m_Mesh.SetTangents(m_Made.Tangents);
            m_Mesh.SetUVs(0, m_Made.Sheet);
            m_Mesh.SetUVs(3, m_Made.Now);
            m_Mesh.SetUVs(5, m_Made.Before);
            m_Mesh.SetTriangles(m_Made.Triangles, 0);
        }

        void OnDestroy()
        {
            if (m_Mesh == null) return;
            if (Application.isPlaying) Destroy(m_Mesh);
            else DestroyImmediate(m_Mesh);
        }
    }
}
