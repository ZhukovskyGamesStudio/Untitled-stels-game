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
    /// The house's lifts on the server (an apartment block's, a hospital's): a call button on a landing or a floor button in the cab sends one
    /// (<see cref="LiftRules.Request"/>: only while it stands open); a player standing in the doorway while its doors close
    /// holds the trip (<see cref="LiftRules.Hold"/>). The state (<see cref="GameManager.LiftAt"/>) is replicated as it is; every peer moves
    /// the cab and the doors from it (<see cref="LiftCab"/>, <see cref="LiftDoor"/>). A new house parks them open on the ground floor.
    /// </summary>
    public sealed class GameLift
    {
        readonly GameManager m_Game;

        internal GameLift(GameManager owner)
        {
            m_Game = owner;
        }

        static BuildingSettings LiftTimes => Tuning.Level.Building;

        /// <summary>Server: someone pressed a call button (<paramref name="cab"/> false) or a floor button in the cab.</summary>
        internal void LiftServer(PlayerController player, int lift, int floor, bool cab)
        {
            if (m_Game.Phase != RunPhase.Playing || ActiveLevel.Layout == null || lift < 0 || lift >= ActiveLevel.Layout.Lifts.Count) return;
            if (floor < ActiveLevel.Layout.Ground || floor >= ActiveLevel.Layout.Floors) return; // (not down into the basement)
            // a floor button only from inside the cab (the server checks where the player is)
            var inside = cab ? LiftCab.Of(lift) : null;
            if (cab && (inside == null || !inside.Holds(player.transform.position))) return;
            m_Game.SetLift(lift, LiftRules.Request(m_Game.LiftAt(lift), floor, Session.ServerTime, LiftTimes.LiftFloorTime, LiftTimes.LiftDoorTime));
            player.Noise.MadeServer(UseNoise.Radius(cab ? UseKind.LiftFloor : UseKind.LiftCall, Tuning.Player.Noise)); // (a button pressed clicks, whatever the lift makes of it)
        }

        /// <summary>Server, every frame: while its doors close, a player in the doorway holds a lift.</summary>
        internal void UpdateLift()
        {
            var b = LiftTimes;
            int lifts = ActiveLevel.Layout?.Lifts.Count ?? 0;
            for (int i = 0; i < lifts; i++)
            {
                var s = m_Game.LiftAt(i);
                if (LiftRules.Phase(s, Session.ServerTime, b.LiftFloorTime, b.LiftDoorTime) != LiftPhase.Closing) continue;
                var d = LiftDoor.On(i, s.From);
                if (d == null) continue;
                foreach (var p in PlayerController.All)
                    if (d.InDoorway(p.transform.position)) // lying there too: the doors never shut on anyone
                    {
                        m_Game.SetLift(d.Lift, LiftRules.Hold(s, Session.ServerTime, b.LiftFloorTime, b.LiftDoorTime));
                        break;
                    }
            }
        }
    }
}
