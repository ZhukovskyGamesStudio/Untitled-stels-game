using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Rectangles of a floor in 2 m buckets: "does anything overlap this?" looks only at the buckets the question touches
    /// (a big house has hundreds of pieces per floor; scanning them all for every try was most of the furnishing time).
    /// The answers are exactly those of a full scan.
    /// </summary>
    internal sealed class RectGrid
    {
        const float Cell = 2f;
        readonly Dictionary<long, List<int>> m_Buckets = new();
        readonly List<Rect> m_Rects = new();
        int m_Stamp;
        readonly List<int> m_Mark = new();

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        static int C(float v) => Mathf.FloorToInt(v / Cell);

        public void Add(Rect r)
        {
            int i = m_Rects.Count;
            m_Rects.Add(r);
            m_Mark.Add(0);
            for (int x = C(r.xMin); x <= C(r.xMax); x++)
                for (int z = C(r.yMin); z <= C(r.yMax); z++)
                {
                    if (!m_Buckets.TryGetValue(Key(x, z), out var list)) m_Buckets[Key(x, z)] = list = new List<int>();
                    list.Add(i);
                }
        }

        public void Clear()
        {
            m_Buckets.Clear();
            m_Rects.Clear();
            m_Mark.Clear();
        }

        public bool Overlaps(Rect q)
        {
            m_Stamp++;
            for (int x = C(q.xMin); x <= C(q.xMax); x++)
                for (int z = C(q.yMin); z <= C(q.yMax); z++)
                {
                    if (!m_Buckets.TryGetValue(Key(x, z), out var list)) continue;
                    foreach (int i in list)
                    {
                        if (m_Mark[i] == m_Stamp) continue;
                        m_Mark[i] = m_Stamp;
                        if (m_Rects[i].Overlaps(q)) return true;
                    }
                }
            return false;
        }

        /// <summary>Every rectangle that overlaps <paramref name="q"/>, appended to <paramref name="into"/>.</summary>
        public void Query(Rect q, List<Rect> into)
        {
            m_Stamp++;
            for (int x = C(q.xMin); x <= C(q.xMax); x++)
                for (int z = C(q.yMin); z <= C(q.yMax); z++)
                {
                    if (!m_Buckets.TryGetValue(Key(x, z), out var list)) continue;
                    foreach (int i in list)
                    {
                        if (m_Mark[i] == m_Stamp) continue;
                        m_Mark[i] = m_Stamp;
                        if (m_Rects[i].Overlaps(q)) into.Add(m_Rects[i]);
                    }
                }
        }

        public bool Contains(Vector2 p)
        {
            if (!m_Buckets.TryGetValue(Key(C(p.x), C(p.y)), out var list)) return false;
            foreach (int i in list) if (m_Rects[i].Contains(p)) return true;
            return false;
        }
    }
}
