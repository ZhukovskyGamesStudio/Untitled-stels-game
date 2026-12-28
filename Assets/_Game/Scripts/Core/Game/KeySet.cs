using System;
using System.Collections;
using System.Collections.Generic;

namespace Stealth
{
    /// <summary>The open keys of a house's state (<see cref="OpenKeys"/>) as everyone but their keeper sees them.</summary>
    public interface IKeySet : IReadOnlyCollection<int>
    {
        bool Contains(int key);
        /// <summary>The open keys of one kind (nobody walks the whole house's to find the two holes in its floors).</summary>
        IReadOnlyCollection<int> Of(OpenKind kind);
        /// <summary>Counts the changes of one kind's keys: the same number — nothing of that kind was opened or shut.</summary>
        int VersionOf(OpenKind kind);
        /// <summary>This key was opened or shut, at once as it happens (whoever must not act in the middle of the server's work notes it: <see cref="IWorldState"/>'s reader, the network twin).</summary>
        event Action<int> Changed;
    }

    /// <summary>
    /// The set of open keys: it says itself which key changed, and keeps each kind's keys together — its readers never go
    /// through all of them to find out what is new. Adding what is in it, or removing what is not, is no change.
    /// </summary>
    public sealed class KeySet : IKeySet
    {
        sealed class Kind
        {
            public readonly HashSet<int> Keys = new();
            public int Version;
        }

        readonly HashSet<int> m_Keys = new();
        readonly Dictionary<OpenKind, Kind> m_Kinds = new();

        public event Action<int> Changed;

        /// <summary>Counts the changes of every kind's keys: the same number — nothing was opened or shut.</summary>
        public int Version { get; private set; }

        public int Count => m_Keys.Count;
        public bool Contains(int key) => m_Keys.Contains(key);
        public IReadOnlyCollection<int> Of(OpenKind kind) => KindOf(kind).Keys;
        public int VersionOf(OpenKind kind) => KindOf(kind).Version;

        Kind KindOf(OpenKind kind)
        {
            if (!m_Kinds.TryGetValue(kind, out var k)) m_Kinds[kind] = k = new Kind();
            return k;
        }

        /// <summary>Opened; false when it was already.</summary>
        public bool Add(int key) => m_Keys.Add(key) && Tell(key, true);

        /// <summary>Shut; false when it was already.</summary>
        public bool Remove(int key) => m_Keys.Remove(key) && Tell(key, false);

        /// <summary>The other way round: true — open now.</summary>
        public bool Flip(int key) => !Remove(key) && Add(key);

        /// <summary>Open exactly when <paramref name="open"/>; false when it stood so already.</summary>
        public bool Set(int key, bool open) => open ? Add(key) : Remove(key);

        public void Clear()
        {
            foreach (int key in new List<int>(m_Keys)) Remove(key);
        }

        bool Tell(int key, bool open)
        {
            var k = KindOf(OpenKeys.KindOf(key));
            if (open) k.Keys.Add(key); else k.Keys.Remove(key);
            k.Version++;
            Version++;
            Changed?.Invoke(key);
            return true;
        }

        public HashSet<int>.Enumerator GetEnumerator() => m_Keys.GetEnumerator();
        IEnumerator<int> IEnumerable<int>.GetEnumerator() => m_Keys.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => m_Keys.GetEnumerator();
    }
}
