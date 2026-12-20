using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using Stealth.Configs;

namespace Stealth.Enemies
{
    /// <summary>
    /// Robot vacuum riding the ceiling of its room upside down, bouncing off the walls. It projects a rotating laser fan
    /// down to the floor — a thin flat pyramid of light from the robot's lens, seen where it falls: a red strip over the floor, the
    /// walls and the furniture (<see cref="Field"/>; the user 2026-12-19: a sheet hanging in the air was a solid wall). Each of its
    /// rays stops at the first thing it meets and never passes a wall. Touching the light with any part of the
    /// body raises an alarm (it is not a tripwire: jumping does not help). It never attacks.
    /// Keep out of its reach, slip past while it turns away, or hack it.
    /// </summary>
    public class CeilingVacuum : SecurityDevice
    {
        /// <summary>No eye to glow (its laser fan is what senses: no other glow).</summary>
        public override bool GlowEyes => false;
        /// <summary>Armed, tripped or hacked shows on its glowing parts (it neither sees nor hears: no light cast).</summary>
        public override float StateLine => 1.2f;

        [Tooltip("Tuning (VacuumProfile) — a separate asset next to the prefab.")]
        [SerializeField] internal VacuumProfile Profile;
        protected override DeviceProfile Device => Profile;

        /// <summary>The fan starts this far under the robot's centre (its lens).</summary>
        const float LensDrop = 0.12f;

        /// <summary>Where the rays of either half stopped this frame (<see cref="ScanLine.FanRay"/>).</summary>
        internal readonly Vector2[] HalfA = new Vector2[ScanLine.FanRays], HalfB = new Vector2[ScanLine.FanRays];
        Vector3 m_RayApex, m_RayDir;
        static readonly RaycastHit[] s_Hits = new RaycastHit[64]; // a ray across a furnished room meets dozens of part colliders; a short buffer can drop the nearest

        Vector3 m_Min, m_Max, m_Dir;
        float m_FloorY;
        // the body's own spin: Euler(180, y, 0) reads back as (0, y + 180, 180), so eulerAngles.y cannot carry it
        float m_Yaw;

        protected override Color IdleColor => new(1f, 0.3f, 0.3f);

        protected override void OnDeviceSpawned()
        {
            var layout = ActiveLevel.Layout;
            var rect = layout != null ? layout.RoomRectAt(transform.position) : new Rect(transform.position.x - 5f, transform.position.z - 5f, 10f, 10f);
            var c = new Vector3(rect.center.x, layout != null ? LevelLayout.FloorY(LevelLayout.FloorOf(transform.position.y)) : transform.position.y, rect.center.y);
            m_FloorY = c.y;
            m_Min = new Vector3(rect.xMin + 0.8f, 0, rect.yMin + 0.8f);
            m_Max = new Vector3(Mathf.Max(rect.xMin + 0.8f, rect.xMax - 0.8f), 0, Mathf.Max(rect.yMin + 0.8f, rect.yMax - 0.8f));
            if (!IsServer) return;
            m_Dir = Quaternion.Euler(0, LevelRandom.Next(RandomChannel.Devices).Range(0f, 360f), 0) * Vector3.forward;
            transform.SetPositionAndRotation(new Vector3(c.x, CeilingY, c.z), Quaternion.Euler(180f, 0f, 0f));
        }

        float CeilingY => m_FloorY + LevelMetrics.WallHeight - 0.05f;

        Vector3 ScanDir => ScanLine.Direction(Stealth.Game.Session.ServerTimeF, Profile.ScanSpeed, NetId * 37f);

        Vector3 Apex => transform.position + Vector3.down * LensDrop;

        /// <summary>
        /// Casts the rays of one half of the fan along <paramref name="dir"/> and writes where each stops (fan-plane points,
        /// see <see cref="ScanLine.FanRay"/>): the first wall, piece of furniture or door it meets, else the floor. Players
        /// do not stop the light (it is drawn over them and catches them).
        /// </summary>
        void CastHalf(Vector3 apex, Vector3 dir, Vector2[] half)
        {
            float span = apex.y - (m_FloorY + 0.01f);
            for (int i = 0; i < half.Length; i++)
            {
                var r = ScanLine.FanRay(i, half.Length, Profile.HalfLength, span, out float length);
                var world = dir * r.x + Vector3.up * r.y;
                float stop = length;
                int n = Physics.RaycastNonAlloc(apex, world, s_Hits, length, Perception.SightMask, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    var h = s_Hits[k];
                    if (h.distance >= stop || h.collider is CharacterController || h.collider.transform.IsChildOf(transform)) continue;
                    stop = h.distance;
                }
                half[i] = r * stop;
            }
        }

        // From the shared clock so every peer agrees; the server's check uses the same rays.
        protected override void TickLocal() => Sweep(ScanDir);

        /// <summary>The fan along <paramref name="dir"/> this frame: its rays cast.</summary>
        public void Sweep(Vector3 dir)
        {
            var apex = Apex;
            CastHalf(apex, dir, HalfA);
            CastHalf(apex, -dir, HalfB);
            m_RayApex = apex;
            m_RayDir = dir;
        }

        /// <summary>Its light as it lies on the room, from where this frame's rays were cast: what is lit is what catches.</summary>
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

            // the rays cast this frame by TickLocal (it runs first on every peer, the server too)
            foreach (var pl in PlayerController.All)
            {
                if (pl.IsDown || LevelLayout.FloorOf(pl.Position.y) != LevelLayout.FloorOf(m_FloorY + 0.1f)) continue;
                if (ScanLine.FanTouches(m_RayApex, m_RayDir, HalfA, HalfB, pl.Position, pl.Height)) { Trip(pl); return; }
            }
            Forget();
        }
    }
}
