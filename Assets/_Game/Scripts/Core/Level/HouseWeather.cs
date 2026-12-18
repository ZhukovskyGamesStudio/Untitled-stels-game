using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The time a house is visited at: what stands in the sky over the gas.</summary>
    public enum DayTime
    {
        Night = 0,
        Day = 1,
    }

    /// <summary>How often a house is found by day (Level → Weather). Every peer draws the same from the house's seed.</summary>
    [System.Serializable]
    public class WeatherSettings
    {
        [Range(0f, 1f), Tooltip("Share of the houses visited by day (the rest by night). The gas lies round the house at both.")]
        [SerializeField] internal float DayChance = 0.5f;
        [Tooltip("The moon's height over the horizon by night, degrees (least, most): drawn per house. Low reaches deep into the rooms through the windows; robots count it the same way")]
        [SerializeField] internal Vector2 NightElevation = new(15f, 28f);
        [Tooltip("The sun's height over the horizon by day, degrees (least, most): drawn per house")]
        [SerializeField] internal Vector2 DayElevation = new(15f, 28f);
    }

    /// <summary>
    /// The weather of a house (pure): day or night, drawn from the house's seed in a stream of its own
    /// (<see cref="RandomChannel.Weather"/>), so nothing else of the house moves with it. What a time looks like is the
    /// style's (<see cref="Stealth.Configs.StyleSky"/>); the gas is there at both.
    /// </summary>
    public static class HouseWeather
    {
        /// <summary>The time the house of <paramref name="houseSeed"/> is visited at.</summary>
        public static DayTime Of(int houseSeed, WeatherSettings settings = null)
        {
            settings ??= s_Default;
            if (settings.DayChance <= 0f) return DayTime.Night;
            if (settings.DayChance >= 1f) return DayTime.Day;
            double roll = new System.Random(LevelRandom.Mix(houseSeed, (int)RandomChannel.Weather, 0)).NextDouble();
            return roll < settings.DayChance ? DayTime.Day : DayTime.Night;
        }

        /// <summary>
        /// Where the light in the sky stands over the house of <paramref name="houseSeed"/> at <paramref name="time"/>: its
        /// height in the settings' range for that time and any compass bearing, from a stream of the weather channel of its
        /// own (the time's draw does not move). The rotation of a directional light shining from there.
        /// </summary>
        public static Quaternion SkyRotation(int houseSeed, DayTime time, WeatherSettings settings = null)
        {
            settings ??= s_Default;
            var rng = new System.Random(LevelRandom.Mix(houseSeed, (int)RandomChannel.Weather, SkyStream));
            var range = time == DayTime.Day ? settings.DayElevation : settings.NightElevation;
            float lo = Mathf.Clamp(Mathf.Min(range.x, range.y), 1f, 89f), hi = Mathf.Clamp(Mathf.Max(range.x, range.y), 1f, 89f);
            float pitch = lo + (float)rng.NextDouble() * (hi - lo);
            float yaw = (float)rng.NextDouble() * 360f;
            return Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>The weather channel's stream for the sky's direction (the time is stream 0).</summary>
        const int SkyStream = 1;

        static readonly WeatherSettings s_Default = new();
    }
}
