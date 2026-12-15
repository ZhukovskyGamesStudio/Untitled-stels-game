using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// How far a needle of the dash turns from straight up, degrees clockwise as the driver sees it (pure, unit tested): the
    /// dials as Tools/Art/generate_car_dials.py prints them — the big ones sweep 270° from the lower left, the small ones
    /// 100° over their top.
    /// </summary>
    public static class CarGauges
    {
        /// <summary>The last figures of the speedometer (km/h) and of the tachometer (thousands a minute).</summary>
        public const float TopSpeed = 80f, TopRevs = 7f;

        const float BigSweep = 135f, SmallSweep = 50f;

        /// <summary>The speedometer's needle for a speed in m/s (backwards reads the same).</summary>
        public static float Speed(float metresPerSecond) => Big(Mathf.Abs(metresPerSecond) * 3.6f / TopSpeed);

        /// <summary>The tachometer's needle for thousands of revs a minute.</summary>
        public static float Revs(float thousands) => Big(thousands / TopRevs);

        /// <summary>A small dial's needle for a share from its left letter to its right one (the fuel, the temperature).</summary>
        public static float Small(float share) => Mathf.Lerp(-SmallSweep, SmallSweep, Mathf.Clamp01(share));

        /// <summary>The share of a full tank: full holds the fuel of <paramref name="drives"/> drives as dear as the next one (<paramref name="needed"/>).</summary>
        public static float FuelShare(int fuel, int needed, float drives) => Mathf.Clamp01(fuel / Mathf.Max(1f, needed * Mathf.Max(0.1f, drives)));

        static float Big(float share) => Mathf.Lerp(-BigSweep, BigSweep, Mathf.Clamp01(share));
    }
}
