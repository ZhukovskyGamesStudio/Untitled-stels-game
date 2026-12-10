using System;

namespace Stealth
{
    /// <summary>
    /// How long a piece of state lives, each inside the one before: the game's process, a session (from hosting or
    /// joining until back in the menu), a run (from the camp until back in the camp), a house (the one this peer has
    /// built, from its first stone until it comes down). What outlives the process is not a scope but the saved layer:
    /// <c>Prefs</c> (this computer's choices) and <c>MetaSave</c> (the camp).
    /// </summary>
    public enum Scope : byte
    {
        /// <summary>The process (entering Play in the editor starts it again: the code is not reloaded).</summary>
        App,
        /// <summary>From hosting or joining until back in the menu (GameManager.Bind … Unbind).</summary>
        Session,
        /// <summary>From the camp until back in the camp (the server's StartRunServer; a client: a new run seed).</summary>
        Run,
        /// <summary>The house built on this peer (ActiveLevel: from the old one coming down until the next one does).</summary>
        House,
    }

    /// <summary>
    /// Where each scope begins — the only places that call <see cref="Begin"/> (DependencyTests.ScopesBeginOnlyAtTheirBoundaries):
    /// App in Boot (entering Play), Session in GameManager.Bind/Unbind, Run in GameManager.StartRunServer and, on a client,
    /// ApplyReplicated (a new run seed), House in ActiveLevel (a house cleared or started). A scope that begins begins every
    /// scope inside it too. State says how long it lives by being a <see cref="Scoped{T}"/>: nobody has to remember to clear it.
    /// </summary>
    public static class Scopes
    {
        const int Count = (int)Scope.House + 1;
        static readonly int[] s_Generation = new int[Count];

        /// <summary>Which instance of the scope this is: changes whenever it, or a scope around it, begins.</summary>
        public static int Generation(Scope scope) => s_Generation[(int)scope];

        /// <summary>A new instance of <paramref name="scope"/> and of every scope inside it begins now.</summary>
        public static void Begin(Scope scope)
        {
            for (int i = (int)scope; i < Count; i++) s_Generation[i]++;
        }
    }

    /// <summary>
    /// A value that lives as long as its scope: the first read in a new instance of the scope makes it afresh (the
    /// maker, else the default), so a house's claims, cuts and caches are gone with the house without anyone clearing
    /// them. Read and written through <see cref="Value"/>; nothing is made until it is read.
    /// </summary>
    public sealed class Scoped<T>
    {
        readonly Func<T> m_Make;
        T m_Value;
        int m_Generation = int.MinValue;

        public Scoped(Scope scope, Func<T> make = null)
        {
            Scope = scope;
            m_Make = make;
        }

        public Scope Scope { get; }

        public T Value
        {
            get { Renew(); return m_Value; }
            set { Renew(); m_Value = value; }
        }

        void Renew()
        {
            int now = Scopes.Generation(Scope);
            if (now == m_Generation) return;
            m_Generation = now;
            m_Value = m_Make != null ? m_Make() : default;
        }
    }
}
