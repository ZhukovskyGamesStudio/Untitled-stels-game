using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// Proximity voice chat (Stealth.Audio.Voice*): the microphone chain (noise suppression, gain, gate), the codec, the
    /// jitter buffer, how voices sound in the house (distance, walls, rooms) and how loud they are for the robots.
    /// The player's own choices (mode, push-to-talk, sensitivity, volume) are in <see cref="Stealth.Audio.VoicePrefs"/>.
    /// </summary>
    [Serializable]
    public class VoiceSettings
    {
        [Header("Codec")]
        [Tooltip("Opus bitrate, bits per second (24000 = clear speech, 32000 = near studio, 48000 = music).")]
        public int Bitrate = 32000;
        [Tooltip("Expected packet loss, % (Opus adds that much redundancy so a lost packet is rebuilt from the next).")]
        public int PacketLoss = 10;

        [Header("Microphone")]
        [Tooltip("Voice activation: the gate opens when the denoiser's voice probability is at least this.")]
        public float VoiceProbability = 0.55f;
        [Tooltip("Voice activation: and the frame is at least this loud (dBFS) at sensitivity 0.5 (the player's slider moves it ±20 dB).")]
        [SerializeField] internal float GateDb = -48f;
        [Tooltip("Seconds the gate stays open after the last voiced frame (so word endings are not cut).")]
        [SerializeField] internal float Hangover = 0.4f;
        [Tooltip("Automatic gain: the level speech is brought to (dBFS).")]
        [SerializeField] internal float TargetDb = -20f;
        [Tooltip("Automatic gain never boosts more than this (dB): a quiet voice stays a bit quieter than a loud one.")]
        [SerializeField] internal float MaxGainDb = 15f;
        [Tooltip("Automatic gain never cuts more than this (dB).")]
        [SerializeField] internal float MaxCutDb = 12f;
        [Tooltip("Seconds for the gain to rise / to fall by most of the way.")]
        [SerializeField] internal float GainRise = 1.2f, GainFall = 0.15f;

        [Header("Network")]
        [Tooltip("Frames (20 ms each) the listener collects before a voice starts playing: the cushion against network jitter (it grows by itself on a jittery connection).")]
        public int JitterFrames = 3;
        [Tooltip("More frames than this buffered: the oldest are dropped to catch up.")]
        public int JitterMax = 12;
        [Tooltip("The cushion grows by at most this many frames on a jittery connection (one per late packet)...")]
        public int JitterGrow = 4;
        [Tooltip("...and shrinks by one after this many seconds without a late packet.")]
        public float JitterCalm = 8f;

        [Header("Heard backwards (after the nurse's sedative)")]
        [Tooltip("What a teammate says is turned round when they pause for this long, seconds...")]
        public float BackwardsPause = 0.3f;
        [Tooltip("...or have gone on this long without a pause, seconds (5 at most). The listener hears each phrase this much late.")]
        public float BackwardsPhrase = 2.5f;

        [Header("In the world")]
        public float Volume = 1f;
        [Tooltip("About full volume closer than this (m); the fade bends in smoothly around it.")]
        public float MinDistance = 3f;
        [Tooltip("Silent further than this (m).")]
        public float MaxDistance = 120f;
        [Tooltip("How fast a voice gets quieter with distance: far away gain ≈ (MinDistance / distance) ^ this (1 = inverse distance, real life; lower = carries further).")]
        [SerializeField] internal float Rolloff = 0.55f;
        [Tooltip("Share of MaxDistance from which the voice eases out to silence (a smooth S, no edge).")]
        [SerializeField] internal float FadeFrom = 0.45f;
        [Tooltip("Seconds a voice takes to follow a change of loudness or muffling (stepping behind a wall, a door closing): it glides, never jumps.")]
        public float Smoothing = 0.12f;
        [Tooltip("Low-pass cutoff (Hz) of a voice behind one wall: duller, but the words still understood (a closed door — a little more open, each further wall — half).")]
        [SerializeField] internal float WallCutoff = 4500f;
        [Tooltip("Share of volume left behind one wall (each further wall takes this share again).")]
        [SerializeField] internal float WallVolume = 0.75f;
        [Tooltip("The dullest a voice gets however many walls (Hz): it comes through as a murmur.")]
        [SerializeField] internal float BlockedCutoff = 900f;
        [Tooltip("The least share of volume left however many walls.")]
        [SerializeField] internal float BlockedVolume = 0.18f;
        [Tooltip("How strongly rooms ring: 0 dry everywhere, 1 as designed, more = cathedral.")]
        public float Reverb = 1f;
        [Tooltip("Seconds between the acoustic checks of a voice (walls, rooms).")]
        public float AcousticsEvery = 0.1f;

        [Header("Robots hear it")]
        [Tooltip("Noise radius (m) of a whisper (raw microphone level at WhisperDb, before gain).")]
        [SerializeField] internal float WhisperRadius = 2f;
        [Tooltip("Noise radius (m) of normal speech at SpeechDb.")]
        [SerializeField] internal float SpeechRadius = 8f;
        [Tooltip("Noise radius (m) of a shout at ShoutDb and above.")]
        [SerializeField] internal float ShoutRadius = 20f;
        [Tooltip("Raw microphone levels (dBFS) of a whisper, speech, a shout (after noise suppression, before gain).")]
        public float WhisperDb = -42f;
        [SerializeField] internal float SpeechDb = -26f, ShoutDb = -10f;
        [Tooltip("Seconds between the noises a talking player makes for the robots.")]
        public float NoiseEvery = 0.25f;
    }
}
