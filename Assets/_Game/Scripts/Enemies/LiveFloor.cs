using Stealth.Audio;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A room's floor laid with sensors: they go on and off by a beat (<see cref="LiveFloorRules"/>, the house's shared clock), and
    /// while they are on whoever stands on the floor raises the alarm — climb onto the furniture and cross in dashes, or hack the
    /// control box on the wall, which is what this object is. The house's robots do not trip it. Off the house (the robot
    /// room) it lies on a square before the box.
    /// </summary>
    public class LiveFloor : SecurityDevice
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        static readonly Unity.Profiling.ProfilerMarker s_TickMark = new("LiveFloor.Tick");
        protected override Unity.Profiling.ProfilerMarker TickMark => s_TickMark;

        /// <summary>Half the square it covers off the house, metres.</summary>
        const float PadHalf = 1.6f;
        /// <summary>How loud its beat is.</summary>
        const float BeatVolume = 0.7f;

        [Tooltip("Tuning (LiveFloorProfile) — a separate asset next to the prefab.")]
        [SerializeField] internal LiveFloorProfile Profile;
        [Tooltip("The glow over the floor.")]
        [SerializeField] internal LiveFloorSheet Sheet;
        [Tooltip("The hand of the box's clock: once round in a beat, straight up as the floor comes on.")]
        [SerializeField] internal Transform Hand;
        protected override DeviceProfile Device => Profile;

        LevelLayout m_House;
        PlanRoom m_Room;
        Rect m_Pad;
        bool m_Laid;
        LiveFloorPhase m_Phase;

        /// <summary>No eye to glow (it feels a step).</summary>
        public override bool GlowEyes => false;
        /// <summary>The box's lamp says what the floor is doing: violet at rest, amber as it is about to come on, red while it senses, dark when hacked.</summary>
        public override float StateLine => 1.4f;
        protected override Color IdleColor => m_Phase switch
        {
            LiveFloorPhase.On => SecurityPalette.Alarm,
            LiveFloorPhase.Warning => SecurityPalette.Suspicious,
            _ => new Color(0.62f, 0.3f, 1f),
        };

        /// <summary>What it is doing now, on every peer.</summary>
        public LiveFloorPhase Phase => LiveFloorRules.At(Session.ServerTime, Profile.Beat).phase;

        float FloorY => m_Room != null ? LevelLayout.FloorY(m_Room.Floor) : transform.position.y - LiveFloorPlan.BoxHeight;

        /// <summary>The point is over its floor.</summary>
        public bool Covers(Vector3 p)
        {
            if (m_Room == null) return m_Pad.Contains(new Vector2(p.x, p.z));
            return m_House.Plan.RoomAt(new Vector3(p.x, FloorY + 0.3f, p.z)) == m_Room;
        }

        /// <summary>These feet stand on it.</summary>
        internal bool Under(Vector3 feet) => LiveFloorRules.Stands(feet.y, FloorY, Profile.Beat) && Covers(feet);

        /// <summary>Lays it over the room its box hangs in.</summary>
        internal void Lay(LevelLayout house)
        {
            m_Laid = true;
            m_House = house;
            m_Room = house?.Plan?.RoomAt(transform.position + transform.forward * 0.3f);
            if (m_Room != null && !house.LiveFloors.Contains(m_Room.Id)) m_Room = null;
            var middle = transform.position + transform.forward * PadHalf;
            m_Pad = new Rect(middle.x - PadHalf, middle.z - PadHalf, 2f * PadHalf, 2f * PadHalf);
            Sheet.Lay(m_Room != null ? LiveFloorMesh.Of(house, m_Room) : LiveFloorMesh.Of(m_Pad, FloorY));
        }

        protected override void TickLocal()
        {
            if (!m_Laid || !ReferenceEquals(m_House, ActiveLevel.Layout)) Lay(ActiveLevel.Layout);
            Show(Session.ServerTime);
        }

        /// <summary>Every peer: the floor and the box as they are at this moment of the shared clock.</summary>
        internal void Show(double clock)
        {
            var (phase, _, _) = LiveFloorRules.At(clock, Profile.Beat);
            if (phase != m_Phase)
            {
                m_Phase = phase;
                RefreshStatus();
                if (!IsHacked) Sound(phase);
            }
            Sheet.Show(IsHacked ? 0f : LiveFloorRules.Glow(clock, Profile.Beat), IsHacked ? 0f : 1f, Alert == 2, clock);
            if (Hand != null && !IsHacked) Hand.localRotation = Quaternion.Euler(0f, 0f, (float)((clock - Profile.Beat.Off) % Profile.Beat.Period) / Profile.Beat.Period * 360f);
        }

        /// <summary>The beat is heard from the floor where the player is nearest to it.</summary>
        void Sound(LiveFloorPhase phase)
        {
            var bank = Sfx.Bank;
            if (bank == null) return;
            var clip = phase == LiveFloorPhase.On ? bank.FloorOn : phase == LiveFloorPhase.Warning ? bank.FloorWarning : bank.FloorOff;
            var area = m_Room != null ? m_Room.Bounds : m_Pad;
            var ear = LocalPlayer != null ? LocalPlayer.Position : transform.position;
            Sfx.At(clip, new Vector3(Mathf.Clamp(ear.x, area.xMin, area.xMax), FloorY + 0.1f, Mathf.Clamp(ear.z, area.yMin, area.yMax)), BeatVolume);
        }

        protected override void TickServer()
        {
            if (m_Laid && LiveFloorRules.Feels(Session.ServerTime, Profile.Beat))
                foreach (var p in PlayerController.All)
                    if (!p.IsDown && Under(p.Position)) { Trip(p); return; }
            Forget();
        }
    }
}
