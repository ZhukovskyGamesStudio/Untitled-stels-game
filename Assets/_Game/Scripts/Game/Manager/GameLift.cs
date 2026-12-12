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
    /// The apartment block's lift on the server: a call button on a landing or a floor button in the cab sends it
    /// (<see cref="LiftRules.Request"/>: only while it stands open); a player standing in the doorway while its doors close
    /// holds the trip (<see cref="LiftRules.Hold"/>). The state (<see cref="Lift"/>) is replicated as it is; every peer moves
    /// the cab and the doors from it (<see cref="LiftCab"/>, <see cref="LiftDoor"/>). A new house parks it open on the ground floor.
    /// </summary>
    public sealed class GameLift
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static LiftCab TheLiftCab => LiftCab.Current;

        readonly GameManager m_Game;

        internal GameLift(GameManager owner)
        {
            m_Game = owner;
        }

        static BuildingSettings LiftTimes => Tuning.Level.Building;

        /// <summary>Server: someone pressed a call button (<paramref name="cab"/> false) or a floor button in the cab.</summary>
        internal void LiftServer(PlayerController player, int floor, bool cab)
        {
            if (m_Game.Phase != RunPhase.Playing || ActiveLevel.Layout == null || !ActiveLevel.Layout.HasLift) return;
            if (floor < ActiveLevel.Layout.Ground || floor >= ActiveLevel.Layout.Floors) return; // (not down into the basement)
            // a floor button only from inside the cab (the server checks where the player is)
            if (cab && (TheLiftCab == null || !TheLiftCab.Holds(player.transform.position))) return;
            m_Game.Lift = LiftRules.Request(m_Game.Lift, floor, Session.ServerTime, LiftTimes.LiftFloorTime, LiftTimes.LiftDoorTime);
        }

        /// <summary>Server, every frame: while its doors close, a player in the doorway holds the lift.</summary>
        internal void UpdateLift()
        {
            var b = LiftTimes;
            if (LiftRules.Phase(m_Game.Lift, Session.ServerTime, b.LiftFloorTime, b.LiftDoorTime) != LiftPhase.Closing) return;
            foreach (var d in LiftDoor.All)
            {
                if (d.Floor != m_Game.Lift.From) continue;
                foreach (var p in PlayerController.All)
                    if (d.InDoorway(p.transform.position)) // lying there too: the doors never shut on anyone
                    {
                        m_Game.Lift = LiftRules.Hold(m_Game.Lift, Session.ServerTime, b.LiftFloorTime, b.LiftDoorTime);
                        return;
                    }
            }
        }
    }
}
