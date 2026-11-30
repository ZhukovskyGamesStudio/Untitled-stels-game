using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The run's start screen: the team (up to four) stands in a small half-circle before its car in the first sewer, each
    /// picks a class (the tool they start with) and an extra item under their figure; when everyone is ready the picks go
    /// into the backpacks (<see cref="PlayerController.GiveLoadoutServer"/>) and the team runs round the car and gets in,
    /// still seen from the start screen's camera (<see cref="Boarding"/>); once everyone sits, the run begins and every
    /// camera goes back behind its player's eyes. Rules of the row and the run to the car: <see cref="PickingRules"/>.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>The start screen is up (server-decided, replicated): nobody walks, the camera looks at the row.</summary>
        public bool Picking { get; private set; }

        /// <summary>
        /// The start screen's last moment (server-decided, replicated): everyone is ready and the figures run to their seats
        /// (each owner runs its own: <see cref="PlayerController"/>); the start screen's camera still looks on.
        /// </summary>
        public bool Boarding { get; private set; }
        float m_BoardingSince;
        readonly HashSet<PlayerController> m_Given = new();

        readonly HashSet<PlayerController> m_PlacedInRow = new();
        readonly List<PlayerController> m_Row = new();

        /// <summary>Client: the server's word on the start screen.</summary>
        public void ApplyPicking(bool picking) => Picking = picking;

        /// <summary>Client: the server's word on the run to the car.</summary>
        public void ApplyBoarding(bool boarding) => Boarding = boarding;

        /// <summary>Server: a new run shows the start screen (not for the autopilot's runs).</summary>
        void BeginPickingServer()
        {
            m_PlacedInRow.Clear();
            m_Given.Clear();
            Boarding = false;
            Picking = !DevFlags.SkipPicking;
            foreach (var p in PlayerController.All) p.ClearReadyServer();
        }

        /// <summary>Server, every frame while the start screen is up: everyone in the row; all ready — the run begins.</summary>
        void UpdatePickingServer()
        {
            if (!Picking) return;
            var car = Car.Active;
            if (Boarding) { UpdateBoardingServer(car); return; }
            int ready = 0;
            m_Row.Clear();
            foreach (var p in PlayerController.All)
            {
                if (!p.IsSpawned) continue;
                m_Row.Add(p);
                if (p.LoadoutReady) ready++;
            }
            int count = m_Row.Count;
            // the row stands centred before the camera, in the slots' order; someone joined or left — everyone moves up
            if (count != m_PlacedInRow.Count || m_Row.Exists(p => !m_PlacedInRow.Contains(p))) m_PlacedInRow.Clear();
            if (car != null && m_PlacedInRow.Count == 0)
            {
                m_Row.Sort((a, b) => PlayerLooks.SlotOf(a.ClientId).CompareTo(PlayerLooks.SlotOf(b.ClientId)));
                for (int i = 0; i < count; i++)
                {
                    var (at, yaw) = PickingRules.Spot(car.transform.position, car.transform.rotation, i, count);
                    m_Row[i].PlaceServer(at, yaw);
                    m_PlacedInRow.Add(m_Row[i]);
                }
            }
            if (count == 0 || ready < count) return;
            // everyone is ready: the picks into the backpacks, and the team runs to the car (no car: straight into the run)
            foreach (var p in m_Row)
            {
                p.GiveLoadoutServer();
                m_Given.Add(p);
                p.ClearReadyServer();
            }
            Boarding = car != null;
            m_BoardingSince = Time.time;
            if (!Boarding) Picking = false;
            Debug.Log($"[Game] The start screen is over: {count} players {(Boarding ? "run to the car" : "go")}");
        }

        /// <summary>
        /// Server, while the team runs to the car: once everyone up sits in it — or the run has taken too long
        /// (<see cref="PickingRules.BoardingTimeout"/>: the rest are put on their seats) — the run begins.
        /// </summary>
        void UpdateBoardingServer(Car car)
        {
            m_Row.Clear();
            foreach (var p in PlayerController.All) if (p.IsSpawned) m_Row.Add(p);
            m_Row.Sort((a, b) => PlayerLooks.SlotOf(a.ClientId).CompareTo(PlayerLooks.SlotOf(b.ClientId)));
            bool all = true;
            foreach (var p in m_Row) if (car != null && car.SeatOf(p.ClientId) < 0 && !p.Downed) all = false;
            var seats = car != null ? PickingRules.SeatsOf(car) : null;
            if (!all && Time.time - m_BoardingSince < PickingRules.BoardingTimeout) return;
            for (int i = 0; i < m_Row.Count; i++)
            {
                var p = m_Row[i];
                if (car != null && car.SeatOf(p.ClientId) < 0 && !p.Downed)
                {
                    int seat = PickingRules.SeatOf(i, m_Row.Count, seats);
                    for (int k = 0; k < Car.SeatCount && car.OccupantOf(seat) != Car.Nobody; k++) seat = (seat + 1) % Car.SeatCount;
                    car.SitServer(p, seat);
                }
                if (m_Given.Add(p)) p.GiveLoadoutServer(); // (joined while the others ran: the picks all the same)
            }
            Boarding = false;
            Picking = false;
            Debug.Log($"[Game] The team is in the car: the run begins ({(all ? "everyone got in" : "the late ones were seated")})");
        }

        /// <summary>Every peer: where the start screen's camera stands, before the row (false: no car yet).</summary>
        public bool PickingCamera(out Vector3 position, out Quaternion rotation)
        {
            var car = Car.Active;
            position = default;
            rotation = Quaternion.identity;
            if (car == null) return false;
            (position, rotation) = PickingRules.Camera(car.transform.position, car.transform.rotation);
            return true;
        }
    }

    /// <summary>
    /// Where the team stands on the run's start screen, where it is seen from, and how each figure runs round the car to
    /// its seat when everyone is ready (pure, unit tested).
    /// </summary>
    public static class PickingRules
    {
        /// <summary>
        /// Metres before the car's middle the row stands, between two figures, how much nearer the camera the row's ends
        /// stand (a small half-circle), from the row to the camera, the camera's height and the height on the row it looks
        /// at (low: the figures stand in the upper half, their columns under their feet).
        /// </summary>
        public const float Front = 4.6f, Gap = 1.15f, Bow = 0.45f, CameraBack = 3.6f, CameraHeight = 1.35f, LookHeight = 0.5f;
        /// <summary>The camera's vertical field of view on the start screen (fixed: the player's own setting would reframe it).</summary>
        public const float Fov = 50f;
        /// <summary>
        /// The run to the car: seconds between one figure setting off and the next, the longest it may take before the
        /// late ones are put on their seats, how near the door a figure asks to get in, and the corner of the car's nose
        /// (in the car's axes) a figure runs round so it does not run into the bonnet.
        /// </summary>
        public const float BoardingStagger = 0.15f, BoardingTimeout = 8f, DoorReach = 0.6f, CornerFront = 3.2f, CornerSide = 1.85f;

        /// <summary>
        /// The spot of the i-th of <paramref name="count"/> in the row (left to right as the camera sees it, centred before
        /// it, the ends a little nearer: a small half-circle round the camera) and the yaw it faces: the camera.
        /// </summary>
        public static (Vector3 at, float yaw) Spot(Vector3 car, Quaternion carRotation, int index, int count)
        {
            var forward = carRotation * Vector3.forward;
            var right = carRotation * Vector3.left; // the camera looks back at the car: the car's left is its right
            count = Mathf.Clamp(count, 1, 4);
            float x = (Mathf.Clamp(index, 0, count - 1) - (count - 1) / 2f) * Gap;
            float bow = Bow * Mathf.Pow(x / (1.5f * Gap), 2f);
            var at = car + forward * (Front + bow) + right * x + Vector3.up * 0.05f;
            var toCamera = Camera(car, carRotation).at - at;
            toCamera.y = 0f;
            return (at, Quaternion.LookRotation(toCamera).eulerAngles.y);
        }

        /// <summary>The camera: before the row, looking at it (the car behind the team).</summary>
        public static (Vector3 at, Quaternion rotation) Camera(Vector3 car, Quaternion carRotation)
        {
            var forward = carRotation * Vector3.forward;
            var at = car + forward * (Front + CameraBack) + Vector3.up * CameraHeight;
            var target = car + forward * Front + Vector3.up * LookHeight;
            return (at, Quaternion.LookRotation(target - at));
        }

        /// <summary>A player's place in the row (and in the order of seats): how many of the team's slots come before theirs.</summary>
        public static int RowIndex(int slot, IEnumerable<int> teamSlots)
        {
            int n = 0;
            foreach (int s in teamSlots) if (s < slot) n++;
            return n;
        }

        /// <summary>
        /// The seat the i-th of <paramref name="count"/> in the row runs to (seats at <paramref name="seats"/>, in the car's
        /// axes): each takes a seat on the side of the car it stands on, so nobody's way crosses another's — the ones
        /// nearer the middle first, to the front seats; the side full — the frontmost free seat anywhere.
        /// </summary>
        public static int SeatOf(int rowIndex, int count, IReadOnlyList<Vector3> seats)
        {
            count = Mathf.Clamp(count, 1, seats.Count);
            rowIndex = Mathf.Clamp(rowIndex, 0, count - 1);
            // where each stands across the car (the camera looks back at it: its left is the car's right)
            float X(int i) => -(i - (count - 1) / 2f);
            var order = new List<int>();
            for (int i = 0; i < count; i++) order.Add(i);
            order.Sort((a, b) => Mathf.Abs(X(a)) != Mathf.Abs(X(b)) ? Mathf.Abs(X(a)).CompareTo(Mathf.Abs(X(b))) : a.CompareTo(b));
            var taken = new bool[seats.Count];
            foreach (int i in order)
            {
                int best = -1;
                for (int pass = 0; pass < 2 && best < 0; pass++)
                    for (int s = 0; s < seats.Count; s++)
                    {
                        if (taken[s] || pass == 0 && X(i) != 0f && Mathf.Sign(seats[s].x) != Mathf.Sign(X(i))) continue;
                        if (best < 0 || seats[s].z > seats[best].z + 0.05f) best = s;
                    }
                taken[best] = true;
                if (i == rowIndex) return best;
            }
            return 0;
        }

        /// <summary>The car's seats in its own axes (for <see cref="SeatOf"/>).</summary>
        public static Vector3[] SeatsOf(Car car)
        {
            var list = new Vector3[Car.SeatCount];
            for (int i = 0; i < list.Length; i++)
                list[i] = car.Seats[i] != null ? car.transform.InverseTransformPoint(car.Seats[i].position) : Vector3.back * i;
            return list;
        }

        /// <summary>
        /// Where a figure at <paramref name="at"/> runs now on its way to its seat's door (<paramref name="door"/>): round the
        /// corner of the car's nose on the door's side while it is still before the bonnet, then straight to the door.
        /// </summary>
        public static Vector3 BoardingTarget(Vector3 at, Vector3 car, Quaternion carRotation, Vector3 door)
        {
            var inverse = Quaternion.Inverse(carRotation);
            var p = inverse * (at - car);
            var d = inverse * (door - car);
            float side = d.x >= 0f ? 1f : -1f;
            bool beforeBonnet = p.z > CornerFront - 0.4f && p.x * side < CornerSide - 0.3f;
            return beforeBonnet ? car + carRotation * new Vector3(side * CornerSide, p.y, CornerFront) : door;
        }
    }
}
