using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The battery on a robot's back (prefab RobotGuard): a tall bar that shows how much charge is left before the robot
    /// goes to charge — it grows from the bottom of the window, green, amber when half is gone, red near the end; dark when
    /// the robot is switched off. No writing on it. Every peer shows the replicated share (<see cref="Detector.Charge"/>).
    /// </summary>
    public class BatteryGauge : MonoBehaviour
    {
        [SerializeField] internal Detector Robot;
        [Tooltip("The bar's pivot at the bottom of the window: its height is scaled by the charge.")]
        [SerializeField] internal Transform Fill;
        [Tooltip("The bar itself: tinted by the charge (green, amber, red), glowing a little.")]
        [SerializeField] internal Renderer Bar;

        float m_Shown = -1f;
        Color m_Colour;
        MaterialPropertyBlock m_Block;

        /// <summary>How fast the bar follows the charge, shares a second.</summary>
        const float Follow = 0.6f;
        /// <summary>How much the bar glows of itself (well under a lamp: it lights nothing).</summary>
        const float Glow = 0.9f;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("BatteryGauge.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Robot == null || Fill == null) return;
            float share = Robot.IsHacked ? 0f : Robot.Charge;
            float shown = m_Shown < 0f ? share : Mathf.MoveTowards(m_Shown, share, Follow * Time.deltaTime);
            var colour = BatteryRules.Colour(share);
            if (Mathf.Approximately(shown, m_Shown) && colour == m_Colour) return;
            m_Shown = shown;
            m_Colour = colour;
            Fill.localScale = new Vector3(1f, Mathf.Max(shown, 0.001f), 1f);
            if (Bar == null) return;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetColor("_BaseColor", colour);
            m_Block.SetColor("_EmissionColor", colour * Glow);
            Bar.SetPropertyBlock(m_Block);
            Bar.enabled = shown > 0.005f;
        }
    }
}
