using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The camera of a player dragged away by a robot (from behind and over both), and another player's body held on its car seat during the drive.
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
        /// Someone else in a seat of the car on its drive (moved by the clock here, Level.DrivePath): on their seat here, facing
        /// the road — their own peer's position comes late over the network and would trail behind the car.
        /// </summary>
        internal void HoldRemoteSeat()
        {
            var car = TheCar;
            if (m_Player.SeatIndex < 0 || car == null || !car.Scripted || m_Player.SeatIndex >= car.Seats.Length || car.Seats[m_Player.SeatIndex] == null) return;
            m_Player.transform.SetPositionAndRotation(car.Seats[m_Player.SeatIndex].position - Vector3.up * PlayerController.SeatDrop, car.transform.rotation);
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
