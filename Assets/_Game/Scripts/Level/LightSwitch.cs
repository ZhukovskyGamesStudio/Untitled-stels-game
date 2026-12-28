using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A light switch beside a doorway (prefab Level/LightSwitch, spots from <see cref="UtilityPlan.SwitchSpots"/>): E switches
    /// the ceiling lights of its room for the whole team — a dark room hides a player from eyes, a lit one shows them. The
    /// server keeps which rooms are switched (<see cref="Game.GameManager.UseServer"/>), every peer's lamps
    /// (<see cref="RoomLight"/>) and switches follow it. Its rocker is up while the lights are on; a small lamp in it glows
    /// while they are off, so the switch is found in the dark.
    /// </summary>
    public class LightSwitch : StateInteractable
    {
        [Tooltip("The rocker: tilted up while the room is lit, down while it is dark.")]
        [SerializeField] internal Transform Rocker;
        [Tooltip("The orientation lamp in the rocker: glows while the room is dark.")]
        [SerializeField] internal Renderer Led;


        /// <summary>The room whose lights it switches.</summary>
        public int Room { get; private set; } = -1;

        public override UseKind Kind => UseKind.LightSwitch;
        public override Vector3 Point => transform.position + transform.forward * 0.02f;
        public override float AimRadius => 0.3f;

        /// <summary>A finger on the half of the rocker that stands out: the lower one while the lights are on (kept while it is pressed: it goes in under the finger).</summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = LightsOn ? 1 : 0;
            return HandJob.Press;
        }

        public override HandPlace HandOn(HandJob job, int side)
        {
            var key = Rocker != null ? Rocker : transform;
            return new HandPlace { Job = job, Point = key.TransformPoint(new Vector3(0f, side == 1 ? -HalfAt : HalfAt, KeyFace)), Normal = key.forward };
        }

        /// <summary>Where a finger presses the rocker, off its middle, and its face over its pivot, metres; how far it tilts either way, degrees.</summary>
        const float HalfAt = 0.02f, KeyFace = 0.01f, Tilted = 9f;

        SpringPart m_Pressed;
        int m_Half;

        public override void HandWorks(int side, float amount)
        {
            m_Half = side;
            (m_Pressed ??= new SpringPart(this, Tilt)).Hold(amount);
        }

        /// <summary>The rocker as the state has it, or half way over under a finger (over it snaps with the state).</summary>
        void Tilt(float pressed)
        {
            float rest = m_Shown == 1 ? -Tilted : Tilted, under = m_Half == 1 ? Tilted : -Tilted;
            if (Rocker != null) Rocker.localRotation = Quaternion.Euler(Mathf.Lerp(rest, under, pressed * 0.5f), 0f, 0f);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_Pressed?.Stop();
        }

        bool m_Dark;
        int m_Shown = -1;

        /// <summary>Sets it up for a room (<paramref name="dark"/>: the room's lamps start off).</summary>
        public void Setup(int index, int room, bool dark)
        {
            Room = room;
            m_Dark = dark;
            Configure(index);
        }

        /// <summary>Whether its room is lit now.</summary>
        public bool LightsOn => LightMath.SwitchedOn(m_Dark, World.IsOpened(Key));

        public override string Prompt(PlayerController player, out bool available)
        {
            available = true;
            return Loc.T(LightsOn ? "use.lights_off" : "use.lights_on");
        }

        protected override int Key => OpenKeys.Lights(Room);

        protected override void Follow()
        {
            int on = LightsOn ? 1 : 0;
            if (on == m_Shown) return;
            if (m_Shown >= 0) Audio.Sfx.At(Audio.Sfx.Bank == null ? null : on == 1 ? Audio.Sfx.Bank.SwitchOn : Audio.Sfx.Bank.SwitchOff, Point, 0.8f, Audio.Sfx.Group.Items);
            m_Shown = on;
            Tilt(0f);
            if (Led != null) Led.enabled = on == 0;
        }
    }
}
