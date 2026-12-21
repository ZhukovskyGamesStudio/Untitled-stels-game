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
    /// The robots and devices the team keeps switched off (a hack by hand or from a terminal): off for good, at most
    /// <see cref="Player.InteractionSettings.MaxHacked"/> at once — one more wakes the first. How many slots are in use
    /// is replicated as keys of <see cref="IsOpened"/> (<see cref="HackSlotKey"/>), the HUD shows them.
    /// </summary>
    public sealed class GameHacks
    {
        readonly GameManager m_Game;

        internal GameHacks(GameManager owner)
        {
            m_Game = owner;
        }

        internal readonly List<Detector> Hacked = new();

        /// <summary>The kind (<see cref="RobotKind"/>) in the team's <paramref name="slot"/>-th hack slot, oldest first — the next to wake — or -1 (every peer).</summary>
        public int HackedKind(int slot)
        {
            int version = m_Game.OpenedKeys.VersionOf(OpenKind.HackSlot);
            if (m_SlotsSeen != version)
            {
                m_SlotsSeen = version;
                m_SlotKinds.Clear();
                foreach (int key in m_Game.OpenedKeys.Of(OpenKind.HackSlot)) { var (s, kind) = OpenKeys.HackSlotOf(key); m_SlotKinds[s] = kind; }
            }
            return m_SlotKinds.TryGetValue(slot, out int k) ? k : -1;
        }

        readonly Dictionary<int, int> m_SlotKinds = new(); // (the HUD asks every frame)
        int m_SlotsSeen = -1;

        /// <summary>Server: the team switches a robot / device off (for good, within the limit: over it the first one wakes).</summary>
        public void TeamHackServer(Detector target)
        {
            if (target == null || m_Game.Crafting.Unscrewed.Contains(target)) return; // (taken apart: off for good already)
            Hacked.RemoveAll(d => d == null || !d.IsHacked || d == target);
            while (Hacked.Count >= m_Game.MaxHacked)
            {
                var first = Hacked[0];
                Hacked.RemoveAt(0);
                first.WakeServer();
            }
            target.HackServer(Tuning.Player.Interaction.HackDuration);
            Hacked.Add(target);
            SyncHackSlots();
        }

        /// <summary>Server, every frame: a hacked one that woke up (a timed hack ran out, it was despawned) frees its slot.</summary>
        internal void UpdateHacks()
        {
            if (m_Game.Crafting.Unscrewed.Count > 0) m_Game.Crafting.Unscrewed.RemoveWhere(d => d == null);
            int before = Hacked.Count;
            if (before == 0) return;
            Hacked.RemoveAll(d => d == null || !d.IsHacked);
            // the upgraded keyboard left the team (dropped, burned): the slot it gave goes, its robot wakes
            bool woke = false;
            for (int max = m_Game.MaxHacked; Hacked.Count > max; woke = true)
            {
                var first = Hacked[0];
                Hacked.RemoveAt(0);
                first.WakeServer();
            }
            if (Hacked.Count != before || woke) SyncHackSlots();
        }

        internal void SyncHackSlots()
        {
            foreach (int key in new List<int>(m_Game.OpenedKeys.Of(OpenKind.HackSlot)))
                if (OpenKeys.HackSlotOf(key) is var (slot, kind) && (slot >= Hacked.Count || (int)Hacked[slot].Kind != kind)) m_Game.OpenedKeys.Remove(key);
            for (int i = 0; i < Hacked.Count; i++) m_Game.OpenedKeys.Add(OpenKeys.HackSlot(i, (int)Hacked[i].Kind));
        }

        /// <summary>Server: a player at a hacking terminal hacks a robot / device anywhere in the house (a charge is spent).</summary>
        public void RemoteHackServer(PlayerController player, int terminal, Detector target)
        {
            if (m_Game.Phase != RunPhase.Playing || player == null || player.Downed || target == null || target.IsHacked) return;
            if (target.Kind == RobotKind.Camera) return; // the cameras are not on the hacking terminal's list
            var t = SecurityTerminal.Find(terminal);
            if (t == null || t.Kind != TerminalKind.Hacking) return;
            if (!ServerReach.WithinFlat(player.transform.position, t.transform.position, SecurityTerminal.Reach)) return;
            int uses = m_Game.TerminalUses(terminal);
            if (uses >= Tuning.Player.Interaction.TerminalHacks) return;
            m_Game.OpenedKeys.Add(OpenKeys.Terminal(terminal, uses));
            TeamHackServer(target);
            m_Game.Danger.RaiseDangerServer(DangerEvent.Hack); // (by hand it is counted with the player's stats)
        }
    }
}
