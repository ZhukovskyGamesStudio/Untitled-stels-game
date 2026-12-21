using System.Collections.Generic;
using UnityEngine;

namespace Stealth.UI
{
    /// <summary>
    /// The texts of one key whose only argument prints as a whole number (<c>{0:0}</c>: a distance in metres), each made
    /// once per language: a marker's distance changes every frame, its words once a metre.
    /// </summary>
    internal sealed class WholeTexts
    {
        /// <summary>
        /// Closer than this to a half, or past <see cref="Far"/>, the format itself decides how it rounds (a float printed
        /// to 7 digits is off by under 0.001 below <see cref="Far"/>).
        /// </summary>
        const float NearHalf = 0.01f, Far = 10000f;

        readonly string m_Key;
        readonly Dictionary<int, string> m_Made = new();
        int m_Loc = -1;

        public WholeTexts(string key) => m_Key = key;

        /// <summary><see cref="Loc.F"/> of the key with <paramref name="value"/>.</summary>
        public string Of(float value)
        {
            // the whole number {0:0} prints: halves round away from zero
            float floor = Mathf.Floor(value), frac = value - floor;
            if (!(value >= 0f && value < Far) || Mathf.Abs(frac - 0.5f) < NearHalf) return Loc.F(m_Key, value);
            if (m_Loc != Loc.Version) { m_Made.Clear(); m_Loc = Loc.Version; }
            int n = (int)floor + (frac > 0.5f ? 1 : 0);
            if (!m_Made.TryGetValue(n, out var text)) m_Made[n] = text = Loc.F(m_Key, value);
            return text;
        }
    }
}
