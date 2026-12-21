using Stealth.Configs;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// Where a robot's or a talking device's lines come from (a child of its prefab): its own 3D source kept at its head, the line's volume falling off with distance as in real life
    /// (<see cref="RobotVoiceSettings"/>) and the house acting on it as on a player's voice — duller and quieter through
    /// walls and slabs, ringing with the room it is in (<see cref="PlaceAcoustics"/>): its distance and direction are heard
    /// (the user, 2026-12-15). Hacked, it falls silent mid-line.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class RobotMouth : MonoBehaviour
    {
        [Tooltip("Plays the line (3D, flat rolloff: the gain is ours).")]
        [SerializeField] internal AudioSource Source;
        [Tooltip("Dulls the line behind walls.")]
        [SerializeField] internal AudioLowPassFilter LowPass;
        [Tooltip("Slap-back echo in tunnels.")]
        [SerializeField] internal AudioEchoFilter Echo;
        [Tooltip("The ring of the robot's room.")]
        [SerializeField] internal AudioReverbFilter Reverb;
        [SerializeField] internal Detector Robot;

        PlaceAcoustics m_Place;
        float m_NextAcoustics, m_Volume = 1f;
        // what the acoustics last measured, and the gain and muffling gliding towards it
        float m_TargetGain, m_TargetCutoff = 22000f, m_Gain, m_Cutoff = 22000f;

        /// <summary>Whose mouth it is.</summary>
        public Detector Speaker => Robot;

        /// <summary>Saying a line now.</summary>
        public bool Speaking => Source != null && Source.isPlaying;

        /// <summary>
        /// Says <paramref name="clip"/> (<paramref name="volume"/>: the Robots group's and the line's share); from its end
        /// when <paramref name="backwards"/> (a listener on the nurse's sedative). A line still playing is cut.
        /// </summary>
        public void Say(AudioClip clip, float pitch, float volume, bool backwards)
        {
            if (Source == null || clip == null) return;
            Source.Stop();
            Source.clip = clip;
            Source.pitch = backwards ? -Mathf.Abs(pitch) : Mathf.Abs(pitch);
            Source.timeSamples = backwards ? Mathf.Max(0, clip.samples - 1) : 0;
            m_Volume = volume;
            m_NextAcoustics = 0f;
            Place();
            Measure();
            m_Gain = m_TargetGain; // (the first word at once where it should be, not gliding up from silence)
            m_Cutoff = m_TargetCutoff;
            ApplyLevels();
            Source.Play();
        }

        /// <summary>How loud a line of this volume from here is at the player's ears now: its distance, and the walls between.</summary>
        internal float HeardAt(float volume)
        {
            Place();
            Vector3 mouth = transform.position, ears = AudioDirector.Ears;
            PlaceAcoustics.Through(mouth, ears, Tuning.Audio.Voice, out float blocked, out _);
            return Mathf.Clamp01(Tuning.Audio.RobotVoice.Gain(Vector3.Distance(mouth, ears)) * volume) * blocked;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("RobotMouth.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (!Speaking) return;
            if (Robot != null && Robot.IsHacked) { Source.Stop(); return; }
            Place();
            var s = Tuning.Audio.Voice;
            if (Time.unscaledTime >= m_NextAcoustics) Measure();
            float dt = Time.unscaledDeltaTime;
            m_Gain = VoiceAcoustics.Follow(m_Gain, m_TargetGain, dt, s.Smoothing);
            m_Cutoff = Mathf.Exp(VoiceAcoustics.Follow(Mathf.Log(m_Cutoff), Mathf.Log(m_TargetCutoff), dt, s.Smoothing));
            ApplyLevels();
        }

        /// <summary>At the robot's head (its point of view), wherever its body has it.</summary>
        void Place()
        {
            if (Robot != null) transform.position = Robot.Position;
        }

        void Measure()
        {
            var s = Tuning.Audio.Voice;
            m_NextAcoustics = Time.unscaledTime + s.AcousticsEvery;
            Vector3 mouth = transform.position, ears = AudioDirector.Ears;
            PlaceAcoustics.Through(mouth, ears, s, out float blocked, out float cutoff);
            m_TargetGain = Mathf.Clamp01(Tuning.Audio.RobotVoice.Gain(Vector3.Distance(mouth, ears)) * m_Volume) * blocked;
            m_TargetCutoff = Mathf.Clamp(cutoff, 10f, 22000f);
            m_Place ??= new PlaceAcoustics(Echo, Reverb);
            m_Place.Ring(mouth, s);
        }

        void ApplyLevels()
        {
            Source.volume = Mathf.Clamp01(m_Gain);
            if (LowPass != null) LowPass.cutoffFrequency = m_Cutoff;
        }
    }
}
