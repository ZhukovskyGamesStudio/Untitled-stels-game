using System;
using Stealth.Audio;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// How a robot's spoken lines carry (the nurse's: <see cref="RobotLineRules"/>, the guards', the motion sensor's): they sound from its mouth through the
    /// same walls and rooms as a player's voice (<see cref="VoiceAcoustics"/>, the walls' and rooms' numbers are
    /// <see cref="VoiceSettings"/>'), but fall off with distance as in real life — a voice that carries like a teammate's
    /// told nothing of where she was (the user, 2026-12-15: «no clear indication of distance and direction»).
    /// </summary>
    [Serializable]
    public class RobotVoiceSettings
    {
        [Tooltip("Loudness of robot lines (the Robots group's volume on top).")]
        [SerializeField] internal float Volume = 1f;
        [Tooltip("About full volume closer than this (m).")]
        [SerializeField] internal float MinDistance = 1.5f;
        [Tooltip("Silent further than this (m).")]
        [SerializeField] internal float MaxDistance = 40f;
        [Tooltip("How fast a line gets quieter with distance: far away gain ≈ (MinDistance / distance) ^ this (1 = inverse distance, real life).")]
        [SerializeField] internal float Rolloff = 1f;
        [Tooltip("Share of MaxDistance from which the line eases out to silence.")]
        [SerializeField] internal float FadeFrom = 0.6f;

        [Tooltip("How many times louder than that an announcement is (the guards' and devices' «Intruder detected», «scanning»): it must reach across a hall.")]
        public float Announce = 2.5f;

        /// <summary>Its volume at this distance from the listener, before walls.</summary>
        public float Gain(float distance) => Volume * VoiceAcoustics.DistanceGain(distance, MinDistance, MaxDistance, Rolloff, FadeFrom);
    }
}
