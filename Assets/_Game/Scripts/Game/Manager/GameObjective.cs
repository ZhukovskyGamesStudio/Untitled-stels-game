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
    /// The house's main job on the server (<see cref="HouseFeatures.PlanObjective"/>), optional: the vault — its treasure,
    /// its three lock panels (solved by players, each reported once), its door opening when all three are; the hostage —
    /// the guard who carries the cage's key, the cage opened with it and the reward left behind. Nothing of it counts
    /// towards the house's quota.
    /// </summary>
    public sealed class GameObjective
    {
        readonly GameManager m_Game;

        internal GameObjective(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>How long the hostage's pointing marks the guard with the key, seconds.</summary>
        const float KeyCarrierMark = 90f;

        ObjectiveSettings Objectives => Tuning.Items.Objectives;

        /// <summary>Server: the vault's treasure (not part of the quota: the job is optional); the cage's key if no robot carries it.</summary>
        internal void SpawnObjective(LevelLayout l)
        {
            if (l.Objective == ObjectiveKind.Hostage && l.KeyCarrier < 0)
                m_Game.SpawnItemServer(ItemCatalog.CageKey, 4, l.CageKeySpot + Vector3.up * 0.05f, 0f); // no robot to carry it
            if (l.Objective == ObjectiveKind.Conspiracy) SpawnSealedLoot(l);
            if (l.Objective != ObjectiveKind.Vault) return;
            var s = Objectives;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.VaultTreasure, 2));
            for (int i = 0; i < Mathf.Min(s.VaultTreasure, l.VaultTreasure.Count); i++)
            {
                byte shape = ItemCatalog.LootShape(rng);
                byte color = (byte)Mathf.Clamp(s.TreasureColors[rng.Next(s.TreasureColors.Length)], 0, ItemCatalog.Colors.Length - 1);
                float yaw = rng.Next(4) * 90f;
                // on a shelf: its long side along it (a turn more or less of a half: the same lie)
                if (i < l.VaultTreasureYaw.Count) yaw = l.VaultTreasureYaw[i] + (yaw >= 180f ? 180f : 0f);
                m_Game.SpawnItemServer(shape, color, l.VaultTreasure[i] + Vector3.up * 0.03f, yaw);
            }
        }

        /// <summary>
        /// Server: what the conspiracy theorist keeps in his room — an upgraded start item (one of the bench's things), a
        /// blueprint (a recipe the team may not know yet). The clothes on their hanger come with the level (every peer).
        /// </summary>
        void SpawnSealedLoot(LevelLayout l)
        {
            if (l.SealedLoot.Count < 2) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.ConspiracyNotes, 2));
            byte item = (byte)rng.Next(ItemCatalog.FirstCrafted, ItemCatalog.LastCrafted + 1);
            m_Game.SpawnItemServer(item, ItemCatalog.FreshColor(item, 0), l.SealedLoot[0] + Vector3.up * 0.03f, rng.Next(4) * 90f);
            int recipes = m_Game.Book.Recipes.Count;
            if (recipes > 0) m_Game.SpawnItemServer(ItemCatalog.Blueprint, (byte)rng.Next(recipes), l.SealedLoot[1] + Vector3.up * 0.03f, rng.Next(4) * 90f);
        }

        /// <summary>Server: the guard spawned as <see cref="LevelLayout.KeyCarrier"/> carries the cage's key on his back.</summary>
        internal void GiveCageKey(LevelLayout l, int spawn, GameObject robot)
        {
            if (l.Objective != ObjectiveKind.Hostage || spawn != l.KeyCarrier || robot == null) return;
            if (robot.TryGetComponent<RobotController>(out var rc)) rc.CarryServer(ItemCatalog.CageKey, 4);
        }

        /// <summary>Server: a player solved a lock panel of the vault; all three — its door opens.</summary>
        internal void SolveConsoleServer(PlayerController player, int console)
        {
            var l = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || l == null || l.Objective != ObjectiveKind.Vault || console < 0 || console >= l.VaultConsoles.Count
                || m_Game.IsOpened(OpenKeys.Console(console))) return;
            m_Game.OpenedKeys.Add(OpenKeys.Console(console));
            m_Game.OpenedVersion++;
            m_Game.Danger.ComputerUsedServer(GameDanger.ConsoleKey(console)); // (a computer: the house notices)
            int solved = m_Game.VaultSolved;
            if (solved < l.VaultConsoles.Count)
            {
                m_Game.Banner(Loc.Pack("banner.vault_lock", player.Nick, solved, l.VaultConsoles.Count));
                return;
            }
            m_Game.OpenedKeys.Add(OpenKeys.Door(l.VaultDoor));
            m_Game.OpenedVersion++;
            m_Game.Banner(Loc.Pack("banner.vault_unlocked"));
        }

        /// <summary>Server: a player turns the wheel of the unlocked vault door — it opens (and stays open).</summary>
        internal void OpenVaultServer(int door)
        {
            var l = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || l == null || l.Objective != ObjectiveKind.Vault || door != l.VaultDoor
                || !m_Game.IsOpened(OpenKeys.Door(door)) || m_Game.IsOpened(OpenKeys.Stage(JobStage.VaultOpen))) return;
            m_Game.OpenedKeys.Add(OpenKeys.Stage(JobStage.VaultOpen));
            m_Game.Danger.RaiseDangerServer(DangerEvent.Vault);
            m_Game.OpenedVersion++;
        }

        /// <summary>
        /// Server, every frame of a house: the stages that are not a player's action — the vault seen (its door revealed on
        /// the team's map), somebody inside the opened vault, the cage's key in somebody's backpack (dropped again: not).
        /// </summary>
        internal void UpdateObjective()
        {
            var l = ActiveLevel.Layout;
            if (l == null || l.Objective == ObjectiveKind.None) return;
            if (l.Objective == ObjectiveKind.Conspiracy)
            {
                // found: its hatch upstairs seen on the map; entered: a player down in the room
                if (!m_Game.IsOpened(OpenKeys.Stage(JobStage.ConspiracyFound)) && m_Game.Exploration != null)
                {
                    var h = l.SealedHatch;
                    if (MapSketch.AnyRevealed(m_Game.Exploration, LevelLayout.FloorOf(h.y + 0.1f), new Rect(h.x - 0.75f, h.z - 0.75f, 1.5f, 1.5f))) SetStage(OpenKeys.Stage(JobStage.ConspiracyFound), true);
                }
                if (!m_Game.IsOpened(OpenKeys.Stage(JobStage.ConspiracyEntered)))
                    foreach (var p in PlayerController.All)
                        if (!p.Downed && l.Plan.RoomAt(p.transform.position + Vector3.up * 0.3f)?.Id == l.SealedRoom)
                        {
                            SetStage(OpenKeys.Stage(JobStage.ConspiracyEntered), true);
                            m_Game.Banner(Loc.Pack("banner.sealed_entered", p.Nick));
                            break;
                        }
                return;
            }
            if (l.Objective == ObjectiveKind.Vault)
            {
                if (!m_Game.IsOpened(OpenKeys.Stage(JobStage.VaultFound)) && l.VaultDoorway >= 0 && m_Game.Exploration != null)
                {
                    var d = l.Doorways[l.VaultDoorway].Position;
                    if (MapSketch.AnyRevealed(m_Game.Exploration, LevelLayout.FloorOf(d.y), new Rect(d.x - 0.75f, d.z - 0.75f, 1.5f, 1.5f))) SetStage(OpenKeys.Stage(JobStage.VaultFound), true);
                }
                if (!m_Game.IsOpened(OpenKeys.Stage(JobStage.VaultEntered)) && l.VaultDoor >= 0 && m_Game.IsOpened(OpenKeys.Stage(JobStage.VaultOpen)))
                    foreach (var p in PlayerController.All)
                        if (!p.Downed && l.Plan.RoomAt(p.transform.position + Vector3.up * 0.3f)?.Id == l.VaultRoom)
                        {
                            SetStage(OpenKeys.Stage(JobStage.VaultEntered), true);
                            m_Game.Banner(Loc.Pack("banner.vault_entered", p.Nick));
                            break;
                        }
                return;
            }
            bool held = false;
            foreach (var p in PlayerController.All)
                if (Cage.HasKey(p)) { held = true; break; }
            SetStage(OpenKeys.Stage(JobStage.CageKeyHeld), held && !m_Game.ObjectiveDone);
        }

        void SetStage(int key, bool on)
        {
            if (on == m_Game.IsOpened(key)) return;
            if (on) m_Game.OpenedKeys.Add(key); else m_Game.OpenedKeys.Remove(key);
            m_Game.OpenedVersion++;
        }

        /// <summary>
        /// Server: E at the cage. With its key: free the hostage. Without: the hostage points out the guard who carries it —
        /// marked for the whole team (seen through walls) — or, if it lies about already, where it lies.
        /// </summary>
        internal void FreeHostageServer(PlayerController player, int prop)
        {
            var l = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || l == null || l.Objective != ObjectiveKind.Hostage || prop != l.Cage || m_Game.IsOpened(OpenKeys.CageOpen(prop))) return;
            var inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null) return;
            if (!inventory.TakeHeldServer(ItemCatalog.CageKey))
            {
                if (inventory.Backpack.Has(ItemCatalog.CageKey)) return; // in the backpack: take it in hand first
                SetStage(OpenKeys.Stage(JobStage.CageFound), true);
                PointOutKeyServer(player);
                return;
            }
            SetStage(OpenKeys.Stage(JobStage.CageFound), true);
            m_Game.OpenedKeys.Add(OpenKeys.CageOpen(prop));
            m_Game.OpenedVersion++;
            m_Game.Camp.PersonRescued();
            var cage = Interactable.Find(UseKind.Cage, prop);
            var at = cage != null ? cage.transform.position + cage.transform.forward * (HouseFeatures.CageSize / 2f + 0.5f) : l.Props[prop].Position;
            byte color = (byte)Mathf.Clamp(Objectives.HostageRewardColor, 0, ItemCatalog.Colors.Length - 1);
            m_Game.SpawnItemServer(ItemCatalog.Diamond, color, at + Vector3.up * 0.05f, 0f);
            m_Game.Banner(Loc.Pack("banner.hostage_free", player.Nick));
        }

        /// <summary>Server: the guard with the cage's key marked for everyone (a long mark), or the key's spot pinged if it lies about.</summary>
        void PointOutKeyServer(PlayerController player)
        {
            var carrier = Detector.Carrying(ItemCatalog.CageKey);
            if (carrier != null)
            {
                carrier.MarkServer(Session.ServerTimeF + KeyCarrierMark);
                m_Game.Link.BroadcastPing(player.ClientId, PingKind.Enemy, carrier.Position, carrier.NetId);
                m_Game.Banner(Loc.Pack("banner.hostage_points"));
                return;
            }
            var key = WorldItem.FirstOf(ItemCatalog.CageKey);
            if (key == null) return;
            m_Game.Link.BroadcastPing(player.ClientId, PingKind.Thing, key.transform.position, 0);
            m_Game.Banner(Loc.Pack("banner.hostage_points"));
        }
    }
}
