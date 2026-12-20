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
        /// <summary>All the keys that are open.</summary>
        IReadOnlyCollection<int> Opened { get; }
        /// <summary>Counts every change of what is open (<see cref="World.Changed"/> is raised by it).</summary>
        int OpenedVersion { get; }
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

        public static void Set(IWorldState state) => State = state ?? s_Nothing;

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

        static IWorldState s_ToldState;
        static int s_ToldVersion;
        static readonly HashSet<int> s_Told = new();     // the keys open as it was last told
        static readonly List<int> s_Changes = new();

        /// <summary>The game's frame begins: whoever follows a key that has changed since the last time hears of it.</summary>
        public static void Tell()
        {
            int version = State.OpenedVersion;
            if (s_ToldState == State && s_ToldVersion == version) return;
            s_ToldState = State;
            s_ToldVersion = version;
            s_Changes.Clear();
            foreach (int key in s_Told) if (!State.IsOpened(key)) s_Changes.Add(key);
            foreach (int key in s_Changes) s_Told.Remove(key);
            foreach (int key in State.Opened) if (s_Told.Add(key)) s_Changes.Add(key);
            foreach (int key in s_Changes) Changed.Raise(key);
        }

        /// <summary>The state goes away (the game is unbound): nothing is open again, if it still is that state.</summary>
        public static void Clear(IWorldState state)
        {
            if (State != state) return;
            State = s_Nothing;
            Tell(); // (the game, which tells, is gone)
        }

        public static bool IsOpened(int key) => State.IsOpened(key);

        sealed class Nothing : IWorldState
        {
            public bool IsOpened(int key) => false;
            public IReadOnlyCollection<int> Opened => System.Array.Empty<int>();
            public int OpenedVersion => 0;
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
            State = s_Nothing;
            s_ToldState = default;
            s_ToldVersion = default;
            s_Told.Clear();
            s_Changes.Clear();
        }
    }
}
