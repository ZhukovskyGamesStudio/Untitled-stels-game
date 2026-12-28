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

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Usable(player);
            return available ? Loc.T("use.seat.out") : null;
        }
    }
}
