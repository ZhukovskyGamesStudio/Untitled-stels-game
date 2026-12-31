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
    /// Reconnects: a player who drops out keeps their backpack, and their spot while the house they left is still on.
    /// Coming back (to the same place of the team, <see cref="PlayerController.Slot"/>: the lobby keeps it for them) gives the
    /// things back: in the same house — where they stood, otherwise (the team moved on) — next to the host. The team of a saved
    /// run gets its things the same way (<see cref="KeepTeamServer"/>).
    /// </summary>
    public sealed class GameReconnects
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        readonly GameManager m_Game;

        internal GameReconnects(GameManager owner)
        {
            m_Game = owner;
        }

        struct Leaver
        {
            public List<InventoryEntry> Items { get; init; }
            public Vector3 Position { get; init; }
            public float Yaw { get; init; }
            /// <summary>They sat in a console's chair, drawn up under the desk, or were on their way into it: nobody can stand there.</summary>
            public bool Sat { get; init; }
            public int House { get; init; }
            /// <summary>Hurt legs and lungs carry over a reconnect: leaving and joining again heals nothing.</summary>
            public Trauma Traumas { get; init; }
            public RunPhase Phase { get; init; }
            /// <summary>The radio they carry: picked in the camp, it cannot be picked again in a house.</summary>
            public Audio.RadioKind Radio { get; init; }
            /// <summary>What they picked at the camp's other stands (they find it there again after the run).</summary>
            public int Class { get; init; }
            public int StartItem { get; init; }
        }

        /// <summary>Whoever is out of the game now, by their place in the team.</summary>
        readonly Dictionary<int, Leaver> m_Leavers = new();

        /// <summary>Server: a remote player's object goes away (disconnect).</summary>
        public void PlayerLeftServer(PlayerController player)
        {
            if (player == null || !player.TryGetComponent<PlayerInventory>(out var inventory)) return;
            if (m_Leavers.ContainsKey(player.Slot)) return; // (gone again before their things were given back: those are still kept)
            // (behind the loading screen their body waits deep under the house: no place to come back to)
            bool aside = m_Game.Phase == RunPhase.Playing && (m_Game.Moves.Moving || player.transform.position.y < SewerLocation.Origin.y + 2f);
            m_Leavers[player.Slot] = new Leaver
            {
                Items = inventory.SnapshotServer(),
                Position = player.transform.position,
                Yaw = player.transform.eulerAngles.y,
                Sat = player.Pose == BodyPose.Sit || player.HandWork.KeysAt >= 0,
                House = !aside && ActiveLevel.Layout != null ? ActiveLevel.Layout.Seed : 0,
                Phase = m_Game.Phase,
                Traumas = player.Traumas,
                Radio = player.LoadoutRadio,
                Class = player.LoadoutClass,
                StartItem = player.LoadoutItem,
            };
        }

        /// <summary>Server: a player's identity is known — someone who left before gets their things and their place.</summary>
        public void PlayerJoinedServer(PlayerController player)
        {
            if (player == null || !GiveBack(player, out var left)) return;
            if (m_Game.Moves.Moving) return; // (the host is on the way too: the usual spawn, once the place stands)
            bool sameHouse = m_Game.Phase == RunPhase.Playing && left.Phase == RunPhase.Playing && ActiveLevel.Layout != null && ActiveLevel.Layout.Seed == left.House;
            if (sameHouse)
            {
                var at = left.Position;
                if (left.Sat && Unstuck.FindSpot(at, PlayerController.BodyRadius, PlayerController.StandHeight, null, out var beside)) at = beside;
                player.Placement.PlaceServer(at + Vector3.up * 0.05f, left.Yaw);
                return;
            }
            var host = LocalPlayer;
            if (host == null || host == player || host.SeatIndex >= 0 || host.InHatch) return; // the usual spawn is right there
            player.Placement.PlaceServer(BesideHost(host), host.transform.eulerAngles.y);
        }

        /// <summary>What was kept for a player, theirs again.</summary>
        bool GiveBack(PlayerController player, out Leaver left)
        {
            if (!m_Leavers.Remove(player.Slot, out left)) return false;
            if (player.TryGetComponent<PlayerInventory>(out var inventory)) inventory.RestoreServer(left.Items);
            player.Vitals.HurtServer(left.Traumas);
            player.LoadoutRadio = left.Radio;
            (player.LoadoutClass, player.LoadoutItem) = (left.Class, left.StartItem);
            return true;
        }

        /// <summary>Server: a saved run goes on — its team's things are kept until each of them is here (<paramref name="partsDelivered"/>: <see cref="RunSave.Back(List{SavedItem}, int)"/>).</summary>
        internal void KeepTeamServer(List<SavedMember> team, int partsDelivered)
        {
            m_Leavers.Clear();
            foreach (var m in team)
                m_Leavers[m.Slot] = new Leaver
                {
                    Items = RunSave.Back(m.Items, partsDelivered),
                    Phase = RunPhase.Sewer, // (they stood in no house: next to the host)
                    Traumas = (Trauma)m.Traumas,
                    Radio = (Audio.RadioKind)m.Radio,
                    Class = m.Class,
                    StartItem = m.StartItem,
                };
        }

        /// <summary>Server: those of a saved run's team who are here from its start get their things; they stand where a house begins.</summary>
        internal void HandOutServer()
        {
            foreach (var p in PlayerController.All) GiveBack(p, out _);
        }

        /// <summary>Server, for a save: what is kept for this member of the team, if they are out of the game.</summary>
        internal bool KeptServer(SavedMember member)
        {
            if (!m_Leavers.TryGetValue(member.Slot, out var left)) return false;
            member.Items = RunSave.Keep(left.Items);
            member.Traumas = (int)left.Traumas;
            member.Radio = (int)left.Radio;
            (member.Class, member.StartItem) = (left.Class, left.StartItem);
            return true;
        }

        /// <summary>Whether anyone out of the game has such a thing with them.</summary>
        internal bool HoldsServer(byte shape)
        {
            foreach (var left in m_Leavers.Values)
                foreach (var e in left.Items) if (e.Shape == shape) return true;
            return false;
        }

        /// <summary>A free spot next to the host (a step to a side that has no wall), or behind them.</summary>
        static Vector3 BesideHost(PlayerController host)
        {
            var t = host.transform;
            var chest = t.position + Vector3.up * 1f;
            foreach (var dir in new[] { t.right, -t.right, -t.forward, t.forward })
                if (!Physics.SphereCast(chest, 0.3f, dir, out _, 1.1f, LevelMetrics.SolidMask, QueryTriggerInteraction.Ignore))
                    return t.position + dir * 0.8f + Vector3.up * 0.05f;
            return t.position + Vector3.up * 0.05f;
        }

        /// <summary>A new run: nobody's old things come back.</summary>
        internal void ForgetLeavers() => m_Leavers.Clear();
    }
}
