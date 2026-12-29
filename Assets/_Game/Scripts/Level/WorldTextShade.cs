using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A world canvas in the house (a hospital's signs and floor numbers) is as lit as the spot before it: a world canvas is
    /// drawn unlit and would shine at full brightness in the darkest corridor, so a dark sheet over it takes the light there
    /// (<see cref="Enemies.Perception.Illumination"/>: the ambient light and the lamps in range with nothing in between).
    /// Once a second, and only near the camera.
    /// </summary>
    public class WorldTextShade : MonoBehaviour
    {
        [Tooltip("A dark sheet over the whole canvas: as dark as the spot it hangs at")]
        [SerializeField] internal Image Shade;
        [Tooltip("How dark the canvas gets in full darkness (the sheet's opacity)")]
        [SerializeField] internal float DarkShade = 0.85f;
        [Tooltip("The canvas, not drawn farther than Hide Beyond or from another storey (a house has a hundred room plates); none: always drawn")]
        [SerializeField] internal Canvas Face;
        [Tooltip("Metres from the camera the canvas stops being drawn at (0: never)")]
        [SerializeField] internal float HideBeyond;

        /// <summary>Farther from the camera than this the sheet stays as it is (nobody reads it).</summary>
        const float Near = 24f;

        float m_Next, m_Phase;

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
            if (Shade == null || Time.time < m_Next) return;
            m_Next = Time.time + 1f + m_Phase;
            var cam = SceneQuery.ViewCamera();
            if (cam != null && Face != null && HideBeyond > 0f)
            {
                var off = cam.transform.position - transform.position;
                bool seen = off.sqrMagnitude < HideBeyond * HideBeyond && Mathf.Abs(off.y) < LevelMetrics.FloorHeight * 0.75f;
                if (Face.enabled != seen) Face.enabled = seen;
                if (!seen) return;
            }
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > Near * Near && Shade.color.a > 0f) return;
            var s = Configs.Tuning.Perception.Illumination;
            float light = Enemies.Perception.Illumination(transform.position + transform.forward * 0.3f, s);
            float lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.DarkLevel, s.LitLevel, light));
            var c = Shade.color;
            c.a = (1f - lit) * DarkShade;
            Shade.color = c;
        }
    }
}
