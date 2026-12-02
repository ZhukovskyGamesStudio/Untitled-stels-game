using System.Collections.Generic;
using Stealth.Items;
using Stealth.Player;

namespace Stealth.Game
{
    /// <summary>
    /// Code safes on the server: a key pressed on a safe's keypad (<see cref="Level.UseKind.SafeKey"/>, reach checked by
    /// <see cref="UseServer"/>) goes into its entry (<see cref="CodeLock.Press"/>); the right code and enter open it as a
    /// cracked dial does (<see cref="UnlockSafeServer"/>), a wrong one wipes the entry. The entries are replicated as they
    /// are (<see cref="SafeEntryWire"/>); every peer's keypad shows them (<see cref="SafeKeypad"/>). A new house starts them blank.
    /// </summary>
    public partial class GameManager
    {
        readonly Dictionary<int, CodeEntry> m_SafeEntries = new();

        /// <summary>Bumped on every change of the keypads' entries (the network twin resends them).</summary>
        public int SafeEntriesVersion { get; private set; }

        /// <summary>The entries for the wire, one int a safe (<see cref="CodeLock.Wire"/>).</summary>
        public IEnumerable<int> SafeEntryWire
        {
            get { foreach (var kv in m_SafeEntries) yield return CodeLock.Wire(kv.Key, kv.Value); }
        }

        public CodeEntry SafeEntry(int safe) => m_SafeEntries.TryGetValue(safe, out var e) ? e : default;

        /// <summary>Client: the server's entries.</summary>
        public void ApplySafeEntries(IEnumerable<int> wire)
        {
            m_SafeEntries.Clear();
            foreach (int w in wire)
            {
                var (safe, entry) = CodeLock.FromWire(w);
                m_SafeEntries[safe] = entry;
            }
            SafeEntriesVersion++;
        }

        /// <summary>Server: a new house (or run) — every keypad blank.</summary>
        void ClearSafeEntries()
        {
            if (m_SafeEntries.Count == 0) return;
            m_SafeEntries.Clear();
            SafeEntriesVersion++;
        }

        /// <summary>Server: a player pressed a key of a code safe's keypad (<paramref name="index"/>: <see cref="CodeLock.KeyIndex"/>).</summary>
        void SafeKeyServer(PlayerController player, int index)
        {
            if (Phase != RunPhase.Playing) return;
            var (safe, key) = CodeLock.OfKeyIndex(index);
            var box = SafeBox.Find(safe);
            if (box == null || !box.HasCode || IsOpened(OpenKeys.Safe(safe))) return;
            var entry = SafeEntry(safe);
            var result = CodeLock.Press(ref entry, key, box.Code);
            if (result == CodeLock.Result.Ignored) return;
            m_SafeEntries[safe] = entry;
            SafeEntriesVersion++;
            if (result == CodeLock.Result.Opened) UnlockSafeServer(player, box); // (the key's reach was checked: the dial's reach is from the safe's middle)
        }
    }
}
