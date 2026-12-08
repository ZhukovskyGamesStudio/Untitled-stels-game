using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What a robot's battery shows (pure): how much charge is left until it goes off to its charging dock, and the bar's
    /// colour for that share. A robot that never goes to charge shows a full battery.
    /// </summary>
    public static class BatteryRules
    {
        /// <summary>Below this share the bar is red; below <see cref="Half"/> amber; else green.</summary>
        public const float Low = 0.2f, Half = 0.5f;
        /// <summary>The share travels in steps of one of this many (a bar an eighth of a metre tall shows no finer).</summary>
        public const int Steps = 50;

        public static readonly Color Full = new(0.25f, 1f, 0.35f), Middle = new(1f, 0.75f, 0.15f), Empty = new(1f, 0.2f, 0.15f);

        /// <summary>
        /// The charge of a docked robot, 0..1: on its dock it fills from <paramref name="fromShare"/> in
        /// <paramref name="chargeTime"/> seconds a full bar (<paramref name="shiftTime"/>: since it sat down); woken, it runs
        /// down to nothing by the moment it turns home (<paramref name="left"/> of <paramref name="huntTime"/> seconds —
        /// every new alarm tops it up); walking home it is empty. Its dock charges at <paramref name="rate"/> of its speed (a
        /// charging room's power dial: 0 — it does not fill at all, 2 — twice as fast).
        /// </summary>
        public static float Charge(GuardShift shift, float left, float huntTime, float shiftTime, float chargeTime, float fromShare = 0f, float rate = 1f) => shift switch
        {
            GuardShift.Resting => Mathf.Clamp01(fromShare + (rate <= 0f ? 0f : chargeTime > 0f ? shiftTime * rate / chargeTime : 1f)),
            GuardShift.Hunting => huntTime > 0f ? Mathf.Clamp01(left / huntTime) : 0f,
            _ => 0f,
        };

        /// <summary>A share as it travels (a byte, in <see cref="Steps"/> steps: a slow bar does not flood the wire).</summary>
        public static byte Pack(float share) => (byte)Mathf.RoundToInt(Mathf.Round(Mathf.Clamp01(share) * Steps) / Steps * 255f);

        public static float Unpack(byte packed) => packed / 255f;

        /// <summary>The bar's colour for a share.</summary>
        public static Color Colour(float share) => share < Low ? Empty : share < Half ? Middle : Full;
    }

    /// <summary>
    /// The battery on a robot's back (prefab RobotGuard): a tall bar that shows how much charge is left before the robot
    /// goes to charge — it grows from the bottom of the window, green, amber when half is gone, red near the end; dark when
    /// the robot is switched off. No writing on it. Every peer shows the replicated share (<see cref="Detector.Charge"/>).
    /// </summary>
    public class BatteryGauge : MonoBehaviour
    {
        public Detector Robot;
        [Tooltip("The bar's pivot at the bottom of the window: its height is scaled by the charge.")]
        public Transform Fill;
        [Tooltip("The bar itself: tinted by the charge (green, amber, red), glowing a little.")]
        public Renderer Bar;

        float m_Shown = -1f;
        Color m_Colour;
        MaterialPropertyBlock m_Block;

        /// <summary>How fast the bar follows the charge, shares a second.</summary>
        const float Follow = 0.6f;
        /// <summary>How much the bar glows of itself (well under a lamp: it lights nothing).</summary>
        const float Glow = 0.9f;

        void Update()
        {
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
