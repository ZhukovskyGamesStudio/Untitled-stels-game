using System;
using Stealth.Audio;

namespace Stealth.Player
{
    /// <summary>The pages of the settings menu: each holds its own choices and its own Default, Apply and Back.</summary>
    public enum SettingsTab { Audio, Controls, Gameplay, Graphics }

    /// <summary>
    /// Every choice of the settings menu at one moment: the game's (<see cref="GameSettings"/>), the voice chat's
    /// (<see cref="VoicePrefs"/>), the language and the keys. The menu keeps the last applied one and compares it with what
    /// the page shows now.
    /// </summary>
    public struct SettingsValues
    {
        // controls
        public float Sensitivity;
        public bool InvertY, CrouchToggle;
        public KeyBinding[] Keys;
        // gameplay
        public float Fov;
        public bool HeadBob;
        public Language Language;
        // audio
        public float MasterVolume, MusicVolume;
        public VoiceMode VoiceMode;
        public float VoiceSensitivity, VoiceVolume;
        public bool NoiseSuppression;
        public string VoiceDevice;
        // graphics
        public Smoothing Smoothing;
        public TextureSize TextureSize;
        public bool VSync, ShadowCache, ShowFps;
        public LightBudgetLevel LightBudget;
        public LightReach LightReach;
        public bool SeenRoomsOnly;
    }

    /// <summary>
    /// What a settings page owns: which choices its Default puts back (the other pages' stay as they are) and whether it has
    /// changes not yet applied (its Apply is active only then; Back without Apply puts the page back as it was).
    /// </summary>
    public static class SettingsRules
    {
        /// <summary>The pages in the order of the settings menu.</summary>
        public static readonly SettingsTab[] Tabs = { SettingsTab.Audio, SettingsTab.Controls, SettingsTab.Gameplay, SettingsTab.Graphics };

        /// <summary>The page's title (and its button in the settings menu).</summary>
        public static string TitleKey(SettingsTab tab) => tab switch
        {
            SettingsTab.Audio => "menu.tab_audio",
            SettingsTab.Controls => "menu.tab_controls",
            SettingsTab.Gameplay => "menu.tab_gameplay",
            _ => "menu.tab_graphics",
        };

        /// <summary><paramref name="now"/> with the page's own choices taken from <paramref name="defaults"/>.</summary>
        public static SettingsValues Reset(SettingsTab tab, SettingsValues now, SettingsValues defaults)
        {
            var v = now;
            switch (tab)
            {
                case SettingsTab.Controls:
                    v.Sensitivity = defaults.Sensitivity;
                    v.InvertY = defaults.InvertY;
                    v.CrouchToggle = defaults.CrouchToggle;
                    v.Keys = defaults.Keys != null ? (KeyBinding[])defaults.Keys.Clone() : null;
                    break;
                case SettingsTab.Gameplay:
                    v.Fov = defaults.Fov;
                    v.HeadBob = defaults.HeadBob;
                    v.Language = defaults.Language;
                    break;
                case SettingsTab.Audio:
                    v.MasterVolume = defaults.MasterVolume;
                    v.MusicVolume = defaults.MusicVolume;
                    v.VoiceMode = defaults.VoiceMode;
                    v.VoiceSensitivity = defaults.VoiceSensitivity;
                    v.VoiceVolume = defaults.VoiceVolume;
                    v.NoiseSuppression = defaults.NoiseSuppression;
                    v.VoiceDevice = defaults.VoiceDevice;
                    break;
                case SettingsTab.Graphics:
                    v.Smoothing = defaults.Smoothing;
                    v.TextureSize = defaults.TextureSize;
                    v.VSync = defaults.VSync;
                    v.ShadowCache = defaults.ShadowCache;
                    v.ShowFps = defaults.ShowFps;
                    v.LightBudget = defaults.LightBudget;
                    v.LightReach = defaults.LightReach;
                    v.SeenRoomsOnly = defaults.SeenRoomsOnly;
                    break;
            }
            return v;
        }

        /// <summary>The page's choices differ between <paramref name="applied"/> and <paramref name="now"/>.</summary>
        public static bool Changed(SettingsTab tab, SettingsValues applied, SettingsValues now) => tab switch
        {
            SettingsTab.Controls => !Same(applied.Sensitivity, now.Sensitivity) || applied.InvertY != now.InvertY
                                    || applied.CrouchToggle != now.CrouchToggle || !SameKeys(applied.Keys, now.Keys),
            SettingsTab.Gameplay => !Same(applied.Fov, now.Fov) || applied.HeadBob != now.HeadBob || applied.Language != now.Language,
            SettingsTab.Audio => !Same(applied.MasterVolume, now.MasterVolume) || !Same(applied.MusicVolume, now.MusicVolume)
                                 || applied.VoiceMode != now.VoiceMode || !Same(applied.VoiceSensitivity, now.VoiceSensitivity)
                                 || !Same(applied.VoiceVolume, now.VoiceVolume) || applied.NoiseSuppression != now.NoiseSuppression
                                 || (applied.VoiceDevice ?? "") != (now.VoiceDevice ?? ""),
            _ => applied.Smoothing != now.Smoothing || applied.TextureSize != now.TextureSize || applied.VSync != now.VSync
                 || applied.ShadowCache != now.ShadowCache || applied.ShowFps != now.ShowFps
                 || applied.LightBudget != now.LightBudget || applied.LightReach != now.LightReach
                 || applied.SeenRoomsOnly != now.SeenRoomsOnly,
        };

        static bool Same(float a, float b) => Math.Abs(a - b) < 1e-4f;

        static bool SameKeys(KeyBinding[] a, KeyBinding[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (!a[i].Equals(b[i])) return false;
            return true;
        }
    }
}
