using Stealth.Game;

namespace Stealth.Enemies
{
    /// <summary>
    /// The ceiling motion sensor's spoken lines (robots.csv, voice.motion.*) and the clip of each in a language
    /// (its sound set SensorMotionSounds.asset, made by Tools/Audio/generate_voices.py): <c>voice.motion.scan</c> → <c>sensor_motion_scan_ru</c>.
    /// </summary>
    public static class MotionSensorVoice
    {
        public const string Scan = "voice.motion.scan", Intruders = "voice.motion.intruders",
            Verified = "voice.motion.verified", Clear = "voice.motion.clear";

        /// <summary>The line it says for an act of its sequence, null for none: every scan ends with its verdict said aloud.</summary>
        public static string LineOf(MotionPhase from, MotionPhase to) => from == to ? null : to switch
        {
            MotionPhase.Scanning => Scan,
            MotionPhase.Intruder => Intruders,
            MotionPhase.Verified => Verified,
            MotionPhase.Clear => Clear,
            _ => null,
        };

        public static string ClipName(string key, Language language) =>
            "sensor_" + (key.StartsWith("voice.") ? key.Substring(6) : key).Replace('.', '_') + (language == Language.Ru ? "_ru" : "_en");
    }
}
