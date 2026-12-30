using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's sign draws its letters and what lies on it only near the camera and near its storey: a house has a hundred
    /// plates, each with a canvas and marks of its own (the plate itself is merged with the house's shell). Looked at once a second.
    /// </summary>
    public class SignReach : MonoBehaviour
    {
        [Tooltip("The canvases with its letters")]
        [SerializeField] internal Canvas[] Faces = new Canvas[0];
        [Tooltip("What lies on it and round it: its shade on the wall, dust, a crack, paint")]
        [SerializeField] internal Renderer[] Marks = new Renderer[0];
        [Tooltip("Metres from the camera they stop being drawn at")]
        [SerializeField] internal float HideBeyond = 18f;
        [Tooltip("Storeys up or down they stop being drawn at")]
        [SerializeField] internal float Storeys = 0.75f;

        float m_Next, m_Phase;
        bool m_Shown = true;

        void OnEnable()
        {
            m_Next = 0f;
            // (each sign at its own moment of the second, by where it hangs)
            var p = transform.position;
            m_Phase = Mathf.Repeat(p.x * 0.37f + p.z * 0.61f, 0.25f);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("SignReach.Update");

        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Time.time < m_Next) return;
            var cam = SceneQuery.ViewCamera();
            if (cam == null) return;
            m_Next = Time.time + 1f + m_Phase;
            var off = cam.transform.position - transform.position;
            bool seen = off.sqrMagnitude < HideBeyond * HideBeyond && Mathf.Abs(off.y) < LevelMetrics.FloorHeight * Storeys;
            if (seen == m_Shown) return;
            m_Shown = seen;
            foreach (var f in Faces) if (f != null) f.enabled = seen;
            foreach (var r in Marks) if (r != null) r.enabled = seen;
        }
    }
}
