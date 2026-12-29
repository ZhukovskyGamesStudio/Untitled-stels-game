using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A paper of world UI as lit as the wall it hangs on: a world canvas is drawn unlit, so the bunker's notices and its
    /// board shone white in a dim room. A dark sheet over the paper follows the light there
    /// (<see cref="Enemies.Perception.Illumination"/>, as the tunnels' signs do: <see cref="RouteSignView"/>). Picture only.
    /// </summary>
    public class PaperShade : MonoBehaviour
    {
        [Tooltip("The dark sheet over the whole paper.")]
        [SerializeField] internal Image Shade;
        [Tooltip("The sheet's opacity in full light (paper on a wall never shines) and in the dark.")]
        [SerializeField] internal float Lit = 0.2f, Dark = 0.55f;

        /// <summary>How often the light is looked at, seconds.</summary>
        const float Every = 0.5f;
        float m_Next;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("PaperShade.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Shade == null || Time.time < m_Next) return;
            m_Next = Time.time + Every;
            var s = Configs.Tuning.Perception.Illumination;
            float light = Enemies.Perception.Illumination(transform.position - transform.forward * 0.3f, s);
            float opacity = OpacityAt(light, s.DarkLevel, s.LitLevel, Lit, Dark);
            var c = Shade.color;
            if (Mathf.Abs(c.a - opacity) < 0.01f) return;
            c.a = opacity;
            Shade.color = c;
        }

        /// <summary>The sheet's opacity in <paramref name="light"/>, between the levels that count as dark and as lit (pure).</summary>
        internal static float OpacityAt(float light, float darkLevel, float litLevel, float lit, float dark) =>
            Mathf.Lerp(dark, lit, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(darkLevel, litLevel, light)));
    }
}
