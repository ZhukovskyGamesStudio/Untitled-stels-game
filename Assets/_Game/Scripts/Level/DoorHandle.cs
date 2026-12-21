using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A door's leaves as something to use: E opens it, E again shuts it (<see cref="AutoDoor.ToggleServer"/>). On every door
    /// but the vault's. Not while it is locked (its lock is worked at instead) nor when doors open by themselves.
    /// </summary>
    public class DoorHandle : DoorPart
    {
        [Tooltip("The zones on the leaves, riding with them: met while the door stands open (the empty doorway is not the door).")]
        [SerializeField] internal AimShape[] OnLeaves = System.Array.Empty<AimShape>();

        public override UseKind Kind => UseKind.Door;
        public override float Reach => 2f;
        public override float AimRadius => 0.6f;
        public override Vector3 Point => transform.position + Vector3.up * 1.1f;

        /// <summary>Shut: anywhere on the leaves. (Open: on a leaf where it stands now, <see cref="OnLeaves"/>.)</summary>
        protected override (Vector3 from, Vector3 to, float radius) Span => (transform.position + Vector3.up * 0.3f, transform.position + Vector3.up * 2f, AimRadius);

        /// <summary>The zone on a leaf whose middle is at <paramref name="leaf"/> (the asset builder hangs it there).</summary>
        internal (Vector3 from, Vector3 to, float radius) SpanOn(Vector3 leaf) =>
            (new Vector3(leaf.x, transform.position.y + 0.4f, leaf.z), new Vector3(leaf.x, transform.position.y + 1.9f, leaf.z), 0.4f);

        public override string Prompt(PlayerController player, out bool available)
        {
            available = true;
            return Loc.T(Door != null && Door.OpenAmount > 0.5f ? "use.door_shut" : "use.door_open");
        }

        protected override void Follow()
        {
            Index = Door.Spot >= 0 && !Door.Vault && !Door.Locked && !AutoDoor.Automatic ? Door.Spot : -1;
            bool open = Door.IsOpen;
            if (AimZone != null) AimZone.Show(!open);
            foreach (var leaf in OnLeaves) leaf.Show(open);
        }
    }
}
