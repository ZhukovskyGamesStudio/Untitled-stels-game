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
    /// What the robots' roles change in the house (server): a warden shuts a door and sets its hacked lock again, a
    /// repairman screws a grille back on, a driller breaks a door open for good, a relay calls in a teammate's name,
    /// a mimic is woken by the player who tries to search it.
    /// </summary>
    public sealed class GameRoles
    {
        readonly GameManager m_Game;

        internal GameRoles(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Doors a driller broke: they stand open, no lock, nobody shuts them again.</summary>
        readonly HashSet<int> m_BrokenDoors = new();

        internal void BeginHouseRolesServer()
        {
            m_BrokenDoors.Clear();
            VoiceHub.ForgetSpeechServer(); // a relay plays back only what was said in its own house
        }

        /// <summary>Server: the warden at a door — shuts it if it stands open, else sets its hacked lock again. True if it set a lock.</summary>
        public bool WardenDoorServer(AutoDoor door)
        {
            if (!m_Game.IsServerSide || door == null || door.Index < 0 || door.Vault || door.Storage || m_BrokenDoors.Contains(door.Index)) return false;
            if (door.State.Open && !door.State.ByRobot)
            {
                if (door.Spot >= 0 && door.ToggleServer(door.transform.position)) m_Game.Doors.PublishDoor(door);
                return false;
            }
            if (!door.HasLock || door.NeedsKey || !m_Game.OpenedKeys.Remove(OpenKeys.Door(door.Index))) return false;
            m_Game.OpenedVersion++;
            return true;
        }

        /// <summary>
        /// Server: the warden hangs a padlock on a shut door that had no lock — it is locked now, until the team hacks it
        /// open like any padlock. True if it hung one.
        /// </summary>
        public bool HangLockServer(AutoDoor door)
        {
            if (!m_Game.IsServerSide || door == null || door.Index < 0 || door.HasLock || door.State.Open || door.Vault || door.Storage || m_BrokenDoors.Contains(door.Index)) return false;
            if (!m_Game.OpenedKeys.Add(OpenKeys.Padlock(door.Index))) return false;
            m_Game.OpenedKeys.Remove(OpenKeys.Door(door.Index));
            m_Game.OpenedVersion++;
            return true;
        }

        /// <summary>Server: the repairman screws a crawl way's grille back on.</summary>
        public void ShutGrilleServer(int index)
        {
            if (m_Game.IsServerSide && m_Game.OpenedKeys.Remove(OpenKeys.Crawl(index))) m_Game.OpenedVersion++;
        }

        /// <summary>Server: the repairman screws a duct's ceiling grate shut again.</summary>
        public void ShutGrateServer(int index)
        {
            if (m_Game.IsServerSide && m_Game.OpenedKeys.Remove(OpenKeys.Vent(index))) m_Game.OpenedVersion++;
        }

        /// <summary>Server: a driller breaks a door — unlocked and open from now on. True if it was shut or locked.</summary>
        public bool BreakDoorServer(AutoDoor door)
        {
            if (!m_Game.IsServerSide || door == null || door.Index < 0 || door.Vault || !m_BrokenDoors.Add(door.Index)) return false;
            bool changed = false;
            if (door.HasLock && !door.NeedsKey) changed |= m_Game.OpenedKeys.Add(OpenKeys.Door(door.Index));
            if (door.Storage) changed |= m_Game.OpenedKeys.Add(OpenKeys.Escape(door.Index));
            if (door.Spot >= 0 && !door.State.Open && door.ToggleServer(door.transform.position)) { m_Game.Doors.PublishDoor(door); changed = true; }
            if (changed) m_Game.OpenedVersion++;
            return changed;
        }

        /// <summary>
        /// Server: a relay calls for help in a teammate's name — the team sees a "help!" ping at the relay as if a player
        /// had sent it (the lure). In the name of a player who is not standing next to it (further than <see cref="LureNear"/>);
        /// alone — in nobody's (no ping). <paramref name="caller"/>: the player whose recorded words the relay plays — the
        /// ping is in their name (<see cref="VoiceHub.LureServer"/>).
        /// </summary>
        public void LureCallServer(Vector3 at, int roll, ulong? caller = null)
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing) return;
            var names = new List<PlayerController>();
            foreach (var p in PlayerController.All)
                if (!p.Downed && Vector3.Distance(p.transform.position, at) > GameManager.LureNear) names.Add(p);
            if (names.Count < 2) return; // (the one player who would see it knows they did not call)
            var owner = names.Find(p => p.ClientId == caller) ?? names[Mathf.Abs(roll) % names.Count];
            m_Game.Link.BroadcastPing(owner.ClientId, PingKind.Help, at, 0);
        }

        /// <summary>Server: a player pressed E at a "crate" that is a mimic.</summary>
        internal void UseMimicServer(PlayerController player, Interactable thing)
        {
            if (player == null || player.Downed || thing is not MimicBait bait || bait.Robot == null) return;
            if (!ServerReach.Within(player.transform.position, bait.transform.position, bait.Reach + 0.6f)) return;
            bait.Robot.StirServer(player);
        }
    }
}
