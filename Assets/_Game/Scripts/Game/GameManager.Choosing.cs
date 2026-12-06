using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The camp of survivors (the run's first sewer, before the first drive) and its start screen: nobody waits for anybody.
    /// A player who joins while the team is in the camp sits down on their seat by the campfire (<see cref="CampPlan.Seat"/>,
    /// a keg with their name) and picks their look, the camera looking at them from the fire (<see cref="PlayerController.Choosing"/>,
    /// <see cref="PickingRules"/>); then they get up and walk off, others walk about meanwhile. The run begins when everyone
    /// sits in the car and it drives into a tunnel (<see cref="AllAboard"/>: one still picking is not sitting). A new run
    /// after a failed one brings everyone back to the campfire, standing by their seats.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>The team is in the camp of survivors: the run's first sewer, the car not on its way yet.</summary>
        public bool InCamp => Phase == RunPhase.Sewer && Level.Index == RunMap.StartDepth && DriveUntil <= 0;

        /// <summary>Players the server has seen join (the ones in the camp picked their look on joining).</summary>
        readonly HashSet<PlayerController> m_Greeted = new();
        /// <summary>A new run began: the team goes to the campfire once the camp is there.</summary>
        bool m_PlaceTeam;

        /// <summary>The camp's sewer, built (null anywhere else).</summary>
        static SewerLocation CampSewer => SewerLocation.Active is { } s && s.Plan?.Camp != null && s.Built ? s : null;

        /// <summary>
        /// Server, every frame: a new run's team to the campfire; a player new to the session — in the camp, they sit down
        /// on their seat and pick their look first; anywhere else (a house, a drive) they come in as they are.
        /// </summary>
        void UpdateChoosingServer()
        {
            m_Greeted.RemoveWhere(p => p == null);
            var camp = CampSewer;
            if (m_PlaceTeam && camp != null)
            {
                m_PlaceTeam = false;
                foreach (var p in PlayerController.All) if (p.IsSpawned && !p.Choosing) StandUpServer(p);
            }
            foreach (var p in PlayerController.All)
            {
                if (!p.IsSpawned || m_Greeted.Contains(p)) continue;
                if (InCamp && camp == null) continue; // (the camp places them: a moment later)
                m_Greeted.Add(p);
                if (!InCamp || DevFlags.SkipPicking) continue;
                p.BeginChoosingServer();
                SitDownServer(p);
            }
        }

        /// <summary>Server, a new run: the team stands by its seats at the campfire.</summary>
        void PlaceTeamInCampServer() => m_PlaceTeam = true;

        /// <summary>Server: a player onto their seat by the campfire, facing the fire (they sit while they pick their look).</summary>
        public static void SitDownServer(PlayerController p)
        {
            var sewer = CampSewer;
            if (sewer == null) return;
            var (at, yaw) = sewer.Plan.Camp.Seat(CampPlan.SeatOf(p.ClientId));
            p.PlaceServer(sewer.transform.TransformPoint(at + Vector3.up * CampPlan.SeatTop), yaw + sewer.transform.eulerAngles.y);
        }

        /// <summary>Server: a player up from their seat (the look picked, or a new run): behind it, facing the fire.</summary>
        public static void StandUpServer(PlayerController p)
        {
            var sewer = CampSewer;
            if (sewer == null) return;
            var (at, yaw) = sewer.Plan.Camp.StandBy(CampPlan.SeatOf(p.ClientId));
            p.PlaceServer(sewer.transform.TransformPoint(at), yaw + sewer.transform.eulerAngles.y);
        }

        /// <summary>Every peer: where the start screen's camera stands for <paramref name="p"/> — at the fire, looking at their seat (false: no camp).</summary>
        public bool ChoosingCamera(PlayerController p, out Vector3 position, out Quaternion rotation)
        {
            var sewer = CampSewer;
            position = default;
            rotation = Quaternion.identity;
            if (sewer == null || p == null) return false;
            var camp = sewer.Plan.Camp;
            var (at, look) = PickingRules.Camera(camp.Fire, CampPlan.SeatWay(CampPlan.SeatOf(p.ClientId)));
            position = sewer.transform.TransformPoint(at);
            rotation = sewer.transform.rotation * look;
            return true;
        }
    }

    /// <summary>The start screen's camera at the campfire (pure, unit tested): it stands at the fire and looks at the seat.</summary>
    public static class PickingRules
    {
        /// <summary>
        /// How far behind the fire's middle the camera stands (away from the seat: the neighbours' seats come into the frame,
        /// the flames under it), its height, and the height at the seat it looks at (low: the sitter in the upper half, the cards of the class and the item under them).
        /// </summary>
        public const float Back = 0.8f, CameraHeight = 1.3f, LookHeight = 0.3f;
        /// <summary>The camera's vertical field of view on the start screen (fixed: the player's own setting would reframe it).</summary>
        public const float Fov = 50f;

        /// <summary>The camera (sewer-local) for a seat the given way out from the fire.</summary>
        public static (Vector3 at, Quaternion rotation) Camera(Vector3 fire, Vector3 way)
        {
            var at = fire - way * Back + Vector3.up * CameraHeight;
            var target = fire + way * CampPlan.SeatRadius + Vector3.up * LookHeight;
            return (at, Quaternion.LookRotation(target - at));
        }
    }
}
