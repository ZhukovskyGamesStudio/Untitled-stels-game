using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>Sound mix (Data/Config/Audio.asset). The clips themselves are in Data/SoundBank.asset.</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Audio", fileName = "Audio")]
    public class AudioConfig : ScriptableObject
    {
        [SerializeField] internal AudioMix Mix = new();
        public VoiceSettings Voice = new();
        public RadioSettings Radio = new();
        [Tooltip("How robots' spoken lines carry: their distance fade (walls and rooms as players' voices).")]
        [SerializeField] internal RobotVoiceSettings RobotVoice = new();
    }
}
