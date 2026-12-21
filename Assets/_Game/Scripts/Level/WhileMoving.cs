using System;
using System.Collections;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A component's frames while something of it moves, and none while it stands still: whoever changes its state calls
    /// <see cref="Wake"/>; from the next frame on its step runs once a frame (after every Update, before any LateUpdate)
    /// until it answers that nothing is left to do. In place of an <c>Update</c> that finds nothing to do nearly always.
    /// The owner calls <see cref="Stop"/> in its OnDisable. Runs in play only.
    /// </summary>
    public sealed class WhileMoving
    {
        readonly MonoBehaviour m_Owner;
        readonly Func<bool> m_Step;
        Coroutine m_Running;

        /// <param name="step">One frame of it; false — it stands still now.</param>
        public WhileMoving(MonoBehaviour owner, Func<bool> step)
        {
            m_Owner = owner;
            m_Step = step;
        }

        /// <summary>Its state may have changed: its step runs from the next frame on (nothing new if it runs already).</summary>
        public void Wake()
        {
            if (m_Running != null || !Application.isPlaying || !m_Owner.isActiveAndEnabled) return;
            m_Running = m_Owner.StartCoroutine(Run());
        }

        /// <summary>The owner is switched off: no more frames until it is woken again.</summary>
        public void Stop()
        {
            if (m_Running != null) m_Owner.StopCoroutine(m_Running);
            m_Running = null;
        }

        IEnumerator Run()
        {
            try
            {
                do
                {
                    yield return null;
                    s_Steps[m_Owner.GetType()] = s_Steps.TryGetValue(m_Owner.GetType(), out int n) ? n + 1 : 1;
                }
                while (m_Step());
            }
            finally { m_Running = null; } // (a step that throws can be woken again)
        }

        // how many steps each kind of owner took since the last look (the live perf log: a step that never says "still"
        // runs for ever)
        static readonly System.Collections.Generic.Dictionary<Type, int> s_Steps = new();

        /// <summary>The live perf log: the steps taken since the last call, per kind of owner, the most first; and forget them.</summary>
        public static string TakeSteps(int frames)
        {
            var counts = new System.Collections.Generic.List<(string name, int steps)>();
            foreach (var kv in s_Steps) counts.Add((kv.Key.Name, kv.Value));
            counts.Sort((a, b) => b.steps.CompareTo(a.steps));
            s_Steps.Clear();
            var parts = new System.Collections.Generic.List<string>();
            foreach (var (name, steps) in counts) parts.Add($"{name} {steps / (float)Mathf.Max(1, frames):0.0}");
            return string.Join(", ", parts);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Steps.Clear();
    }
}
