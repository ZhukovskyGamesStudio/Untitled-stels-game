using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// A seat of the car (child of the Car prefab, facing the way one sits, <see cref="Interactable.Index"/> = the seat): E gets
    /// in; E again gets up. From outside the van's seats are taken through an open door, from inside any of them
    /// (<see cref="Car.CanSit(int,PlayerController)"/>). One sitting in the car looks at a free seat and moves over to it with E,
    /// not getting up (<see cref="Car.SeatBeside"/>).
    /// </summary>
    public class CarSeat : Interactable
    {
        [SerializeField] internal Car Car;
        [Tooltip("Which seat: 0 the driver's, 1 the passenger's, then the rest (the pickup's bed, the van's couch).")]
        [SerializeField] internal int Seat;
        [Tooltip("The door it is reached through from outside (CarDoors: 0 the driver's, 1 the passenger's, 2 the sliding door); −1 none (the pickup).")]
        [SerializeField] internal int Door = -1;
        [Tooltip("Where one stands getting up from it without leaving the car, the car's space (the van's walkway); zero — one gets out beside the car.")]
        [SerializeField] internal Vector3 Stand;
        [Tooltip("How high the seat is over the floor under its feet, metres: a passenger's soles stand there.")]
        [SerializeField] internal float Height = 0.43f;
        [Tooltip("How far down one looks sitting down on it, degrees: at the road; the couch — up at its screen.")]
        [SerializeField] internal float Look = 6f;

        /// <summary>How far a seat is taken from: a cab seat from beside its door; the couch from the sliding door's opening, and every seat of the van from anywhere inside.</summary>
        const float Near = 2.1f, Far = 3f;

        /// <summary>How far this seat is taken from by one standing inside the car or outside it, metres.</summary>
        internal float ReachFrom(bool inside) => inside || Door == CarDoors.Slide ? Far : Near;

        public override UseKind Kind => UseKind.CarSeat;
        public override float Reach => ReachFrom(Door >= 0); // (nearer from outside: Car.SeatLookedAt)
        public override float AimRadius => 0.6f; // the cab around the seat
        public override bool WorksFrom(bool seat) => true;
        public override Vector3 Point => transform.position + Vector3.up * 0.4f;
        // the seat is inside the cab: its walls must not hide it from the hands at the door
        public override Transform ReachRoot => Car != null ? Car.transform : transform;

        void Awake() => Index = Seat;

        /// <summary>
        /// Behind a shut door (the van's) the seat cannot be taken from outside: the door is opened first. Of the seats behind one open
        /// door only the one looked at is offered (<see cref="Car.SeatLookedAt"/>): the nearest hid the ones behind it.
        /// From a seat — the free one looked at; a taken one is nothing to E.
        /// </summary>
        public override bool Usable(PlayerController player)
        {
            if (Car == null || !Car.CanSit(Seat, player)) return false;
            int own = Car.SeatOf(player.ClientId);
            if (own >= 0) return player.View is { } look && Car.SeatBeside(own, look) == Seat;
            return !Car.HasDoors || player.View is not { } view || Car.SeatLookedAt(Door, player.transform.position, view) == Seat;
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            available = false;
            if (Car == null) return null;
            ulong who = Car.OccupantOf(Seat);
            if (who != Car.Nobody) return who == player.ClientId ? null : Loc.T("use.seat.taken");
            available = true;
            return Loc.T(Seat == 0 ? "use.seat.driver" : Car.SeatOf(player.ClientId) >= 0 ? "use.seat.move" : "use.seat");
        }
    }
}
