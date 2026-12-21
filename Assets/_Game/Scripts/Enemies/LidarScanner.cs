using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using Stealth.Configs;

namespace Stealth.Enemies
{
    /// <summary>Floor pole spinning a laser line at knee height. Crossing it raises an alarm — jump over it.</summary>
    public class LidarScanner : SecurityDevice
    {
        static readonly Unity.Profiling.ProfilerMarker s_TickMark = new("LidarScanner.Tick");
        protected override Unity.Profiling.ProfilerMarker TickMark => s_TickMark;

        /// <summary>No eye to glow (its laser line is what senses: no other glow).</summary>
        public override bool GlowEyes => false;
        /// <summary>Armed, tripped or hacked shows on its glowing parts (it neither sees nor hears: no light cast).</summary>
        public override float StateLine => 1.2f;

        [Tooltip("Tuning (LidarProfile) — a separate asset next to the prefab.")]
        [SerializeField] internal LidarProfile Profile;
        protected override DeviceProfile Device => Profile;
        [SerializeField] internal LineRenderer Line;
        [SerializeField] internal Transform Head;

        Vector3 Dir => ScanLine.Direction(Stealth.Game.Session.ServerTimeF, Profile.Speed, NetId * 53f);

        int m_Frame = -1;
        float m_Length;

        /// <summary>The line's length this frame (worked out once: on the host both the drawing and the sensing want it).</summary>
        float Length(Vector3 start, Vector3 dir)
        {
            if (m_Frame == Time.frameCount) return m_Length;
            m_Frame = Time.frameCount;
            return m_Length = Perception.BeamLength(start, dir, Profile.Range, transform);
        }

        protected override void TickLocal()
        {
            // Hacked: the head stops and the beam goes out.
            if (IsHacked)
            {
                if (Line != null) Line.enabled = false;
                return;
            }
            var d = Dir;
            if (Head != null) Head.localRotation = Quaternion.LookRotation(-d); // emitter on the model's -Y side → Unity +Z
            if (Line == null) return;
            var start = transform.position + Vector3.up * Profile.BeamHeight;
            // The beam stops at the first wall, furniture part or door leaf.
            float len = Length(start, d);
            Line.enabled = true;
            Line.SetPosition(0, start);
            Line.SetPosition(1, start + d * len);
        }

        protected override void TickServer()
        {
            var d = Dir;
            var start = transform.position + Vector3.up * Profile.BeamHeight;
            float len = Length(start, d);
            foreach (var p in PlayerController.All)
            {
                if (p.IsDown || !Perception.SameFloor(p.Position, transform.position)) continue;
                if (ScanLine.Above(p.Position.y, transform.position.y + Profile.BeamHeight)) continue; // jumped over
                if (ScanLine.Crosses(transform.position, d, len, false, p.Position)) { Trip(p); return; }
            }
            Forget();
        }
    }
}
