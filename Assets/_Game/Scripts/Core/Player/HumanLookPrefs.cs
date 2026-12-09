using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The player's characters from the character editor (<see cref="HumanRoster"/>), kept in the profile (PlayerPrefs)
    /// between games; the current one goes into a game.
    /// </summary>
    public static class HumanLookPrefs
    {
        const string Key = "human_roster";
        /// <summary>The single look saved before there were several characters: becomes the first of them.</summary>
        const string OldKey = "human_look";

        /// <summary>The look of the character that plays (none made: the slot's person).</summary>
        public static HumanLook Load() => LoadRoster().CurrentLook;

        public static HumanRoster LoadRoster()
        {
            if (PlayerPrefs.HasKey(Key)) return HumanRoster.Load(PlayerPrefs.GetString(Key, ""));
            var roster = new HumanRoster();
            string old = PlayerPrefs.GetString(OldKey, "");
            if (!string.IsNullOrEmpty(old)) roster.Add(HumanLookRules.Load(old));
            return roster;
        }

        public static void Save(HumanRoster roster)
        {
            PlayerPrefs.SetString(Key, roster.Save());
            PlayerPrefs.Save();
        }
    }
}
