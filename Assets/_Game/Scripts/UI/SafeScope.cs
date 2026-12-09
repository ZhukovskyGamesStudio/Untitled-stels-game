using System.Collections.Generic;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The safe's oscilloscope (pure, unit tested): how tall a click's pulse is and its shape. A far number barely ripples
    /// the trace, a close one fills the scope to its edge: loud and quiet clicks are told apart at a glance.
    /// </summary>
    public static class SafeScope
    {
        /// <summary>The pulse's peak, a share of the scope's half height, for how close the dial is (0..1).</summary>
        public static float PulseHeight(float closeness)
        {
            float c = Mathf.Clamp01(closeness);
            return Mathf.Lerp(0.06f, 1f, c * c * c);
        }

        /// <summary>A damped ripple behind the pulse's front (<paramref name="u"/>: how far behind, in scope widths), its first peak 1.</summary>
        public static float Ripple(float u) => Mathf.Sin(u * 95f) * Mathf.Exp(-u * 26f) / 0.675f;
    }
}
