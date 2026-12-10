using UnityEngine;

namespace Stealth.Player
{
    /// <summary>Per-machine player preferences (PlayerPrefs).</summary>
    public static class GameSettings
    {
        const string Prefix = "stealth.";

        public const float DefaultSensitivity = 0.1f;
        public const float DefaultFov = 75f;
        public const float DefaultVolume = 0.8f;
        public const float DefaultMusicVolume = 0.7f;

        public static float Sensitivity { get; set; } = DefaultSensitivity;
        public static float Fov { get; set; } = DefaultFov;
        public static bool InvertY { get; set; }
        public static bool HeadBob { get; set; } = true;
        public static bool CrouchToggle { get; set; }
        /// <summary>Master volume (0..1).</summary>
        public static float MasterVolume { get; set; } = DefaultVolume;
        /// <summary>Music volume (0..1), on top of the master volume.</summary>
        public static float MusicVolume { get; set; } = DefaultMusicVolume;
        /// <summary>How edges are smoothed (<see cref="SmoothingRules"/>).</summary>
        public static Smoothing Smoothing { get; set; } = SmoothingRules.Default;
        /// <summary>How big the textures are read (<see cref="TextureSizeRules"/>). Picture only.</summary>
        public static TextureSize TextureSize { get; set; } = TextureSizeRules.Default;
        /// <summary>The frame rate and the frame's time in a corner of the screen (<see cref="FrameMeter"/>).</summary>
        public static bool ShowFps { get; set; }
        /// <summary>Frames wait for the screen's refresh: no tearing.</summary>
        public static bool VSync { get; set; } = true;
        /// <summary>
        /// The room lamps' shadows of walls and furniture are drawn once and kept (Level.ShadowCache: ~1 ms of the GPU in a lit
        /// house, 2026-12-03); off — every lamp draws everything every frame. Picture only; shows from the next house.
        /// </summary>
        public static bool ShadowCache { get; set; } = true;
        /// <summary>How many room lamps have shadows at once (<see cref="LightSettingsRules"/>). Picture only.</summary>
        public static LightBudgetLevel LightBudget { get; set; } = LightSettingsRules.DefaultBudget;
        /// <summary>How far from the camera lamps are lit at all. Picture only.</summary>
        public static LightReach LightReach { get; set; } = LightSettingsRules.DefaultReach;
        /// <summary>Under an unlimited budget: only the lamps of rooms the camera sees (and its own) are lit.</summary>
        public static bool SeenRoomsOnly { get; set; } = true;

        static bool s_Loaded;

        public static void EnsureLoaded()
        {
            if (s_Loaded) return;
            s_Loaded = true;
            Load();
            Controls.Load();
        }

        // (the autopilot runs with the defaults, whatever the developer has set in his own game — DevFlags.DefaultSettings:
        // its pictures and timings are of the game as it ships, and the same from one day to the next)
        static float Float(string key, float fallback) => Stealth.Game.DevFlags.DefaultSettings ? fallback : PlayerPrefs.GetFloat(Prefix + key, fallback);
        static int Int(string key, int fallback) => Stealth.Game.DevFlags.DefaultSettings ? fallback : PlayerPrefs.GetInt(Prefix + key, fallback);

        public static void Load()
        {
            Sensitivity = Mathf.Clamp(Float("sens", DefaultSensitivity), 0.01f, 1f);
            Fov = Mathf.Clamp(Float("fov", DefaultFov), 60f, 100f);
            InvertY = Int("invertY", 0) == 1;
            HeadBob = Int("headBob", 1) == 1;
            CrouchToggle = Int("crouchToggle", 0) == 1;
            MasterVolume = Mathf.Clamp01(Float("volume", DefaultVolume));
            MusicVolume = Mathf.Clamp01(Float("music", DefaultMusicVolume));
            Smoothing = SmoothingRules.Clamp(Int("smoothing", (int)SmoothingRules.Default));
            VSync = Int("vsync", 1) == 1;
            ShadowCache = Int("shadowCache", 1) == 1;
            LightBudget = LightSettingsRules.ClampBudget(Int("lightBudget", (int)LightSettingsRules.DefaultBudget));
            LightReach = LightSettingsRules.ClampReach(Int("lightReach", (int)LightSettingsRules.DefaultReach));
            SeenRoomsOnly = Int("seenRoomsOnly", 1) == 1;
            ShowFps = Int("showFps", 0) == 1;
            TextureSize = TextureSizeRules.Clamp(Int("textureSize", (int)TextureSizeRules.Default));
        }

        public static void Save()
        {
            if (Stealth.Game.DevFlags.DefaultSettings) return; // (an autopilot run never writes over the developer's own settings)
            PlayerPrefs.SetFloat(Prefix + "sens", Sensitivity);
            PlayerPrefs.SetFloat(Prefix + "fov", Fov);
            PlayerPrefs.SetInt(Prefix + "invertY", InvertY ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "headBob", HeadBob ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "crouchToggle", CrouchToggle ? 1 : 0);
            PlayerPrefs.SetFloat(Prefix + "volume", MasterVolume);
            PlayerPrefs.SetFloat(Prefix + "music", MusicVolume);
            PlayerPrefs.SetInt(Prefix + "smoothing", (int)Smoothing);
            PlayerPrefs.SetInt(Prefix + "vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "shadowCache", ShadowCache ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "lightBudget", (int)LightBudget);
            PlayerPrefs.SetInt(Prefix + "lightReach", (int)LightReach);
            PlayerPrefs.SetInt(Prefix + "seenRoomsOnly", SeenRoomsOnly ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "showFps", ShowFps ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "textureSize", (int)TextureSize);
            Controls.Save();
            PlayerPrefs.Save();
        }

        public static void ResetToDefaults()
        {
            Sensitivity = DefaultSensitivity;
            Fov = DefaultFov;
            InvertY = false;
            HeadBob = true;
            CrouchToggle = false;
            MasterVolume = DefaultVolume;
            MusicVolume = DefaultMusicVolume;
            Smoothing = SmoothingRules.Default;
            VSync = true;
            ShadowCache = true;
            LightBudget = LightSettingsRules.DefaultBudget;
            LightReach = LightSettingsRules.DefaultReach;
            SeenRoomsOnly = true;
            ShowFps = false;
            TextureSize = TextureSizeRules.Default;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Sensitivity = DefaultSensitivity;
            Fov = DefaultFov;
            InvertY = default;
            HeadBob = true;
            CrouchToggle = default;
            MasterVolume = DefaultVolume;
            MusicVolume = DefaultMusicVolume;
            Smoothing = SmoothingRules.Default;
            TextureSize = TextureSizeRules.Default;
            ShowFps = default;
            VSync = true;
            ShadowCache = true;
            LightBudget = LightSettingsRules.DefaultBudget;
            LightReach = LightSettingsRules.DefaultReach;
            SeenRoomsOnly = true;
            s_Loaded = default;
        }
    }
}
