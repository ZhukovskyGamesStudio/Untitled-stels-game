using System.Collections.Generic;
using Stealth.Level;

namespace Stealth.Player
{
    /// <summary>
    /// Clothes found in the run (the conspiracy theorist's room, <see cref="ConspiracyRoom"/>): they are not in the look
    /// editor's lists until a player has taken them once, then for good — kept on this computer (<see cref="Prefs"/>), for the
    /// player's account, whatever the run. Everybody in the team who is in the house when they are taken gets them.
    /// </summary>
    public static class ClothesUnlocks
    {
        /// <summary>The clothes that are found, not given: wardrobe items (human.py ITEMS) — three tops, two pairs of trousers.</summary>
        public static readonly string[] Found = { "parka", "tracksuit", "trench", "shorts", "overalls" };

        const string Key = "clothes.unlocked";

        /// <summary>An item the look editor may offer: any of the base ones, or one found already.</summary>
        public static bool Wearable(string item) => string.IsNullOrEmpty(item) || System.Array.IndexOf(Found, item) < 0 || Unlocked().Contains(item);

        /// <summary>The found items unlocked on this computer.</summary>
        public static HashSet<string> Unlocked() => Parse(Prefs.GetString(Key, ""));

        /// <summary>Unlocks an item for good; true if it was locked.</summary>
        public static bool Unlock(string item)
        {
            var set = Unlocked();
            if (string.IsNullOrEmpty(item) || !set.Add(item)) return false;
            Prefs.SetString(Key, Format(set));
            Prefs.Save();
            return true;
        }

        /// <summary>The comma list as a set (unknown names dropped).</summary>
        public static HashSet<string> Parse(string list)
        {
            var set = new HashSet<string>();
            if (string.IsNullOrEmpty(list)) return set;
            foreach (var s in list.Split(','))
                if (System.Array.IndexOf(Found, s.Trim()) >= 0) set.Add(s.Trim());
            return set;
        }

        /// <summary>The set as a comma list, in the order of <see cref="Found"/>.</summary>
        public static string Format(HashSet<string> set)
        {
            var parts = new List<string>();
            foreach (var f in Found) if (set.Contains(f)) parts.Add(f);
            return string.Join(",", parts);
        }

        /// <summary>The clothes hanging in this house's conspiracy room (from its seed), or null when it has none.</summary>
        public static string ItemOf(LevelLayout l) =>
            l == null || l.Objective != ObjectiveKind.Conspiracy ? null : Found[(int)((uint)LevelRandom.Mix(l.Seed, Salt.ConspiracyNotes, 3) % (uint)Found.Length)];

        /// <summary>Whether an item is a top (else trousers): which shape hangs.</summary>
        public static bool IsTop(string item) => HumanLookRules.WearSlotOf(item) == 0 || item is "parka" or "tracksuit" or "trench";
    }
}
