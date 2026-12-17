using Stealth.Configs;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// Where a talking robot's lines come from (a child of a robot made of parts, beside its voice loops): its own 3D
    /// source kept at the robot's head, the line's volume falling off with distance as in real life
    /// (<see cref="RobotVoiceSettings"/>) and the house acting on it as on a player's voice — duller and quieter through
    /// walls and slabs, ringing with the room she is in (<see cref="PlaceAcoustics"/>). Before, the nurse's lines played
    /// from the shared one-shots with a flat linear fade and nothing of the walls: «no clear indication of distance and
    /// direction» (the user, 2026-12-15). Hacked, it falls silent mid-line.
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
        [SerializeField] internal RobotController Robot;

        PlaceAcoustics m_Place;
        float m_NextAcoustics, m_Volume = 1f;
        // what the acoustics last measured, and the gain and muffling gliding towards it
        float m_TargetGain, m_TargetCutoff = 22000f, m_Gain, m_Cutoff = 22000f;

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
            return Tuning.Audio.RobotVoice.Gain(Vector3.Distance(mouth, ears)) * blocked * volume;
        }

        void Update()
        {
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
            m_TargetGain = Tuning.Audio.RobotVoice.Gain(Vector3.Distance(mouth, ears)) * blocked * m_Volume;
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
