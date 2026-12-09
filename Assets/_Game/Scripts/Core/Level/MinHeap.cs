using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A binary heap of (cost, key), the least first.</summary>
    internal sealed class MinHeap
    {
        readonly List<(float c, int k)> m_A = new();
        public int Count => m_A.Count;
        public void Push(float c, int k)
        {
            m_A.Add((c, k));
            int i = m_A.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (m_A[p].c <= c) break;
                m_A[i] = m_A[p];
                i = p;
            }
            m_A[i] = (c, k);
        }
        public (float c, int k) Pop()
        {
            var top = m_A[0];
            var last = m_A[m_A.Count - 1];
            m_A.RemoveAt(m_A.Count - 1);
            if (m_A.Count == 0) return top;
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1;
                if (l >= m_A.Count) break;
                int r = l + 1 < m_A.Count && m_A[l + 1].c < m_A[l].c ? l + 1 : l;
                if (m_A[r].c >= last.c) break;
                m_A[i] = m_A[r];
                i = r;
            }
            m_A[i] = last;
            return top;
        }
    }
}
