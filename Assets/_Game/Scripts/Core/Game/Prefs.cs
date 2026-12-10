using UnityEngine;

namespace Stealth
{
    /// <summary>
    /// The saved layer for this computer's own choices — what outlives the game besides the camp (<c>MetaSave</c>): the
    /// settings, the keys, the language, the voice chat, the people's looks, this window's network id. The only door to
    /// PlayerPrefs (DependencyTests.SavedStateGoesThroughTheSavedLayer), so everything saved reads from its callers.
    /// </summary>
    public static class Prefs
    {
        public static bool HasKey(string key) => PlayerPrefs.HasKey(key);
        public static int GetInt(string key, int fallback = 0) => PlayerPrefs.GetInt(key, fallback);
        public static float GetFloat(string key, float fallback = 0f) => PlayerPrefs.GetFloat(key, fallback);
        public static string GetString(string key, string fallback = "") => PlayerPrefs.GetString(key, fallback);
        public static void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public static void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
        public static void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
        public static void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        /// <summary>To disk now (otherwise Unity writes on quitting).</summary>
        public static void Save() => PlayerPrefs.Save();
    }
}
