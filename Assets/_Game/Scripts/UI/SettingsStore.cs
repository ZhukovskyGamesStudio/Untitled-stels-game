using Stealth.Audio;
using Stealth.Player;

namespace Stealth.UI
{
    /// <summary>
    /// Reads and writes every choice of the settings menu at once (<see cref="SettingsValues"/>): the game's settings, the
    /// voice chat's, the language and the keys. A page changes them live (a slider is heard and felt as it moves); Apply
    /// saves them; Back puts the last applied ones back.
    /// </summary>
    public static class SettingsStore
    {
        /// <summary>What the game uses now.</summary>
        public static SettingsValues Capture() => new()
        {
            Sensitivity = GameSettings.Sensitivity,
            InvertY = GameSettings.InvertY,
            CrouchToggle = GameSettings.CrouchToggle,
            Keys = Controls.Copy(),
            Fov = GameSettings.Fov,
            HeadBob = GameSettings.HeadBob,
            Language = Loc.Language,
            MasterVolume = GameSettings.MasterVolume,
            MusicVolume = GameSettings.MusicVolume,
            VoiceMode = VoicePrefs.Mode,
            VoiceSensitivity = VoicePrefs.Sensitivity,
            VoiceVolume = VoicePrefs.Volume,
            NoiseSuppression = VoicePrefs.NoiseSuppression,
            VoiceDevice = VoicePrefs.Device,
            Smoothing = GameSettings.Smoothing,
            TextureSize = GameSettings.TextureSize,
            VSync = GameSettings.VSync,
            ShadowCache = GameSettings.ShadowCache,
            ShowFps = GameSettings.ShowFps,
            LightBudget = GameSettings.LightBudget,
            LightReach = GameSettings.LightReach,
            SeenRoomsOnly = GameSettings.SeenRoomsOnly,
        };

        /// <summary>What a new player starts with.</summary>
        public static SettingsValues Defaults() => new()
        {
            Sensitivity = GameSettings.DefaultSensitivity,
            InvertY = false,
            CrouchToggle = false,
            Keys = Controls.Defaults(),
            Fov = GameSettings.DefaultFov,
            HeadBob = true,
            Language = Loc.SystemDefault,
            MasterVolume = GameSettings.DefaultVolume,
            MusicVolume = GameSettings.DefaultMusicVolume,
            VoiceMode = VoicePrefs.DefaultMode,
            VoiceSensitivity = VoicePrefs.DefaultSensitivity,
            VoiceVolume = VoicePrefs.DefaultVolume,
            NoiseSuppression = VoicePrefs.DefaultSuppression,
            VoiceDevice = "",
            Smoothing = SmoothingRules.Default,
            TextureSize = TextureSizeRules.Default,
            VSync = true,
            ShadowCache = true,
            ShowFps = false,
            LightBudget = LightSettingsRules.DefaultBudget,
            LightReach = LightSettingsRules.DefaultReach,
            SeenRoomsOnly = true,
        };

        /// <summary>The game uses <paramref name="v"/> from now on (not saved: <see cref="Save"/>).</summary>
        public static void Use(SettingsValues v)
        {
            GameSettings.Sensitivity = v.Sensitivity;
            GameSettings.InvertY = v.InvertY;
            GameSettings.CrouchToggle = v.CrouchToggle;
            if (v.Keys != null) Controls.Restore(v.Keys);
            GameSettings.Fov = v.Fov;
            GameSettings.HeadBob = v.HeadBob;
            if (Loc.Language != v.Language) Loc.Use(v.Language, save: false);
            GameSettings.MasterVolume = v.MasterVolume;
            GameSettings.MusicVolume = v.MusicVolume;
            // (each voice choice is written only when it differs: a new device restarts the microphone)
            if (VoicePrefs.Mode != v.VoiceMode) VoicePrefs.Mode = v.VoiceMode;
            if (VoicePrefs.Sensitivity != v.VoiceSensitivity) VoicePrefs.Sensitivity = v.VoiceSensitivity;
            if (VoicePrefs.Volume != v.VoiceVolume) VoicePrefs.Volume = v.VoiceVolume;
            if (VoicePrefs.NoiseSuppression != v.NoiseSuppression) VoicePrefs.NoiseSuppression = v.NoiseSuppression;
            if (VoicePrefs.Device != (v.VoiceDevice ?? "")) VoicePrefs.Device = v.VoiceDevice;
            GameSettings.Smoothing = v.Smoothing;
            GameSettings.TextureSize = v.TextureSize;
            GameSettings.VSync = v.VSync;
            GameSettings.ShadowCache = v.ShadowCache;
            GameSettings.ShowFps = v.ShowFps;
            GameSettings.LightBudget = v.LightBudget;
            GameSettings.LightReach = v.LightReach;
            GameSettings.SeenRoomsOnly = v.SeenRoomsOnly;
        }

        /// <summary>Everything the game uses now, kept for the next start (the game's settings and keys, the language, the voice).</summary>
        public static void Save()
        {
            Loc.Use(Loc.Language); // (saved: a page switches it without saving)
            VoicePrefs.Save();
            GameSettings.Save();   // (with the keys, and PlayerPrefs written to disk)
        }
    }
}
