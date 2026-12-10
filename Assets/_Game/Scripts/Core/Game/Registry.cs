using System.Collections;
using System.Collections.Generic;

namespace Stealth
{
    /// <summary>
    /// A live set of the scene's objects of one kind (the players, the robots, the things lying about) as everyone else
    /// sees it: read only. The class that keeps it holds the list itself and is the only one that adds and removes
    /// (<c>static readonly List&lt;T&gt; s_All</c> → <c>public static readonly Registry&lt;T&gt; All = new(s_All)</c>), so who
    /// changes the set reads from one file. <c>foreach</c> over it allocates nothing (the list's own enumerator).
    /// </summary>
    public sealed class Registry<T> : IReadOnlyList<T>
    {
        readonly List<T> m_Items;

        public Registry(List<T> items) => m_Items = items;

        public int Count => m_Items.Count;
        public T this[int index] => m_Items[index];
        public bool Contains(T item) => m_Items.Contains(item);
        public int IndexOf(T item) => m_Items.IndexOf(item);
        /// <summary>A copy to walk while the set may change (a despawn, a hack that drops a robot).</summary>
        public T[] ToArray() => m_Items.ToArray();

        public List<T>.Enumerator GetEnumerator() => m_Items.GetEnumerator();
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => m_Items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => m_Items.GetEnumerator();
    }
}
