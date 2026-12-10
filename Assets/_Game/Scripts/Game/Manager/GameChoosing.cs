using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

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
    public sealed class GameChoosing
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static SewerLocation TheSewer => SewerLocation.Active;

        readonly GameManager m_Game;

        internal GameChoosing(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Players the server has seen join (the ones in the camp picked their look on joining).</summary>
        readonly HashSet<PlayerController> m_Greeted = new();

        /// <summary>A new run began: the team goes to the campfire once the camp is there.</summary>
        bool m_PlaceTeam;

        /// <summary>The camp's sewer, built (null anywhere else).</summary>
        internal static SewerLocation CampSewer => TheSewer is { } s && s.Plan?.Camp != null && s.Built ? s : null;

        /// <summary>
        /// Server, every frame: a new run's team to the campfire; a player new to the session — in the camp, they sit down
        /// on their seat and pick their look first; anywhere else (a house, a drive) they come in as they are.
        /// </summary>
        internal void UpdateChoosingServer()
        {
            m_Greeted.RemoveWhere(p => p == null);
            var camp = CampSewer;
            if (m_PlaceTeam && camp != null)
            {
                m_PlaceTeam = false;
                foreach (var p in PlayerController.All) if (p.IsSpawned && !p.Choosing) GameManager.StandUpServer(p);
            }
            foreach (var p in PlayerController.All)
            {
                if (!p.IsSpawned || m_Greeted.Contains(p)) continue;
                if (m_Game.InCamp && camp == null) continue; // (the camp places them: a moment later)
                m_Greeted.Add(p);
                if (!m_Game.InCamp || DevFlags.SkipPicking) continue;
                p.Loadout.BeginChoosingServer();
                GameManager.SitDownServer(p);
            }
        }

        /// <summary>Server, a new run: the team stands by its seats at the campfire.</summary>
        internal void PlaceTeamInCampServer() => m_PlaceTeam = true;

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
}
