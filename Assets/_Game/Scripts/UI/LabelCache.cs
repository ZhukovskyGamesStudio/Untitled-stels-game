using System;

namespace Stealth.UI
{
    /// <summary>
    /// One label's text kept between frames: made again only when what it shows changes (its numbers, its key or name, the
    /// language). A presenter that writes the same words every frame builds no new string for them.
    /// </summary>
    internal sealed class LabelCache
    {
        long m_A, m_B;
        string m_S, m_T;
        int m_Loc = -1; // (never Loc.Version: the first call always makes the text)
        string m_Text;

        /// <summary>The text last kept.</summary>
        public string Text => m_Text;

        /// <summary>
        /// Notes what the text is made from now; true when that differs from the last time or the language changed: make the
        /// text and <see cref="Keep"/> it.
        /// </summary>
        public bool Track(long a, long b = 0, string s = null, string t = null)
        {
            if (m_Loc == Loc.Version && a == m_A && b == m_B && string.Equals(s, m_S) && string.Equals(t, m_T)) return false;
            (m_Loc, m_A, m_B, m_S, m_T) = (Loc.Version, a, b, s, t);
            return true;
        }

        /// <summary>Keeps the text just made and returns it.</summary>
        public string Keep(string text) => m_Text = text;

        /// <summary>A whole number as text.</summary>
        public string Number(int n) => Track(n) ? Keep(n.ToString()) : m_Text;

        /// <summary><see cref="Loc.F"/> of a key with one whole number.</summary>
        public string Format(string key, int n) => Track(n, 0, key) ? Keep(Loc.F(key, n)) : m_Text;

        /// <summary><see cref="Loc.F"/> of a key with one number (the same float bit for bit prints the same).</summary>
        public string Format(string key, float x) => Track(BitConverter.SingleToInt32Bits(x), 1, key) ? Keep(Loc.F(key, x)) : m_Text;
    }
}
