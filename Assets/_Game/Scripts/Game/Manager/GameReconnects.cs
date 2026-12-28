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
    /// Coming back (the same <see cref="PlayerController.Identity"/>) gives the things back: in the same house — where they
    /// stood, otherwise (the team moved on) — next to the host.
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
        }

        readonly Dictionary<string, Leaver> m_Leavers = new();

        /// <summary>Server: a remote player's object goes away (disconnect).</summary>
        public void PlayerLeftServer(PlayerController player)
        {
            if (player == null || string.IsNullOrEmpty(player.Identity) || !player.TryGetComponent<PlayerInventory>(out var inventory)) return;
            m_Leavers[player.Identity] = new Leaver
            {
                Items = inventory.SnapshotServer(),
                Position = player.transform.position,
                Yaw = player.transform.eulerAngles.y,
                Sat = player.Pose == BodyPose.Sit || player.HandWork.KeysAt >= 0,
                House = ActiveLevel.Layout != null ? ActiveLevel.Layout.Seed : 0,
                Phase = m_Game.Phase,
                Traumas = player.Traumas,
                Radio = player.LoadoutRadio,
            };
        }

        /// <summary>Server: a player's identity is known — someone who left before gets their things and their place.</summary>
        public void PlayerJoinedServer(PlayerController player)
        {
            if (player == null || !m_Leavers.TryGetValue(player.Identity, out var left)) return;
            m_Leavers.Remove(player.Identity);
            if (player.TryGetComponent<PlayerInventory>(out var inventory)) inventory.RestoreServer(left.Items);
            player.Vitals.HurtServer(left.Traumas);
            player.LoadoutRadio = left.Radio;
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
