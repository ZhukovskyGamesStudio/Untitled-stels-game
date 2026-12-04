using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The camp of survivors (the run's first sewer, before the first drive) and its start screen: nobody waits for anybody.
    /// A player who joins while the team is in the camp first picks their look, standing on their slot's spot before the car
    /// (<see cref="PlayerController.Choosing"/>, <see cref="PickingRules"/>), then walks off; others walk about meanwhile. The
    /// run begins when everyone sits in the car and it drives into a tunnel (<see cref="AllAboard"/>: one still picking is
    /// not sitting). A new run after a failed one brings everyone back to the camp, on their spots, walking.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>The team is in the camp of survivors: the run's first sewer, the car not on its way yet.</summary>
        public bool InCamp => Phase == RunPhase.Sewer && Level.Index == RunMap.StartDepth && DriveUntil <= 0;

        /// <summary>Players the server has seen join (the ones in the camp picked their look on joining).</summary>
        readonly HashSet<PlayerController> m_Greeted = new();
        /// <summary>A new run began: the team goes onto its spots before the car once the car is there.</summary>
        bool m_PlaceTeam;

        /// <summary>
        /// Server, every frame: a new run's team onto its spots; a player new to the session — in the camp, they pick their
        /// look first, on their spot; anywhere else (a house, a drive) they come in as they are.
        /// </summary>
        void UpdateChoosingServer()
        {
            m_Greeted.RemoveWhere(p => p == null);
            var car = Car.Active;
            if (m_PlaceTeam && car != null)
            {
                m_PlaceTeam = false;
                foreach (var p in PlayerController.All) if (p.IsSpawned && !p.Choosing) PlaceInCampServer(p, car);
            }
            foreach (var p in PlayerController.All)
            {
                if (!p.IsSpawned || m_Greeted.Contains(p)) continue;
                if (InCamp && car == null) continue; // (the car places them: a moment later)
                m_Greeted.Add(p);
                if (!InCamp || DevFlags.SkipPicking) continue;
                p.BeginChoosingServer();
                PlaceInCampServer(p, car);
            }
        }

        /// <summary>Server, a new run: the team stands on its spots before the car in the camp.</summary>
        void PlaceTeamInCampServer() => m_PlaceTeam = true;

        /// <summary>Server: a player on their slot's spot before the car, facing the start screen's camera.</summary>
        static void PlaceInCampServer(PlayerController p, Car car)
        {
            int slot = Mathf.Clamp(PlayerLooks.SlotOf(p.ClientId), 0, PickingRules.Spots - 1);
            var (at, yaw) = PickingRules.Spot(car.transform.position, car.transform.rotation, slot, PickingRules.Spots);
            p.PlaceServer(at, yaw);
        }

        /// <summary>Every peer: where the start screen's camera stands, before the spots (false: no car yet).</summary>
        public bool ChoosingCamera(out Vector3 position, out Quaternion rotation)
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
    /// The start screen's spots before the car in the camp (one per team slot, a small half-circle) and where they are seen
    /// from (pure, unit tested).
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
        /// <summary>The spots: one per team slot.</summary>
        public const int Spots = 4;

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
    }
}
