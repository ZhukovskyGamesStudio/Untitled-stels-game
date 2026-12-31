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
    /// The camp of survivors (Docs/Metaprogression.md): the host's all-time progress (<see cref="MetaProgress"/>). The server
    /// loads it from the host's file when it binds, counts into it as the run goes — a house cleared once the team gets to
    /// the next one, every item that becomes fuel, every hostage freed, every big vault opened — and saves it a moment after it changes and when the
    /// session ends; the network twin sends it to the others (<see cref="ApplyCamp"/>). Levels come from
    /// <see cref="MetaRules"/> and the camp's config (<see cref="Configs.Tuning.Meta"/>).
    /// </summary>
    public sealed class GameCamp
    {
        readonly GameManager m_Game;

        internal GameCamp(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Seconds a change waits before it is written (a shredder chewing a pile changes the camp every few frames).</summary>
        const float CampSaveDelay = 2f;

        string m_CampPath;

        int m_CampSaved;

        float m_CampDirtySince = -1f;

        /// <summary>The car left a house for the next one: the house counts once it gets there.</summary>
        internal bool CampHousePending;

        /// <summary>Client: the host's camp (<see cref="MetaProgress.Pack"/>).</summary>
        public void ApplyCamp(int[] packed) => m_Game.Camp.Apply(packed);

        /// <summary>Server, on binding: the host's camp from its file (<see cref="DevFlags.CampFile"/>: the autopilot keeps none).</summary>
        internal void LoadCampServer()
        {
            m_CampPath = DevFlags.CampFile ?? MetaSave.DefaultPath;
            m_Game.Camp.Apply(string.IsNullOrEmpty(m_CampPath) ? null : MetaSave.Load(m_CampPath).Pack());
            m_CampSaved = m_Game.Camp.Version;
            m_CampDirtySince = -1f;
            CampHousePending = false;
            Debug.Log($"[Camp] {(string.IsNullOrEmpty(m_CampPath) ? "in memory only" : m_CampPath)}: houses {m_Game.Camp.Count(CampBuilding.Hr)}, " +
                      $"burned {m_Game.Camp.Count(CampBuilding.Storehouse)}, rescued {m_Game.Camp.Count(CampBuilding.Barracks)}, parts {m_Game.Camp.Count(CampBuilding.Reactor)}, vaults {m_Game.Camp.Count(CampBuilding.Radio)}");
        }

        /// <summary>Server, every frame: a change is written once it has settled for <see cref="CampSaveDelay"/>.</summary>
        internal void UpdateCampServer()
        {
            if (m_Game.Errand >= 0 && MetaRules.ErrandDone(m_Game.Camp, m_Game.Errand, m_Game.ErrandTarget))
            {
                Debug.Log($"[Camp] the chief's errand done: {(CampBuilding)m_Game.Errand} {m_Game.Camp.Count((CampBuilding)m_Game.Errand)}/{m_Game.ErrandTarget}");
                (m_Game.Errand, m_Game.ErrandTarget) = (-1, 0);
            }
            if (m_Game.Camp.Version == m_CampSaved) { m_CampDirtySince = -1f; return; }
            if (m_CampDirtySince < 0f) m_CampDirtySince = Time.unscaledTime;
            if (Time.unscaledTime - m_CampDirtySince >= CampSaveDelay) SaveCampServer();
        }

        /// <summary>Server: the camp to the host's file now, if it changed (also when the session ends).</summary>
        internal void SaveCampServer()
        {
            if (!m_Game.IsServerSide || m_Game.Camp.Version == m_CampSaved) return;
            m_CampSaved = m_Game.Camp.Version;
            m_CampDirtySince = -1f;
            if (!string.IsNullOrEmpty(m_CampPath)) MetaSave.Save(m_CampPath, m_Game.Camp);
        }

        /// <summary>Server: the car drives off for the next house — from a house (not the run's first drive), it counts on arrival.</summary>
        internal void NoteDepartureForCampServer(bool fromHouse) => CampHousePending = fromHouse;

        /// <summary>Server: the car got to the next house — the house it left counts as cleared.</summary>
        internal void NoteArrivalForCampServer()
        {
            if (!CampHousePending) return;
            CampHousePending = false;
            m_Game.Camp.HouseCleared();
        }

        /// <summary>Server: <paramref name="count"/> items became fuel (the shredder, the entry hatch's fire).</summary>
        internal void NoteBurnedForCampServer(int count)
        {
            if (count > 0) m_Game.Camp.ItemsBurned(count);
        }

        /// <summary>
        /// Server: may <paramref name="player"/> pick <paramref name="pick"/> at <paramref name="building"/>'s stand now — the
        /// team in the camp, the player out of the start screen and in reach of the stand, the building's level has it open
        /// (<see cref="MetaRules.PickOpen"/>; taking nothing is always allowed there).
        /// </summary>
        public bool CampPickAllowed(PlayerController player, CampBuilding building, int pick)
        {
            if (player == null || player.Choosing || !m_Game.InCamp || !MetaRules.PickOpen(building, pick, m_Game.Camp, GameManager.CampRules)) return false;
            return Stealth.Level.CampStand.Near(building, player.transform.position) != null;
        }

        /// <summary>Server: the car leaves the camp — everyone keeps what they picked at the stands (given in the camp already: <see cref="PlayerLoadout.CampItemsServer"/>).</summary>
        internal void GiveCampLoadoutsServer()
        {
            foreach (var p in PlayerController.All)
                if (p.IsSpawned && !p.Downed) p.Loadout.LeaveCampServer();
        }

        /// <summary>Server, a cheat: <paramref name="building"/> straight to <paramref name="level"/> (its counter to that level's threshold).</summary>
        public void CheatCampServer(CampBuilding building, int level)
        {
            if (!m_Game.IsServerSide || (int)building >= MetaProgress.BuildingCount) return;
            m_Game.Camp.Set(building, MetaRules.CountFor(building, level, GameManager.CampRules));
        }

        /// <summary>Server: the camp from nothing again (the cheat, the menu's «reset the camp»), saved a moment later.</summary>
        public void ResetCampServer()
        {
            if (!m_Game.IsServerSide) return;
            m_Game.Camp.Clear();
            Debug.Log("[Camp] reset");
        }

        /// <summary>
        /// Server: a player used an offer of a sewer stall (<see cref="Stealth.Level.SewerStallView"/>, M10) — the draftsman's blueprint
        /// into the backpack (or onto the counter when it is full), the collector's two things a colour lower onto the counter
        /// for the coloured loot thing in hand. The stall must stand now (the host's camp) and not have made its one deal.
        /// </summary>
        internal void StallServer(PlayerController player, int index)
        {
            if (m_Game.Phase == RunPhase.Failed) return;
            int depth = Stealth.Level.SewerStallRules.DepthOf(index), slot = Stealth.Level.SewerStallRules.SlotOf(index);
            var stall = Stealth.Level.SewerStallView.Of(depth);
            if (stall == null || m_Game.IsOpened(OpenKeys.Stall(depth))) return;
            int kind = stall.Kind;
            if (kind < 0 || !Stealth.Level.SewerStallRules.Belongs((SewerStall)kind, slot)) return;
            var inv = player.GetComponent<PlayerInventory>();
            if (inv == null) return;
            switch ((SewerStall)kind)
            {
                case SewerStall.Draftsman:
                {
                    int recipe = stall.Offer(slot);
                    if (recipe < 0) return;
                    if (!inv.GiveServer(Stealth.Items.ItemCatalog.Blueprint, (byte)recipe))
                        m_Game.SpawnItemServer(Stealth.Items.ItemCatalog.Blueprint, (byte)recipe, stall.GivePoint(0), stall.transform.eulerAngles.y);
                    break;
                }
                case SewerStall.Collector:
                {
                    int hand = inv.Backpack.HandIndex();
                    if (hand < 0) return;
                    var held = inv.Items[hand];
                    if (!Stealth.Level.SewerStallRules.CanTrade(held.Shape, held.Color)) return;
                    if (!inv.Upgrades.UseUpServer(new System.Collections.Generic.List<int> { hand })) return;
                    var give = Stealth.Level.SewerStallRules.Trade(held.Color, m_Game.RunSeed, depth);
                    for (int i = 0; i < give.Count; i++)
                        m_Game.SpawnItemServer(give[i].shape, give[i].color, stall.GivePoint(i), stall.transform.eulerAngles.y + 90f);
                    break;
                }
                default: return; // the stranger has nothing yet
            }
            m_Game.OpenedKeys.Add(OpenKeys.Stall(depth));
        }

        /// <summary>Client: the host's <see cref="PartHouse"/>.</summary>
        public void ApplyPartHouse(int house) => m_Game.PartHouse = house;

        /// <summary>Server: is a reactor part anywhere — in a backpack, the car's bed, the mule's box, a house.</summary>
        bool PartAboutServer()
        {
            foreach (var item in WorldItem.All) if (item != null && item.Shape == ItemCatalog.Reactor) return true;
            foreach (var p in PlayerController.All)
                if (p != null && p.GetComponent<PlayerInventory>() is { } inv && inv.Backpack.Carries(ItemCatalog.Reactor)) return true;
            foreach (var c in m_Game.Cargo.Items) if (c.Shape == ItemCatalog.Reactor) return true;
            foreach (var stash in new[] { m_Game.Stash, m_Game.Bench })
                foreach (var e in stash.Items) if (e.Shape == ItemCatalog.Reactor) return true;
            foreach (var crate in m_Game.Crates)
                foreach (var e in crate.Items) if (e.Shape == ItemCatalog.Reactor) return true;
            return m_Game.Reconnects.HoldsServer(ItemCatalog.Reactor);
        }

        /// <summary>
        /// Server, a new house: the reactor part the run's distance has earned lies in it (<see cref="MetaRules.PartToSpawn"/>:
        /// the next part not handed over, once the run spent its distance on drives, while no part is about), on a spot the
        /// loot left free; with none about any more (burned, left behind) the courier stops waiting.
        /// </summary>
        internal void SpawnReactorPartServer(LevelLayout layout, int seed, List<LootPlanner.Loot> loot)
        {
            bool about = PartAboutServer();
            if (!about) m_Game.PartHouse = -1;
            else if (m_Game.PartHouse < 0) m_Game.PartHouse = m_Game.Level.Index; // one came some other way (a cheat): the courier waits from the next house
            int part = MetaRules.PartToSpawn(m_Game.Camp, m_Game.Run.FuelSpent, about, GameManager.CampRules);
            if (part < 0) return;
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.ReactorPart, 0));
            var spots = LootPlanner.Extras(layout, rng, 1, loot, Tuning.Level.Loot.MinSpacing);
            if (spots.Count == 0) return;
            m_Game.SpawnItemServer(ItemCatalog.Reactor, (byte)part, spots[0], rng.Next(360));
            m_Game.PartHouse = m_Game.Level.Index;
            Debug.Log($"[Camp] reactor part {part + 1} lies in house {m_Game.Level.Index} (fuel spent {m_Game.Run.FuelSpent})");
        }

        /// <summary>
        /// Server: a player hands a reactor part from the backpack to the courier in the sewer under house
        /// <paramref name="depth"/>: it goes to the camp — the reactor has one more part.
        /// </summary>
        internal void CourierServer(PlayerController player, int depth)
        {
            if (m_Game.Phase == RunPhase.Failed || !MetaRules.CourierHere(m_Game.PartHouse, depth)) return;
            var inv = player.GetComponent<PlayerInventory>();
            if (inv == null || !inv.TakeServer(ItemCatalog.Reactor)) return;
            m_Game.Camp.PartDelivered();
            m_Game.PartHouse = -1;
            Debug.Log($"[Camp] reactor part handed to the courier: {m_Game.Camp.Count(CampBuilding.Reactor)} parts");
        }

        /// <summary>Client: the host's errand.</summary>
        public void ApplyErrand(int building, int target, bool fromCar) => (m_Game.Errand, m_Game.ErrandTarget, m_Game.ErrandFromCar) = (building, target, fromCar);

        /// <summary>
        /// Server: a player talked to the chief, or to the AI over the car's terminal (<paramref name="fromCar"/>) — in the camp
        /// with no errand taken, the team gets the camp's nearest goal.
        /// </summary>
        internal void ChiefServer(bool fromCar)
        {
            if (!m_Game.InCamp || m_Game.Errand >= 0) return;
            var (building, target) = MetaRules.ChiefErrand(m_Game.Camp, GameManager.CampRules);
            if (building < 0) return;
            (m_Game.Errand, m_Game.ErrandTarget, m_Game.ErrandFromCar) = (building, target, fromCar);
            Debug.Log($"[Camp] the chief's errand: {(CampBuilding)building} {m_Game.Camp.Count((CampBuilding)building)}/{target}");
        }

        void OnApplicationQuit() => SaveCampServer();
    }
}
