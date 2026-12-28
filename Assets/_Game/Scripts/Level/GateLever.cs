using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The sewer gate's lever (on the exit's side): a press of E — not a hold — opens the gate for the car (<see cref="SewerGate"/>).</summary>
    public class GateLever : Interactable
    {
        [Tooltip("The gate it opens: its handle turns under the hand.")]
        [SerializeField] internal SewerGate Gate;

        public override UseKind Kind => UseKind.GateLever;
        /// <summary>
        /// Where the hands reach and the crosshair aims: the handle sticks out of the tunnel's wall, its pivot is in the
        /// wall — a point there was behind the brick for the reach ray, and E never found the lever. 0.4 m out into the
        /// tunnel (towards the gate's middle), still on the exit's side: through the shut gate it cannot be reached.
        /// </summary>
        public override Vector3 Point
        {
            get
            {
                var gate = transform.parent;
                if (gate == null) return transform.position;
                float side = Mathf.Sign(gate.InverseTransformPoint(transform.position).z);
                return transform.position - gate.forward * (side * OffWall);
            }
        }

        public override float AimRadius => 0.5f;

        /// <summary>How far out of the wall <see cref="Point"/> is.</summary>
        public const float OffWall = 0.4f;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = !World.IsOpened(OpenKeys.Gate);
            return available ? Loc.T("use.lever") : null;
        }

        /// <summary>The fist on the handle's grip, which it pulls out and down.</summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = 0;
            return Gate != null && Gate.Grip != null ? HandJob.Lever : HandJob.None;
        }

        public override HandPlace HandOn(HandJob job, int side) => Gate == null || Gate.Grip == null ? default
            : new HandPlace { Job = job, Point = Gate.Grip.position, Along = Gate.Grip.right, Normal = transform.forward, Radius = GripRadius };

        public override float OpenShare => Gate != null ? Gate.LeverDown : 0f;
        internal override int StandsAs => World.IsOpened(OpenKeys.Gate) ? 1 : 0;

        /// <summary>The grip's half thickness, metres (Tools/Blender/sewer.py).</summary>
        const float GripRadius = 0.028f;
    }
}
