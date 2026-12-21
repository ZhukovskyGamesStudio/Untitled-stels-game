using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What of the house's state a thing of the house follows: a lamp its room's lights, a door its lock and its leaves. It
    /// is told when one of those changes, and of nothing else that happens in the house. The owner sets the keys once it
    /// knows them (configured, switched on) and calls <see cref="Stop"/> in its OnDisable. Runs in play only.
    /// </summary>
    public sealed class KeyWatch
    {
        readonly MonoBehaviour m_Owner;
        readonly Action m_Told;
        readonly KeySignal m_Signal;
        readonly List<int> m_Keys = new();

        /// <param name="told">Called when one of its keys has changed.</param>
        /// <param name="signal">What the keys are of (none: <see cref="World.Changed"/>).</param>
        public KeyWatch(MonoBehaviour owner, Action told, KeySignal signal = null)
        {
            m_Owner = owner;
            m_Told = told;
            m_Signal = signal ?? World.Changed;
        }

        /// <summary>From now on it follows these keys, in place of what it followed before.</summary>
        public void Set(params int[] keys)
        {
            Stop();
            if (!Application.isPlaying || !m_Owner.isActiveAndEnabled) return;
            foreach (int key in keys)
            {
                m_Keys.Add(key);
                m_Signal.Listen(key, m_Told);
            }
        }

        /// <summary>It follows nothing any more (switched off).</summary>
        public void Stop()
        {
            foreach (int key in m_Keys) m_Signal.Unlisten(key, m_Told);
            m_Keys.Clear();
        }
    }
}
