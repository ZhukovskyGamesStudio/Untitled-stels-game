using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A world canvas in the house (a hospital's signs and floor numbers) is as lit as the spot before it: a world canvas is
    /// drawn unlit and would shine at full brightness in the darkest corridor, so all that is drawn on it is darkened by the light there
    /// (<see cref="Enemies.Perception.Illumination"/>: the ambient light and the lamps in range with nothing in between).
    /// Once a second, and only near the camera.
    /// </summary>
    public class WorldTextShade : MonoBehaviour
    {
        [Tooltip("How much darker its letters get in full darkness")]
        [SerializeField] internal float DarkShade = 0.85f;
        [Tooltip("The canvas; not drawn farther than Hide Beyond or from another storey (a house has a hundred room plates)")]
        [SerializeField] internal Canvas Face;
        [Tooltip("Metres from the camera the canvas stops being drawn at (0: never)")]
        [SerializeField] internal float HideBeyond;

        /// <summary>Farther from the camera than this the letters stay as they are (nobody reads it).</summary>
        const float Near = 24f;

        float m_Next, m_Phase;
        /// <summary>The share of their own brightness the letters are drawn at (below 0: not known yet).</summary>
        float m_Tint = -1f;
        Graphic[] m_Drawn;

        void OnEnable()
        {
            m_Next = 0f;
            // (each sign at its own moment of the second, by where it hangs: a house has dozens)
            var p = transform.position;
            m_Phase = Mathf.Repeat(p.x * 0.37f + p.z * 0.61f, 0.25f);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("WorldTextShade.Update");

        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Face == null || Time.time < m_Next) return;
            m_Next = Time.time + 1f + m_Phase;
            var cam = SceneQuery.ViewCamera();
            if (cam != null && HideBeyond > 0f)
            {
                var off = cam.transform.position - transform.position;
                bool seen = off.sqrMagnitude < HideBeyond * HideBeyond && Mathf.Abs(off.y) < LevelMetrics.FloorHeight * 0.75f;
                if (Face.enabled != seen) Face.enabled = seen;
                if (!seen) return;
            }
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > Near * Near && m_Tint >= 0f) return;
            var s = Configs.Tuning.Perception.Illumination;
            float light = Enemies.Perception.Illumination(transform.position + transform.forward * 0.3f, s);
            float lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.DarkLevel, s.LitLevel, light));
            // (a share of light; the canvas takes the tint as an sRGB colour, and in the dark the letters were darker than the wall)
            float tint = Mathf.LinearToGammaSpace(1f - (1f - lit) * DarkShade);
            if (Mathf.Abs(tint - m_Tint) < 0.01f) return;
            m_Tint = tint;
            // (the renderer's own tint, over the colours the sign gave its texts: a dark sheet over the canvas darkened a
            // steel plate under it a second time)
            m_Drawn ??= Face.GetComponentsInChildren<Graphic>(true);
            foreach (var g in m_Drawn) if (g != null) g.canvasRenderer.SetColor(new Color(tint, tint, tint, 1f));
        }
    }
}
