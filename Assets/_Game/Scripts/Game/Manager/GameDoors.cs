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
    /// The server's part of the doors: players' E, robots at them (<see cref="DoorState"/>), and the keys every peer moves the leaves by.
    /// </summary>
    public sealed class GameDoors
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static StorageBot TheStorageBot => StorageBot.Active;

        readonly GameManager m_Game;

        internal GameDoors(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Server: a player opens or shuts a door.</summary>
        internal void ToggleDoorServer(PlayerController player, AutoDoor door)
        {
            if (m_Game.Phase != RunPhase.Playing || door == null || door.Spot < 0 || door.Vault || door.Locked || AutoDoor.Automatic) return;
            if (door.ToggleServer(player.transform.position)) PublishDoor(door);
        }

        /// <summary>Server: robots open the doors they stand at, and those doors shut behind them.</summary>
        internal void UpdateDoorsServer()
        {
            if (AutoDoor.Automatic) return;
            // (the team's raccoon, on foot up in the house: the only one a door opens for without being asked)
            var bot = TheStorageBot;
            if (bot != null && !bot.InDuct && bot.transform.position.y > LevelLayout.Underground)
                foreach (var zone in ReachSearch.Round(bot.transform.position))
                    if (zone.Of is DoorHandle handle) handle.Door.WakeServer();
            for (int i = AutoDoor.Busy.Count - 1; i >= 0; i--) // (backwards: one at rest leaves the list)
            {
                var door = AutoDoor.Busy[i];
                if (door.Spot >= 0 && !door.Vault && door.StepServer(Time.deltaTime)) PublishDoor(door);
                door.RestServer();
            }
        }

        internal void PublishDoor(AutoDoor door)
        {
            m_Game.OpenedKeys.Remove(OpenKeys.DoorSwung(door.Spot, false));
            m_Game.OpenedKeys.Remove(OpenKeys.DoorSwung(door.Spot, true));
            if (door.State.Open) m_Game.OpenedKeys.Add(OpenKeys.DoorSwung(door.Spot, door.OpenedWay < 0f));
        }
    }
}
