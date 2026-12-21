using System.Collections.Generic;

namespace Stealth
{
    /// <summary>
    /// The scene's things of one kind by the number they go by in the house (a door's index, a safe's prop): a request names
    /// one by it, and it is found at once — nobody goes through them all. Its keeper puts a thing in as it is numbered or
    /// switched on and drops it as it is switched off. Of two with the same number (the next house stands before the last
    /// one is gone) the later one is meant. Negative: not numbered, kept nowhere.
    /// </summary>
    public sealed class Numbered<T> where T : class
    {
        readonly Dictionary<int, T> m_Things = new();

        public void Put(int number, T thing)
        {
            if (number >= 0) m_Things[number] = thing;
        }

        /// <summary>It goes by this number no more (another that took the number since stays).</summary>
        public void Drop(int number, T thing)
        {
            if (ReferenceEquals(Of(number), thing)) m_Things.Remove(number);
        }

        /// <summary>The thing of this number, or null.</summary>
        public T Of(int number) => number >= 0 && m_Things.TryGetValue(number, out var thing) ? thing : null;

        public void Clear() => m_Things.Clear();
    }
}
