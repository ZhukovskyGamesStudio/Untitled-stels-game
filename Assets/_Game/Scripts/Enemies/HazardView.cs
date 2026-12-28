using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What a cloud left by a robot looks like (<see cref="Hazards"/>): smoke or gas. A prefab instantiated on every peer where
    /// the cloud is announced; it is as big as the cloud's radius, thins out and removes itself when the cloud is gone (by the
    /// shared clock).
    /// </summary>
    public class HazardView : MonoBehaviour
    {
        [Tooltip("What this prefab shows.")]
        public HazardKind Kind;
        [Tooltip("The cloud's particles (stopped a moment before the end so it thins out).")]
        [SerializeField] internal ParticleSystem Cloud;

        static readonly int s_CloudBase = Shader.PropertyToID("_CloudBase");
        static MaterialPropertyBlock s_Block;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Block = default;

        double m_Until;

        /// <summary>Every peer: show a patch of this radius until this server time.</summary>
        public void Show(float radius, double until)
        {
            m_Until = until;
            if (Cloud != null)
            {
                var shape = Cloud.shape;
                shape.radius = radius * 0.8f;
                // the floor the cloud lies on: its dome reaches under it, and a puff born there is lit as one over it
                // (the shader Stealth/Cloud lights a puff at its middle)
                if (Cloud.TryGetComponent<ParticleSystemRenderer>(out var puffs))
                {
                    s_Block ??= new MaterialPropertyBlock();
                    s_Block.SetFloat(s_CloudBase, transform.position.y);
                    puffs.SetPropertyBlock(s_Block);
                }
            }
            Update();
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("HazardView.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            double now = Session.ServerTime;
            if (now >= m_Until) { Destroy(gameObject); return; }
            if (Cloud != null && Cloud.isEmitting && m_Until - now < Cloud.main.startLifetime.constantMax) Cloud.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
