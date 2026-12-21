using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// An electrical fire (prefab FX/ElectricFire): what is left of a charging dock or an overload terminal after the
    /// overflow — a burst of sparks, flames licking out of it with more sparks spitting now and then, a flickering orange
    /// light, then the flames die and smoke goes on a little. Visual only, every peer (the overflow is replicated:
    /// <see cref="OpenKeys.Overload"/>); made with <see cref="Ignite"/> as a child of what burns, gone with the house.
    /// </summary>
    public class ElectricFire : MonoBehaviour
    {
        [Tooltip("The first burst and the later spits of sparks.")]
        [SerializeField] internal ParticleSystem Sparks;
        [Tooltip("The flames (looping while it burns).")]
        [SerializeField] internal ParticleSystem Flames;
        [Tooltip("The smoke (on a little after the flames).")]
        [SerializeField] internal ParticleSystem Smoke;
        [Tooltip("The fire's flickering light (no shadows, small).")]
        [SerializeField] internal Light Glow;

        float m_Start = -1f, m_Burn, m_NextSpit, m_Base;
        int m_Seed;

        /// <summary>Starts it here: it burns <paramref name="burnTime"/> seconds (<paramref name="seed"/>: its own flicker and spits).</summary>
        public void Ignite(float burnTime, int seed)
        {
            m_Start = Time.time;
            m_Burn = Mathf.Max(1f, burnTime);
            m_Seed = seed;
            m_NextSpit = m_Start + 0.6f + Frac(seed * 0.37f);
            if (Glow != null)
            {
                m_Base = m_Base > 0f ? m_Base : Glow.intensity;
                Glow.enabled = true;
            }
            if (Sparks != null) { Sparks.Clear(); Sparks.Play(); Sparks.Emit(60); }
            if (Flames != null) Flames.Play();
            if (Smoke != null) Smoke.Play();
        }

        /// <summary>How bright its light is at <paramref name="t"/> seconds of <paramref name="burn"/> (pure): a flash, a flicker, then out.</summary>
        public static float Brightness(float t, float burn, int seed)
        {
            if (t < 0f || t > burn) return 0f;
            float flash = Mathf.Clamp01(1f - t / 0.35f) * 2.5f;
            float flicker = 0.65f + 0.35f * Mathf.PerlinNoise(t * 9f, seed * 0.13f);
            float dying = Mathf.Clamp01((burn - t) / (burn * 0.3f));
            return flash + flicker * dying;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("ElectricFire.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (m_Start < 0f) return;
            float t = Time.time - m_Start;
            if (Glow != null)
            {
                float k = Brightness(t, m_Burn, m_Seed);
                Glow.intensity = m_Base * k;
                if (k <= 0f) Glow.enabled = false;
            }
            if (t < m_Burn && Time.time >= m_NextSpit && Sparks != null)
            {
                Sparks.Emit(12 + (int)(Frac(m_NextSpit * 1.7f + m_Seed) * 20f));
                m_NextSpit = Time.time + 0.5f + 2.2f * Frac(m_NextSpit * 0.91f + m_Seed * 0.21f);
            }
            if (t >= m_Burn && Flames != null && Flames.isEmitting) Flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (t >= m_Burn + 6f && Smoke != null && Smoke.isEmitting) Smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (t >= m_Burn + 14f) { m_Start = -1f; enabled = false; }
        }
    }
}
