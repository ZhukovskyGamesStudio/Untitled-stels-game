using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A lamp standing on a piece of furniture that a player can switch (on the prop's prefab, Props/SideTable): E at its
    /// shade puts it out or lights it again for the whole team. Out, it gives no light at all — robots see a player beside
    /// it as dark as the room is (<see cref="GlowLamp"/>'s <see cref="LightSource"/>) — and its shade stops glowing. The
    /// server keeps which are switched off (<see cref="OpenKeys.Lamp"/>), every peer's lamp follows it.
    /// </summary>
    public class TableLamp : StateInteractable
    {
        [Tooltip("Its light.")]
        [SerializeField] internal GlowLamp Glow;
        [Tooltip("Its shade, lit from inside.")]
        [SerializeField] internal ShadeGlow Shade;

        /// <summary>The crosshair looks at the lamp, not at what lies beside its foot: from the stem under the shade to its top, this near.</summary>
        const float Near = 0.12f, Stem = 0.08f;

        bool? m_Shown;

        public override UseKind Kind => UseKind.Lamp;
        public override Vector3 Point => ShadeBox.center;
        public override float AimRadius => Near;
        protected override (Vector3 from, Vector3 to, float radius) Span
        {
            get
            {
                var b = ShadeBox;
                return (new Vector3(b.center.x, b.min.y - Stem, b.center.z), new Vector3(b.center.x, b.max.y, b.center.z), Near);
            }
        }

        /// <summary>A finger on the switch on its stem, right under the shade, from the side the person stands on.</summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            var to = from - ShadeBox.center;
            side = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 360f) / Sector) % Sectors;
            return HandJob.Press;
        }

        public override HandPlace HandOn(HandJob job, int side)
        {
            var b = ShadeBox;
            var to = Quaternion.Euler(0f, side * Sector, 0f) * Vector3.forward;
            return new HandPlace { Job = job, Point = new Vector3(b.center.x, b.min.y - UnderShade, b.center.z) + to * StemHalf, Normal = to };
        }

        // the ways round the lamp a hand comes from, so many, degrees apart; the switch under the shade's rim and off the stem's middle, metres
        const int Sectors = 16;
        const float Sector = 360f / Sectors, UnderShade = 0.025f, StemHalf = 0.012f;

        Bounds ShadeBox => Glow != null && Glow.Bulbs.Length > 0 && Glow.Bulbs[0] != null ? Glow.Bulbs[0].bounds : new Bounds(transform.position + Vector3.up * 0.87f, Vector3.zero);

        /// <summary>Whether it burns now (a house starts with it lit).</summary>
        public bool On => LightMath.SwitchedOn(false, World.IsOpened(Key));

        public override string Prompt(PlayerController player, out bool available)
        {
            available = true;
            return Loc.T(On ? "use.lights_off" : "use.lights_on");
        }

        protected override int Key => OpenKeys.Lamp(Index);

        protected override void Follow() => Show(On);

        /// <summary>The lamp as the house's state has it; a click when it changes before one's eyes.</summary>
        internal void Show(bool on)
        {
            if (m_Shown == on) return;
            if (m_Shown.HasValue && Audio.Sfx.Bank != null) Audio.Sfx.At(on ? Audio.Sfx.Bank.SwitchOn : Audio.Sfx.Bank.SwitchOff, Point, 0.6f, Audio.Sfx.Group.Items);
            m_Shown = on;
            if (Glow != null) Glow.Switch(on);
            if (Shade != null) Shade.Switch(on);
        }
    }
}
