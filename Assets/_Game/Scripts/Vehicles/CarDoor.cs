using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// A front door of the car seen from inside (child of the Car prefab, <see cref="Interactable.Index"/> = its seat): the
    /// one who sits on that seat looks at the door and presses E to get out through it, beside the car (E at nothing gets them
    /// up inside the van; in the pickup's cab, where nobody stands, it does nothing). The other seats have no door of their own.
    /// </summary>
    public class CarDoor : Interactable
    {
        [SerializeField] internal Car Car;
        [Tooltip("Whose door: 0 the driver's, 1 the passenger's.")]
        [SerializeField] internal int Seat;

        public override UseKind Kind => UseKind.CarOut;
        public override bool WorksFrom(bool seat) => seat;
        public override float Reach => 1.6f;
        public override float AimRadius => 0.32f;
        public override Transform ReachRoot => Car != null ? Car.transform : transform;

        /// <summary>The door's inside handle: beside the seat on the car's side (it follows the seat when the wheel changes sides).</summary>
        public override Vector3 Point
        {
            get
            {
                if (Car == null || Seat >= Car.Seats.Length || Car.Seats[Seat] == null) return transform.position;
                var seat = Car.Seats[Seat].position;
                float side = Mathf.Sign(Car.transform.InverseTransformPoint(seat).x);
                return seat + Car.transform.right * ((side == 0f ? 1f : side) * DoorOut) + Car.transform.up * DoorUp;
            }
        }

        /// <summary>The handle from the seat's point: out to the door, up to the arm's height.</summary>
        public const float DoorOut = 0.5f, DoorUp = 0.42f;

        void Awake() => Index = Seat;

        void Start() => FitAim(); // (the car has taken its side by now: the handle is beside the seat where it is)

        // (on the drive nobody gets out: GameSewer.UseSewerServer)
        public override bool Usable(PlayerController player) => Car != null && player != null && Car.SeatOf(player.ClientId) == Seat && !Car.Scripted;

        /// <summary>The leaf it is the inside of (none on a car whose doors do not open).</summary>
        CarOpening Leaf
        {
            get
            {
                if (Car == null || Car.Doors == null) return null;
                foreach (var d in Car.Doors)
                    if (d != null && d.Door == Car.DoorOf(Seat) && d.Bars.Length > CarOpening.Inside) return d;
                return null;
            }
        }

        /// <summary>The hand on the leaf's inside handle.</summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = CarOpening.Inside;
            return Leaf != null ? HandJob.Lever : HandJob.None;
        }

        public override HandPlace HandOn(HandJob job, int side) => Leaf is var leaf && leaf != null ? leaf.HandOn(job, side) : default;
        public override float OpenShare => Leaf is var leaf && leaf != null ? leaf.OpenShare : 0f;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Usable(player);
            return available ? Loc.T("use.seat.out") : null;
        }
    }
}
