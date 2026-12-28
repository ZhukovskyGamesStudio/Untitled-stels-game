using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// Code safes on the server: a key pressed on a safe's keypad (<see cref="Level.UseKind.SafeKey"/>, reach checked by
    /// <see cref="UseServer"/>) goes into its entry (<see cref="CodeLock.Press"/>); the right code and enter open it as a
    /// cracked dial does (<see cref="GameLocks.UnlockSafeServer"/>), a wrong one wipes the entry. The entries are replicated as they
    /// are (<see cref="SafeEntryWire"/>); every peer's keypad shows them (<see cref="SafeKeypad"/>). A new house starts them blank.
    /// </summary>
    public sealed class GameCodeSafes
    {
        readonly GameManager m_Game;

        internal GameCodeSafes(GameManager owner)
        {
            m_Game = owner;
        }

        internal readonly Dictionary<int, CodeEntry> SafeEntries = new();

        /// <summary>Client: the server's entries.</summary>
        public void ApplySafeEntries(IEnumerable<int> wire)
        {
            var was = new Dictionary<int, CodeEntry>(SafeEntries);
            SafeEntries.Clear();
            foreach (int w in wire)
            {
                var (safe, entry) = CodeLock.FromWire(w);
                SafeEntries[safe] = entry;
            }
            m_Game.SafeEntriesVersion++;
            foreach (int safe in was.Keys.Union(SafeEntries.Keys).ToArray())
                if (!was.TryGetValue(safe, out var entry) || !entry.Equals(m_Game.SafeEntry(safe))) World.EntryChanged.Raise(safe);
        }

        /// <summary>Server: a new house (or run) — every keypad blank.</summary>
        internal void ClearSafeEntries()
        {
            if (SafeEntries.Count == 0) return;
            var wiped = SafeEntries.Keys.ToArray();
            SafeEntries.Clear();
            m_Game.SafeEntriesVersion++;
            foreach (int safe in wiped) World.EntryChanged.Raise(safe);
        }

        /// <summary>Server: a player pressed a key of a code safe's keypad (<paramref name="index"/>: <see cref="CodeLock.KeyIndex"/>).</summary>
        internal void SafeKeyServer(PlayerController player, int index)
        {
            if (m_Game.Phase != RunPhase.Playing) return;
            var (safe, key) = CodeLock.OfKeyIndex(index);
            ICodePad pad = ConspiracyRoom.PartOf(safe) >= 0 ? HatchLock.Find(safe) : SafeBox.ByIndex(safe);
            if (pad == null || !pad.HasCode || m_Game.IsOpened(OpenKeys.Safe(safe))) return;
            var entry = m_Game.SafeEntry(safe);
            var result = CodeLock.Press(ref entry, key, pad.Code);
            if (result == CodeLock.Result.Ignored) return;
            SafeEntries[safe] = entry;
            m_Game.SafeEntriesVersion++;
            World.EntryChanged.Raise(safe);
            if (result == CodeLock.Result.Wrong) player.Noise.OnNoiseRequest(player.transform.position, Tuning.Items.Safes.WrongNoise); // (its clank: as loud as a wrong number on a dial)
            if (result != CodeLock.Result.Opened) return;
            if (pad is SafeBox box) m_Game.Locks.UnlockSafeServer(player, box); // (the key's reach was checked: the dial's reach is from the safe's middle)
            else
            {
                // a lock of the conspiracy hatch: open for good
                m_Game.OpenedKeys.Add(OpenKeys.Safe(safe));
            }
        }
    }
}
