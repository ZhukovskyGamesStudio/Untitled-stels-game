using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using Stealth.Configs;

namespace Stealth.Enemies
{
    /// <summary>
    /// Robot vacuum riding the ceiling of its room upside down, bouncing off the walls. It projects a rotating laser fan
    /// down to the floor — a thin flat pyramid of light from the robot's lens, seen where it falls: a red strip over the floor, the
    /// walls and the furniture, and faintly in the air above it (<see cref="Field"/>; the user 2026-12-19: a bright sheet in the
    /// air was a solid wall; 2026-12-26: a strip alone does not show where it comes from). Each of its
    /// rays stops at the first thing it meets and never passes a wall. Touching the light with any part of the
    /// body raises an alarm (it is not a tripwire: jumping does not help). It never attacks.
    /// Keep out of its reach, slip past while it turns away, or hack it.
    /// </summary>
    public class CeilingVacuum : SecurityDevice
    {
        static readonly Unity.Profiling.ProfilerMarker s_TickMark = new("CeilingVacuum.Tick");
        protected override Unity.Profiling.ProfilerMarker TickMark => s_TickMark;

        /// <summary>No eye to glow (its laser fan is what senses: no other glow).</summary>
        public override bool GlowEyes => false;
        /// <summary>Armed, tripped or hacked shows on its glowing parts (it neither sees nor hears: no light cast).</summary>
        public override float StateLine => 1.2f;

        [Tooltip("Tuning (VacuumProfile) — a separate asset next to the prefab.")]
        [SerializeField] internal VacuumProfile Profile;
        protected override DeviceProfile Device => Profile;

        /// <summary>The fan starts this far under the robot's centre (its lens).</summary>
        const float LensDrop = 0.12f;

        /// <summary>Where the rays of either half stopped when last cast (<see cref="Cast"/>).</summary>
        readonly Vector2[] m_HalfA = new Vector2[ScanLine.FanRays], m_HalfB = new Vector2[ScanLine.FanRays];
        Vector3 m_RayApex, m_RayDir;

        Vector3 m_Min, m_Max, m_Dir;
        float m_FloorY;
        internal float FloorY => m_FloorY;
        // the body's own spin: Euler(180, y, 0) reads back as (0, y + 180, 180), so eulerAngles.y cannot carry it
        float m_Yaw;

        protected override Color IdleColor => new(1f, 0.3f, 0.3f);

        protected override void OnDeviceSpawned()
        {
            var c = TakeRoom();
            if (!IsServer) return;
            m_Dir = Quaternion.Euler(0, LevelRandom.Next(RandomChannel.Devices).Range(0f, 360f), 0) * Vector3.forward;
            transform.SetPositionAndRotation(new Vector3(c.x, CeilingY, c.z), Quaternion.Euler(180f, 0f, 0f));
        }

        /// <summary>A client's house stands only now: the floor its light falls on is known.</summary>
        protected override void OnHouseStands()
        {
            if (!IsServer) TakeRoom();
        }

        /// <summary>The room it sweeps, from the house; the middle of its floor.</summary>
        Vector3 TakeRoom()
        {
            var layout = ActiveLevel.Layout;
            var rect = layout != null ? layout.RoomRectAt(transform.position) : new Rect(transform.position.x - 5f, transform.position.z - 5f, 10f, 10f);
            var c = new Vector3(rect.center.x, layout != null ? LevelLayout.FloorY(LevelLayout.FloorOf(transform.position.y)) : transform.position.y, rect.center.y);
            m_FloorY = c.y;
            m_Min = new Vector3(rect.xMin + 0.8f, 0, rect.yMin + 0.8f);
            m_Max = new Vector3(Mathf.Max(rect.xMin + 0.8f, rect.xMax - 0.8f), 0, Mathf.Max(rect.yMin + 0.8f, rect.yMax - 0.8f));
            return c;
        }

        float CeilingY => m_FloorY + LevelMetrics.WallHeight - 0.05f;

        Vector3 ScanDir => ScanLine.Direction(Stealth.Game.Session.ServerTimeF, Profile.ScanSpeed, NetId * 37f);

        Vector3 Apex => transform.position + Vector3.down * LensDrop;

        /// <summary>
        /// Casts the rays of one half of the fan along <paramref name="dir"/> and writes where each stops (fan-plane points,
        /// see <see cref="ScanLine.FanRay"/>): the first wall, piece of furniture or door it meets, else the floor. Players
        /// and robots do not stop the light (<see cref="Perception.FieldMask"/>, as in its picture).
        /// </summary>
        void CastHalf(Vector3 apex, Vector3 dir, Vector2[] half)
        {
            float span = apex.y - (m_FloorY + 0.01f);
            for (int i = 0; i < half.Length; i++)
            {
                var r = ScanLine.FanRay(i, half.Length, Profile.HalfLength, span, out float length);
                var world = dir * r.x + Vector3.up * r.y;
                float stop = Physics.Raycast(apex, world, out var hit, length, Perception.FieldMask, QueryTriggerInteraction.Ignore) ? hit.distance : length;
                half[i] = r * stop;
            }
        }

        // From the shared clock so every peer agrees; the server's check is cast from the same place.
        protected override void TickLocal() => Sweep(ScanDir);

        /// <summary>The fan lies along <paramref name="dir"/> this frame, from where the lens is now.</summary>
        public void Sweep(Vector3 dir)
        {
            m_RayApex = Apex;
            m_RayDir = dir;
        }

        /// <summary>
        /// The rays of this frame's fan, the half <paramref name="ahead"/> (along its direction) or the other one: cast only
        /// when a player stands in their sheet — the light itself is drawn from the zone's own map (<see cref="Field"/>).
        /// </summary>
        internal Vector2[] Cast(bool ahead)
        {
            var half = ahead ? m_HalfA : m_HalfB;
            CastHalf(m_RayApex, ahead ? m_RayDir : -m_RayDir, half);
            return half;
        }

        /// <summary>Its light as it lies on the room, from where this frame's rays are cast: what is lit is what catches.</summary>
        public override bool Field(out FieldView field)
        {
            field = default;
            if (IsHacked || Profile == null || m_RayDir.sqrMagnitude < 0.5f) return false;
            float span = Mathf.Max(0.1f, m_RayApex.y - m_FloorY), reach = Profile.HalfLength;
            field = FieldView.Wedge(m_RayApex, m_RayDir, 2f * Mathf.Atan2(reach, span) * Mathf.Rad2Deg,
                Mathf.Sqrt(span * span + reach * reach) + 0.05f, Profile.Thickness * 0.5f / span, SecurityPalette.Laser);
            return true;
        }

        /// <summary>
        /// Bounces the body around the ceiling and spins it.
        /// </summary>
        public void Drift(float dt)
        {
            var p = transform.position + m_Dir * Profile.Speed * dt;
            if (p.x < m_Min.x || p.x > m_Max.x) { m_Dir.x = -m_Dir.x; p.x = Mathf.Clamp(p.x, m_Min.x, m_Max.x); }
            if (p.z < m_Min.z || p.z > m_Max.z) { m_Dir.z = -m_Dir.z; p.z = Mathf.Clamp(p.z, m_Min.z, m_Max.z); }
            p.y = CeilingY;
            m_Yaw = Mathf.Repeat(m_Yaw + 40f * dt, 360f);
            transform.SetPositionAndRotation(p, Quaternion.Euler(180f, m_Yaw, 0f));
        }

        protected override void TickServer()
        {
            Drift(Time.deltaTime);

            // this frame's fan as TickLocal laid it (it runs first on every peer, the server too)
            bool aheadCast = false, behindCast = false;
            foreach (var pl in PlayerController.All)
            {
                if (pl.IsDown || LevelLayout.FloorOf(pl.Position.y) != LevelLayout.FloorOf(m_FloorY + 0.1f)) continue;
                if (!ScanLine.InFanSheet(m_RayApex, m_RayDir, Profile.HalfLength, pl.Position, out bool ahead)) continue;
                if (ahead ? !aheadCast : !behindCast) Cast(ahead);
                if (ahead) aheadCast = true;
                else behindCast = true;
                if (ScanLine.FanTouches(m_RayApex, m_RayDir, m_HalfA, m_HalfB, pl.Position, pl.Height)) { Trip(pl); return; }
            }
            Forget();
        }
    }
}
