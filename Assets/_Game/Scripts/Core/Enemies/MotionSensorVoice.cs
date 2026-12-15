using Stealth.Game;

namespace Stealth.Enemies
{
    /// <summary>
    /// The ceiling motion sensor's two spoken lines (robots.csv, voice.motion.*) and the clip of each in a language
    /// (its sound set SensorMotionSounds.asset, made by Tools/Audio/generate_voices.py): <c>voice.motion.scan</c> → <c>sensor_motion_scan_ru</c>.
    /// </summary>
    public static class MotionSensorVoice
    {
        public const string Scan = "voice.motion.scan", Intruders = "voice.motion.intruders";

        /// <summary>The line it says for an act of its sequence, null for none.</summary>
        public static string LineOf(MotionPhase from, MotionPhase to) =>
            from == to ? null : to == MotionPhase.Scanning ? Scan : to == MotionPhase.Intruder ? Intruders : null;

        public static string ClipName(string key, Language language) =>
            "sensor_" + (key.StartsWith("voice.") ? key.Substring(6) : key).Replace('.', '_') + (language == Language.Ru ? "_ru" : "_en");
    }
}
