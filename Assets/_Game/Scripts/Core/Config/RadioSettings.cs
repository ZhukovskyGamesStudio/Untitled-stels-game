using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// The players' radios (<see cref="Stealth.Audio.RadioRules"/>): how a voice fades and fills with static over distance
    /// (it is never lost), and how strong each radio's fault is.
    /// </summary>
    [Serializable]
    public class RadioSettings
    {
        [Header("Distance (every radio)")]
        [Tooltip("Up to about this far a voice over the radio is at its loudest, metres.")]
        [SerializeField] internal float NearDistance = 10f;
        [Tooltip("How fast it gets quieter further away: gain ≈ (NearDistance / distance) ^ this.")]
        [SerializeField] internal float Rolloff = 0.45f;
        [Tooltip("Its loudest, as a share of a voice right by the listener.")]
        [SerializeField] internal float Loudest = 0.8f;
        [Tooltip("It never gets quieter than this share, however far.")]
        [SerializeField] internal float Quietest = 0.22f;
        [Tooltip("Static begins to be heard from this far, metres, and is at its worst from this far.")]
        [SerializeField] internal float StaticFrom = 12f, StaticFull = 140f;
        [Tooltip("Loudness of the static at its worst (a voice's peaks are about 0.3): the words must still be made out.")]
        public float StaticLevel = 0.09f;
        [Tooltip("The radio's band: the highest frequency left near by, and at the worst reception, Hz.")]
        [SerializeField] internal float ClearCutoff = 9000f, WorstCutoff = 2600f;

        [Header("Drifting radio")]
        [Tooltip("The pitch wanders this many semitones down and up.")]
        [SerializeField] internal float DriftSemitones = 8f;
        [Tooltip("The speed wanders between 1 / (1 + this) and 1 + this.")]
        [SerializeField] internal float DriftSpeed = 0.25f;
        [Tooltip("Seconds of one slow swing from bass to helium and back.")]
        [SerializeField] internal float DriftPeriod = 26f;
        [Tooltip("A slowed voice falls behind by at most this many seconds, then goes on at its own speed.")]
        [SerializeField] internal float DriftBehind = 1.5f;

        [Header("Jamming radio")]
        [Tooltip("Share of the lines that get stuck before they are sent.")]
        [Range(0f, 1f)] [SerializeField] internal float JamChance = 0.35f;
        [Tooltip("Seconds a stuck line waits, least and most.")]
        [SerializeField] internal float JamMin = 1.5f, JamMax = 4.5f;
        [Tooltip("Share of the lines that are said once more.")]
        [Range(0f, 1f)] [SerializeField] internal float RepeatChance = 0.25f;
        [Tooltip("A line is over after this long a pause, or once it has gone on this long, seconds.")]
        [SerializeField] internal float LinePause = 0.25f, LineLongest = 6f;

        [Header("Dynamo radio")]
        [Tooltip("Seconds of talk one turn of the dynamo (a press of Space) gives.")]
        [SerializeField] internal float CrankSeconds = 0.55f;
        [Tooltip("Seconds of talk the dynamo holds at most.")]
        [SerializeField] internal float ChargeMost = 1.6f;

        [Header("Musical radio")]
        [Tooltip("Seconds of one beat of the melody (it moves on only while its player speaks).")]
        [SerializeField] internal float BeatSeconds = 0.34f;
    }
}
