using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth
{
    /// <summary>
    /// The house's state as the scene's components read it (every peer: the server's, replicated): which doors, safes,
    /// drawers, crates, lights, grates… are open (<see cref="OpenKeys"/>), the lifts, the clock. The game sets it
    /// (<see cref="World.Set"/>); with no game (tests, a prefab in the editor) nothing is open.
    /// </summary>
    public interface IWorldState
    {
        bool IsOpened(int key);
        /// <summary>The keys that are open (it says which one changed: <see cref="World.Changed"/> is raised by it).</summary>
        IKeySet Opened { get; }
        /// <summary>The vault's lock panels the team has solved.</summary>
        int VaultSolved { get; }
        /// <summary>Remote hacks a hacking terminal has left.</summary>
        int TerminalCharges(int terminal);
        /// <summary>Where a lift of the house goes (its place in the plan's list).</summary>
        LiftState LiftAt(int lift);
        /// <summary>What has been typed on a code safe's keypad (the safe's index in the house's props).</summary>
        Items.CodeEntry SafeEntry(int safe);
        /// <summary>The shared clock (server time).</summary>
        double Now { get; }
    }

    /// <summary>The house's state the scene reads (<see cref="IWorldState"/>).</summary>
    public static class World
    {
        static readonly IWorldState s_Nothing = new Nothing();

        public static IWorldState State { get; private set; } = s_Nothing;

        public static void Set(IWorldState state)
        {
            state ??= s_Nothing;
            if (state == State) return;
            State.Opened.Changed -= Note;
            State = state;
            State.Opened.Changed += Note;
            // another state: what was open and what is open now
            s_Touched.UnionWith(s_Told);
            s_Touched.UnionWith(State.Opened);
        }

        static void Note(int key) => s_Touched.Add(key);

        /// <summary>
        /// A key of the state (<see cref="OpenKeys"/>) was opened, shut or switched: those who follow that key look at it now,
        /// and only now (no <c>Update</c> that asks every frame; nobody else in the house is told). Told once a frame at most
        /// (<see cref="Tell"/>), never in the middle of the server's work on the state. A thing of the house follows its keys
        /// with a <see cref="KeyWatch"/>.
        /// </summary>
        public static readonly KeySignal Changed = new();

        /// <summary>A lift (the key: its place in the plan's list) was called, sent or held (<see cref="IWorldState.LiftAt"/>).</summary>
        public static readonly KeySignal LiftChanged = new();

        /// <summary>Something was typed on a code safe's keypad, or it was wiped (the key: the safe's index, <see cref="IWorldState.SafeEntry"/>).</summary>
        public static readonly KeySignal EntryChanged = new();

        static readonly HashSet<int> s_Told = new();     // the keys open as it was last told
        static readonly HashSet<int> s_Touched = new();  // opened or shut since
        static readonly List<int> s_Changes = new();

        /// <summary>The game's frame begins: whoever follows a key that has changed since the last time hears of it.</summary>
        public static void Tell()
        {
            if (s_Touched.Count == 0) return;
            s_Changes.Clear();
            // (opened and shut again within the frame: nothing to tell)
            foreach (int key in s_Touched) if (State.IsOpened(key) ? s_Told.Add(key) : s_Told.Remove(key)) s_Changes.Add(key);
            s_Touched.Clear();
            foreach (int key in s_Changes) Changed.Raise(key);
        }

        /// <summary>The state goes away (the game is unbound): nothing is open again, if it still is that state.</summary>
        public static void Clear(IWorldState state)
        {
            if (State != state) return;
            Set(s_Nothing);
            Tell(); // (the game, which tells, is gone)
        }

        public static bool IsOpened(int key) => State.IsOpened(key);

        sealed class Nothing : IWorldState
        {
            public bool IsOpened(int key) => false;
            public IKeySet Opened { get; } = new KeySet();
            public int VaultSolved => 0;
            public int TerminalCharges(int terminal) => 0;
            public LiftState LiftAt(int lift) => LiftState.ParkedAt(0);
            public Items.CodeEntry SafeEntry(int safe) => default;
            public double Now => Time.timeAsDouble;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            State.Opened.Changed -= Note;
            State = s_Nothing;
            s_Told.Clear();
            s_Touched.Clear();
            s_Changes.Clear();
        }
    }
}
