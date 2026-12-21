using Stealth.Level;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// A looping 3D sound on a prefab (a robot's wheels, a drone's rotor). The prefab holds the source and the clip;
    /// loudness and range come from the audio config. Starts at a random point so that two robots never sound in sync.
    /// A robot's loop sounds only while it moves (<see cref="FullSpeed"/>): nothing on a robot hums standing still —
    /// the play of 2026-12-17 heard the motors of a dozen idle robots overlapping into one noise.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class LoopSound : MonoBehaviour
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        [SerializeField] internal AudioSource Source;
        [Tooltip("Sounds only while it moves, full at this ground speed, m/s (AudioRules.MovingLoop: silent standing); 0 — all the time.")]
        [SerializeField] internal float FullSpeed;

        bool m_On = true;
        float m_NextMuffle;
        // a loop that sounds only while it moves (AudioRules.MovingLoop): its full speed, its smoothed speed, where it was
        float m_FullSpeed, m_Speed, m_Muffle = 1f, m_Pitch = 1f;
        Vector3 m_Was;
        bool m_HasWas;

        void Start()
        {
            var mix = Tuning.Audio.Mix;
            Source.loop = true;
            Source.spatialBlend = 1f;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = mix.MinDistance * 0.5f;
            Source.maxDistance = mix.LoopMaxDistance;
            Source.volume = mix.Loops;
            Source.dopplerLevel = 0f;
            if (FullSpeed > 0f && m_FullSpeed <= 0f) ByMotion(FullSpeed);
            if (Source.clip == null) return;
            Source.time = Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(0f, Source.clip.length * 0.95f);
            Source.Play();
        }

        /// <summary>
        /// Sounds only while it moves, full at <paramref name="fullSpeed"/> m/s, silent standing; 0 — all the time
        /// (a robot's sound set, <c>RobotSoundSet.MotorFullSpeed</c>).
        /// </summary>
        public void ByMotion(float fullSpeed)
        {
            m_FullSpeed = Mathf.Max(0f, fullSpeed);
            m_Pitch = Source != null ? Source.pitch : 1f; // (the sound set's own pitch, scaled by speed from here)
            m_HasWas = false;
            m_Speed = 0f;
        }

        /// <summary>It sounds only while it moves (silent standing).</summary>
        public bool OnlyMoving => m_FullSpeed > 0f || FullSpeed > 0f;

        /// <summary>Sounding now (not switched off).</summary>
        public bool On => m_On;

        /// <summary>Muted while switched off (a hacked robot: <see cref="Enemies.Detector"/> switches it).</summary>
        public void SetActive(bool on)
        {
            if (m_On == on) return;
            m_On = on;
            m_NextMuffle = 0f;
        }

        /// <summary>The floors between it and the listener muffle it (<see cref="AudioDirector.Muffle"/>).</summary>
        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("LoopSound.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (m_FullSpeed > 0f) { UpdateMoving(); return; }
            if (Time.time < m_NextMuffle) return;
            m_NextMuffle = Time.time + 0.2f;
            float muffle = Sfx.Muffle(transform.position);
            float target = m_On ? Tuning.Audio.Mix.Loops * muffle : 0f;
            if (!Mathf.Approximately(Source.volume, target)) Source.volume = target;
        }

        /// <summary>
        /// A loop heard only while it moves: its speed over the ground (every peer measures what it sees, smoothed so a
        /// replicated position's steps do not stutter it) sets the volume and the pitch every frame.
        /// </summary>
        void UpdateMoving()
        {
            float dt = Time.deltaTime;
            var p = transform.position;
            if (m_HasWas && dt > 0f)
            {
                var d = p - m_Was;
                d.y = 0f;
                // a jump of its position (spawned, snapped by the network, a hitch) is not speed: that frame is skipped
                if (d.magnitude <= Mathf.Max(MaxStep, m_FullSpeed * 2f * dt))
                    m_Speed = Mathf.Lerp(m_Speed, d.magnitude / dt, 1f - Mathf.Exp(-dt / SpeedSmoothing));
            }
            m_Was = p;
            m_HasWas = true;
            var (k, pitch) = AudioRules.MovingLoop(m_On ? m_Speed : 0f, m_FullSpeed);
            if (k > 0f && Time.time >= m_NextMuffle)
            {
                m_NextMuffle = Time.time + 0.2f;
                m_Muffle = Sfx.Muffle(p);
            }
            // (standing still it is silent, frame after frame: nothing to tell the source)
            float volume = k > 0f ? Tuning.Audio.Mix.Loops * m_Muffle * k : 0f;
            if (volume == m_SetVolume && (volume == 0f || pitch == m_SetPitch)) return;
            (m_SetVolume, m_SetPitch) = (volume, pitch);
            Source.volume = volume;
            Source.pitch = m_Pitch * pitch;
        }

        float m_SetVolume = -1f, m_SetPitch = -1f; // what the source was last told

        /// <summary>How quickly the heard speed follows the real one, seconds.</summary>
        const float SpeedSmoothing = 0.15f;

        /// <summary>A step of the position longer than this in one frame (and than twice full speed) is a jump, not a move, metres.</summary>
        const float MaxStep = 0.25f;
    }
}
