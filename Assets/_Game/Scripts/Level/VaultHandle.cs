using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The wheel of the vault's round door (on the VaultDoor prefab): once the three lock panels have unlocked the door, a
    /// player opens it with E — the wheel spins the bolts back, then the door swings into the vault
    /// (<see cref="AutoDoor.SwungOpen"/>, <see cref="Game.GameManager.UseServer"/>). While it is locked the crosshair
    /// shows the wheel dim.
    /// </summary>
    public class VaultHandle : DoorPart
    {
        [Tooltip("Two of the wheel's ball grips in its own space, as it stands shut: to the right of who faces the door, and to their left.")]
        [SerializeField] internal Vector3 BallRight, BallLeft;

        public override UseKind Kind => UseKind.VaultDoor;
        public override float Reach => 2.4f;
        public override float AimRadius => 0.9f;
        /// <summary>The wheel's hub, seen through the bore from the corridor (the door's −Z side).</summary>
        public override Vector3 Point => transform.position + Vector3.up * 1.15f - transform.forward * 0.25f;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Door != null && !Door.Locked && !Door.SwungOpen;
            if (Door == null || Door.SwungOpen) return null;
            return available ? Loc.T("use.vault_door") : Loc.T("use.vault_door.locked");
        }

        /// <summary>
        /// Two hands haul the wheel round by its balls — the right one down, the left one up — and let go: it runs on by itself.
        /// Only from the corridor.
        /// </summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = 0;
            return Door != null && Door.Wheel != null && BallRight != Vector3.zero && Vector3.Dot(from - transform.position, transform.forward) < 0f ? HandJob.Lever : HandJob.None;
        }

        public override HandPlace HandOn(HandJob job, int side) => Ball(BallRight);
        internal override HandPlace Beside => Door != null && Door.WheelTurned < LeftLetsGo ? Ball(BallLeft) : default;

        /// <summary>From wherever it is used one goes up to it: the wheel is as wide as one's arms, and it turns once a house.</summary>
        internal override float WalksUp => Reach;

        HandPlace Ball(Vector3 ball) => Door == null || Door.Wheel == null ? default : new HandPlace
        {
            Job = HandJob.Lever, Point = Door.Wheel.TransformPoint(ball), Along = Door.Wheel.TransformDirection(new Vector3(ball.x, ball.y, 0f)).normalized,
            Normal = -transform.forward, Radius = BallRadius,
        };

        /// <summary>The wheel hauled this far round counts as open, degrees (the hand leads it a share of that: <see cref="HandWorkSettings"/>).</summary>
        const float Hauled = 180f;
        /// <summary>The left hand, on its way up, lets go first: from here on, degrees. A ball's half thickness, metres.</summary>
        const float LeftLetsGo = 50f, BallRadius = 0.05f;

        public override float OpenShare => Door != null ? Mathf.Clamp01(Door.WheelTurned / Hauled) : 0f;
        internal override int StandsAs => Door != null && Door.SwungOpen ? 1 : 0;

        /// <summary>An opened door needs no hint.</summary>
        protected override void Follow() =>
            Index = Door.Vault && !Door.SwungOpen ? Door.Index : -1;
    }
}
