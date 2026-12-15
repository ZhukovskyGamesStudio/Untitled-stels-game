using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The camera of a player dragged away by a robot (from behind and over both), and another player's body held in its place in the car.
    /// </summary>
    public sealed class PlayerCarriedView
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Vehicles.Car TheCar => Stealth.Vehicles.Car.Active;

        readonly PlayerController m_Player;

        internal PlayerCarriedView(PlayerController owner)
        {
            m_Player = owner;
        }

        bool m_CarriedView;

        // the seat another player was last seen on, and when
        int m_LastSeat = -1;
        float m_SeatedAt;

        /// <summary>How long one who got up in the saloon is kept by the seat till their own place comes, seconds.</summary>
        const float GetUpWait = 0.5f;

        static readonly RaycastHit[] s_CarryHits = new RaycastHit[8];

        /// <summary>
        /// Owner, dragged away by a robot: the view from behind and over the body and the robot that drags it (from the
        /// head it looked out of the body's inside), kept off the walls.
        /// </summary>
        internal void ShowCarriedView()
        {
            var robot = m_Player.Captor;
            m_CarriedView = true;
            var pivot = (robot.transform.position + m_Player.transform.position) * 0.5f + Vector3.up * 0.9f;
            var back = Vector3.ProjectOnPlane(-robot.transform.forward, Vector3.up).normalized;
            var want = pivot + back * 2.8f + Vector3.up * 1.4f;
            var dir = want - pivot;
            float dist = dir.magnitude;
            dir /= Mathf.Max(dist, 1e-4f);
            int n = Physics.RaycastNonAlloc(pivot, dir, s_CarryHits, dist, Enemies.Perception.SightMask, QueryTriggerInteraction.Ignore);
            float free = dist;
            for (int i = 0; i < n; i++)
            {
                var h = s_CarryHits[i];
                if (h.collider.transform.IsChildOf(m_Player.transform) || h.collider.transform.IsChildOf(robot.transform)) continue;
                free = Mathf.Min(free, Mathf.Max(0.3f, h.distance - 0.2f));
            }
            var at = pivot + dir * free;
            m_Player.Camera.transform.SetPositionAndRotation(at, Quaternion.LookRotation(pivot - at, Vector3.up));
        }

        /// <summary>
        /// Someone else in the car: on their seat here, facing the road, or where they stand in its saloon
        /// (<see cref="PlayerController.CarSpot"/>) — their own peer's position comes late over the network and would trail
        /// behind a moving car, the capsule in the way of those inside.
        /// </summary>
        internal void HoldInCar()
        {
            var car = TheCar;
            if (car == null) return;
            int seat = m_Player.SeatIndex;
            if (seat >= 0) { m_LastSeat = seat; m_SeatedAt = Time.time; }
            if (m_Player.InCar)
            {
                m_LastSeat = -1;
                m_Player.transform.position = car.transform.TransformPoint(m_Player.BodyView.ShownCarSpot);
                m_Player.BodyView.FollowRig();
                return;
            }
            if (seat < 0)
            {
                // got up in the saloon: the seat is free at once, where they stand in the car comes from their own peer a
                // moment later — till then by the seat, not where the network trails behind the car
                if (m_LastSeat < 0 || m_Player.Downed || Time.time - m_SeatedAt > GetUpWait || car.StandPoint(m_LastSeat) is not { } stand) { m_LastSeat = -1; return; }
                m_Player.transform.position = stand;
                m_Player.BodyView.FollowRig();
                return;
            }
            if (seat >= car.Seats.Length || car.Seats[seat] == null) return;
            // (the body a little turned on the seat, as its own peer has it)
            float yaw = car.transform.eulerAngles.y, most = Tuning.Player.Look.SeatBody;
            float turned = Mathf.Clamp(Mathf.DeltaAngle(yaw, m_Player.transform.eulerAngles.y), -most, most);
            m_Player.transform.SetPositionAndRotation(car.Seats[seat].position - Vector3.up * PlayerController.SeatDrop, Quaternion.AngleAxis(turned, car.transform.up) * car.transform.rotation);
            // …and the body on its seat again now that the player is: it was put there in Update, off where the network's
            // transform had the player (behind the car) or the frame before — a frame's drive off the seat; while the next
            // house is built under the drive the frames are long, and the teammate shook about the car by metres
            m_Player.BodyView.FollowRig();
        }

        /// <summary>Not carried any more: the camera back in the head.</summary>
        internal void LeaveCarriedView()
        {
            if (!m_CarriedView) return;
            m_CarriedView = false;
            m_Player.Camera.transform.localPosition = Vector3.zero;
            m_Player.Camera.transform.localRotation = Quaternion.identity;
        }
    }
}
