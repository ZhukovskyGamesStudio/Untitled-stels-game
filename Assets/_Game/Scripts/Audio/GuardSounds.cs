using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// A guard's own voice loop, on every peer, by what it is doing (replicated state): a fast aggressive warble while it
    /// chases. Resting and walking its rounds have no loop (the guard's set leaves <see cref="Charging"/> and
    /// <see cref="Patrolling"/> empty: the play of 2026-12-17 — the robots' steady hums piled into a noise; a walking
    /// guard is heard by its feet). Fades between them; floors muffle it (<see cref="AudioDirector.Muffle"/>); silent while hacked.
    /// </summary>
    public class GuardSounds : MonoBehaviour
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        [SerializeField] internal AudioSource Source;
        [SerializeField] internal AudioClip Charging, Patrolling, Chasing;
        [Tooltip("Loudness of each, over the loops' volume.")]
        [SerializeField] internal float ChargingGain = 0.7f, PatrollingGain = 0.9f, ChasingGain = 1.4f;

        RobotController m_Robot;
        AudioClip m_Want;
        float m_Gain, m_Fade, m_NextMuffle, m_Muffle = 1f, m_Volume; // (the volume last given to the source: Start leaves it at 0)

        void Awake() => m_Robot = GetComponent<RobotController>();

        void Start()
        {
            if (Source == null) return;
            var mix = Tuning.Audio.Mix;
            Source.loop = true;
            Source.spatialBlend = 1f;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = mix.MinDistance * 0.5f;
            Source.maxDistance = mix.LoopMaxDistance * 1.4f;
            Source.dopplerLevel = 0f;
            Source.volume = 0f;
        }

        /// <summary>Which loop and how loud (pure): resting → charging; chasing or warned → chasing; otherwise walking about.</summary>
        public static (int clip, float gain) Pick(bool resting, RobotState state, bool hacked)
        {
            if (hacked) return (-1, 0f);
            if (resting) return (0, 1f);
            return state is RobotState.Chase or RobotState.Alerted ? (2, 1f) : (1, 1f);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("GuardSounds.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Source == null || m_Robot == null) return;
            var (clip, gain) = Pick(m_Robot.RestingShown, m_Robot.State, m_Robot.IsHacked);
            var want = clip switch { 0 => Charging, 1 => Patrolling, 2 => Chasing, _ => null };
            float g = clip switch { 0 => ChargingGain, 1 => PatrollingGain, 2 => ChasingGain, _ => 0f } * gain;
            if (want != m_Want) { m_Want = want; m_Gain = g; }
            // fade out the old loop, swap, fade the new one in
            float target = Source.clip == m_Want ? m_Gain : 0f;
            m_Fade = Mathf.MoveTowards(m_Fade, target, Time.deltaTime * 2.5f);
            if (Source.clip != m_Want && m_Fade <= 0.001f)
            {
                Source.clip = m_Want;
                if (m_Want != null) { Source.time = LevelRandom.Shared(RandomChannel.Audio).Range(0f, m_Want.length * 0.9f); Source.Play(); }
                else Source.Stop();
            }
            if (m_Fade <= 0f && m_Volume == 0f) return; // (silent, and the source knows it)
            if (Time.time >= m_NextMuffle)
            {
                m_NextMuffle = Time.time + 0.2f;
                m_Muffle = Sfx.Muffle(transform.position);
            }
            float volume = m_Fade * Tuning.Audio.Mix.Loops * m_Muffle;
            if (volume == m_Volume) return;
            m_Volume = volume;
            Source.volume = volume;
        }
    }
}
