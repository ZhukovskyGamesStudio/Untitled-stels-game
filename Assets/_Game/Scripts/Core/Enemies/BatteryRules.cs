using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A robot's battery (pure): how it runs down off a charging dock and fills on one, how much charge is left until it goes
    /// off to charge, and the bar's colour for that share. A robot that never goes to charge shows a full battery.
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

        /// <summary>
        /// One frame of a battery that runs down (<see cref="RobotBrain.SetBattery"/>): off a dock it loses a full bar in
        /// <paramref name="life"/> seconds; on one it gains a full bar in <paramref name="fillTime"/> seconds at
        /// <paramref name="rate"/> of the dock's speed (a charging room's power dial: 0 — nothing).
        /// </summary>
        public static float Step(float share, bool onDock, float dt, float life, float fillTime, float rate = 1f) => onDock
            ? Mathf.Clamp01(share + (rate <= 0f ? 0f : fillTime > 0f ? dt * rate / fillTime : 1f))
            : Mathf.Clamp01(share - (life > 0f ? dt / life : 0f));

        /// <summary>
        /// The least share a robot on its rounds is put into the house with (it has between this and full, by the seed): not
        /// every robot of the house runs flat at the same moment. (Not a balance number: only spreads the trips out.)
        /// </summary>
        public const float StartLow = 0.5f;

        /// <summary>A share as it travels (a byte, in <see cref="Steps"/> steps: a slow bar does not flood the wire).</summary>
        public static byte Pack(float share) => (byte)Mathf.RoundToInt(Mathf.Round(Mathf.Clamp01(share) * Steps) / Steps * 255f);

        public static float Unpack(byte packed) => packed / 255f;

        /// <summary>The bar's colour for a share.</summary>
        public static Color Colour(float share) => share < Low ? Empty : share < Half ? Middle : Full;
    }
}
