using UnityEngine;

namespace Stealth.Player
{
    /// <summary>The player's person from the character editor, kept in the profile (PlayerPrefs) between games.</summary>
    public static class HumanLookPrefs
    {
        const string Key = "human_look";

        public static HumanLook Load() => HumanLookRules.Load(PlayerPrefs.GetString(Key, ""));

        public static void Save(HumanLook look)
        {
            PlayerPrefs.SetString(Key, HumanLookRules.Save(look));
            PlayerPrefs.Save();
        }
    }
}
