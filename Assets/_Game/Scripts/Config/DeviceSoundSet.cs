using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How a device sounds: its motor and the lines it says aloud. One part of a <see cref="DeviceDefinition"/>. A line is
    /// found by its clip's name (a clip per line and language, e.g. <c>sensor_motion_scan_en</c>); an empty motor is silence.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Device/Sound Set", fileName = "DeviceSounds")]
    public class DeviceSoundSet : ScriptableObject
    {
        [Header("Motor")]
        [Tooltip("The motor's hum, looped on the device; none for a silent one.")]
        [SerializeField] internal AudioClip Motor;
        [SerializeField] internal float MotorPitch = 1f;

        [Header("Voice lines")]
        [Tooltip("The lines it says, a clip per line and language (found by the clip's name).")]
        [SerializeField] internal AudioClip[] Lines = new AudioClip[0];

        /// <summary>The clip named so, or null.</summary>
        public AudioClip Line(string clipName)
        {
            if (Lines == null) return null;
            foreach (var c in Lines) if (c != null && c.name == clipName) return c;
            return null;
        }
    }
}
