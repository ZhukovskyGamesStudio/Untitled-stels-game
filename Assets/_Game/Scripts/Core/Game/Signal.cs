using System;
using System.Collections.Generic;

namespace Stealth
{
    /// <summary>
    /// The listeners of one signal and how long each stays: until its owner lets go (<c>Unlisten</c>), or until a scope
    /// begins anew (<see cref="Scope"/>) — and never past a new Play, which begins <see cref="Scope.App"/> (the code is not
    /// reloaded, a static event used to keep the last Play's handlers). Raising walks a snapshot, so a listener may come or
    /// go while it is called; the snapshot is made again only after a change (raising allocates nothing).
    /// </summary>
    public sealed class Listeners<TDelegate> where TDelegate : Delegate
    {
        readonly List<(TDelegate handler, Scope scope, int generation)> m_All = new();
        TDelegate[] m_Snapshot = Array.Empty<TDelegate>();
        bool m_Dirty;

        public void Add(TDelegate handler, Scope until)
        {
            if (handler == null) return;
            m_All.Add((handler, until, Scopes.Generation(until)));
            m_Dirty = true;
        }

        public void Remove(TDelegate handler)
        {
            for (int i = m_All.Count - 1; i >= 0; i--)
                if (Equals(m_All[i].handler, handler)) { m_All.RemoveAt(i); m_Dirty = true; return; }
        }

        /// <summary>How many listen now (the ones whose scope ended are gone).</summary>
        public int Count => Current().Length;

        /// <summary>The handlers to call now: the stale ones dropped first.</summary>
        public TDelegate[] Current()
        {
            for (int i = m_All.Count - 1; i >= 0; i--)
                if (m_All[i].generation != Scopes.Generation(m_All[i].scope)) { m_All.RemoveAt(i); m_Dirty = true; }
            if (m_Dirty)
            {
                m_Snapshot = new TDelegate[m_All.Count];
                for (int i = 0; i < m_All.Count; i++) m_Snapshot[i] = m_All[i].handler;
                m_Dirty = false;
            }
            return m_Snapshot;
        }
    }

    /// <summary>
    /// A static signal in place of a static event: <c>Listen(handler)</c> until <c>Unlisten(handler)</c> (a component: in
    /// OnEnable / OnDisable), or <c>Listen(handler, scope)</c> until that scope begins anew — so no listener outlives
    /// what it belongs to (DependencyTests.EverySignalListenerLetsGoOrNamesItsScope).
    /// </summary>
    public sealed class Signal
    {
        readonly Listeners<Action> m_Listeners = new();
        public void Listen(Action handler) => m_Listeners.Add(handler, Scope.App);
        public void Listen(Action handler, Scope until) => m_Listeners.Add(handler, until);
        public void Unlisten(Action handler) => m_Listeners.Remove(handler);
        public int Count => m_Listeners.Count;
        public void Raise() { foreach (var h in m_Listeners.Current()) h(); }
    }

    /// <summary>
    /// A signal about one of many things, named by a number: whoever listens to a key hears of that key alone (one room's
    /// lights, one door's lock), so a change costs only those it concerns.
    /// </summary>
    public sealed class KeySignal
    {
        readonly Dictionary<int, Listeners<Action>> m_ByKey = new();

        public void Listen(int key, Action handler)
        {
            if (!m_ByKey.TryGetValue(key, out var listeners)) m_ByKey[key] = listeners = new Listeners<Action>();
            listeners.Add(handler, Scope.App);
        }

        public void Unlisten(int key, Action handler)
        {
            if (!m_ByKey.TryGetValue(key, out var listeners)) return;
            listeners.Remove(handler);
            if (listeners.Count == 0) m_ByKey.Remove(key);
        }

        /// <summary>How many listen to the key now.</summary>
        public int CountOf(int key) => m_ByKey.TryGetValue(key, out var listeners) ? listeners.Count : 0;

        /// <summary>Tells those who listen to the key. They know nothing of each other: one that throws is logged, the rest are told all the same.</summary>
        public void Raise(int key)
        {
            if (!m_ByKey.TryGetValue(key, out var listeners)) return;
            foreach (var h in listeners.Current())
                try { h(); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }
    }

    /// <summary>A <see cref="Signal"/> with one argument.</summary>
    public sealed class Signal<T>
    {
        readonly Listeners<Action<T>> m_Listeners = new();
        public void Listen(Action<T> handler) => m_Listeners.Add(handler, Scope.App);
        public void Listen(Action<T> handler, Scope until) => m_Listeners.Add(handler, until);
        public void Unlisten(Action<T> handler) => m_Listeners.Remove(handler);
        public int Count => m_Listeners.Count;
        public void Raise(T a) { foreach (var h in m_Listeners.Current()) h(a); }
    }

    /// <summary>A <see cref="Signal"/> with two arguments.</summary>
    public sealed class Signal<T1, T2>
    {
        readonly Listeners<Action<T1, T2>> m_Listeners = new();
        public void Listen(Action<T1, T2> handler) => m_Listeners.Add(handler, Scope.App);
        public void Listen(Action<T1, T2> handler, Scope until) => m_Listeners.Add(handler, until);
        public void Unlisten(Action<T1, T2> handler) => m_Listeners.Remove(handler);
        public int Count => m_Listeners.Count;
        public void Raise(T1 a, T2 b) { foreach (var h in m_Listeners.Current()) h(a, b); }
    }

    /// <summary>A <see cref="Signal"/> with three arguments.</summary>
    public sealed class Signal<T1, T2, T3>
    {
        readonly Listeners<Action<T1, T2, T3>> m_Listeners = new();
        public void Listen(Action<T1, T2, T3> handler) => m_Listeners.Add(handler, Scope.App);
        public void Listen(Action<T1, T2, T3> handler, Scope until) => m_Listeners.Add(handler, until);
        public void Unlisten(Action<T1, T2, T3> handler) => m_Listeners.Remove(handler);
        public int Count => m_Listeners.Count;
        public void Raise(T1 a, T2 b, T3 c) { foreach (var h in m_Listeners.Current()) h(a, b, c); }
    }
}
