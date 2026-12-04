using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The camp of survivors (Docs/Metaprogression.md): the host's all-time progress (<see cref="MetaProgress"/>). The server
    /// loads it from the host's file when it binds, counts into it as the run goes — a house cleared once the team gets to
    /// the next one, every item that becomes fuel, every hostage freed — and saves it a moment after it changes and when the
    /// session ends; the network twin sends it to the others (<see cref="ApplyCamp"/>). Levels come from
    /// <see cref="MetaRules"/> and the camp's config (<see cref="Configs.Tuning.Meta"/>).
    /// </summary>
    public partial class GameManager
    {
        /// <summary>Seconds a change waits before it is written (a shredder chewing a pile changes the camp every few frames).</summary>
        const float CampSaveDelay = 2f;

        /// <summary>The camp's progress: the host's own, a copy from the host on the others.</summary>
        public MetaProgress Camp { get; } = new();

        /// <summary>The camp's tuning (thresholds, unlocks).</summary>
        public static MetaSettings CampRules => Configs.Tuning.Meta.Rules;

        string m_CampPath;
        int m_CampSaved;
        float m_CampDirtySince = -1f;
        /// <summary>The car left a house for the next one: the house counts once it gets there.</summary>
        bool m_CampHousePending;

        /// <summary>Client: the host's camp (<see cref="MetaProgress.Pack"/>).</summary>
        public void ApplyCamp(int[] packed) => Camp.Apply(packed);

        /// <summary>Server, on binding: the host's camp from its file (<see cref="DevFlags.CampFile"/>: the autopilot keeps none).</summary>
        void LoadCampServer()
        {
            m_CampPath = DevFlags.CampFile ?? MetaSave.DefaultPath;
            Camp.Apply(string.IsNullOrEmpty(m_CampPath) ? null : MetaSave.Load(m_CampPath).Pack());
            m_CampSaved = Camp.Version;
            m_CampDirtySince = -1f;
            m_CampHousePending = false;
            Debug.Log($"[Camp] {(string.IsNullOrEmpty(m_CampPath) ? "in memory only" : m_CampPath)}: houses {Camp.Count(CampBuilding.Hr)}, " +
                      $"burned {Camp.Count(CampBuilding.Storehouse)}, rescued {Camp.Count(CampBuilding.Barracks)}, parts {Camp.Count(CampBuilding.Reactor)}");
        }

        /// <summary>Server, every frame: a change is written once it has settled for <see cref="CampSaveDelay"/>.</summary>
        void UpdateCampServer()
        {
            if (Camp.Version == m_CampSaved) { m_CampDirtySince = -1f; return; }
            if (m_CampDirtySince < 0f) m_CampDirtySince = Time.unscaledTime;
            if (Time.unscaledTime - m_CampDirtySince >= CampSaveDelay) SaveCampServer();
        }

        /// <summary>Server: the camp to the host's file now, if it changed (also when the session ends).</summary>
        void SaveCampServer()
        {
            if (!m_IsServer || Camp.Version == m_CampSaved) return;
            m_CampSaved = Camp.Version;
            m_CampDirtySince = -1f;
            if (!string.IsNullOrEmpty(m_CampPath)) MetaSave.Save(m_CampPath, Camp);
        }

        /// <summary>Server: the car drives off for the next house — from a house (not the run's first drive), it counts on arrival.</summary>
        void NoteDepartureForCampServer(bool fromHouse) => m_CampHousePending = fromHouse;

        /// <summary>Server: the car got to the next house — the house it left counts as cleared.</summary>
        void NoteArrivalForCampServer()
        {
            if (!m_CampHousePending) return;
            m_CampHousePending = false;
            Camp.HouseCleared();
        }

        /// <summary>Server: <paramref name="count"/> items became fuel (the shredder, the entry hatch's fire).</summary>
        void NoteBurnedForCampServer(int count)
        {
            if (count > 0) Camp.ItemsBurned(count);
        }

        /// <summary>
        /// Server: may <paramref name="player"/> pick <paramref name="pick"/> at <paramref name="building"/>'s stand now — the
        /// team in the camp, the player out of the start screen and in reach of the stand, the building's level has it open
        /// (<see cref="MetaRules.PickOpen"/>; taking nothing is always allowed there).
        /// </summary>
        public bool CampPickAllowed(PlayerController player, CampBuilding building, int pick)
        {
            if (player == null || player.Choosing || !InCamp || !MetaRules.PickOpen(building, pick, Camp, CampRules)) return false;
            var stand = Stealth.Level.CampStand.Of(building);
            return stand != null && ServerReach.WithinFlat(player.transform.position, stand.Point, stand.Reach + 0.6f);
        }

        /// <summary>Server: the car leaves the camp — everyone in it gets what they picked at the stands (every run anew).</summary>
        void GiveCampLoadoutsServer()
        {
            foreach (var p in PlayerController.All)
                if (p.IsSpawned && !p.KnockedOut) p.GiveLoadoutServer();
        }

        /// <summary>Server, a cheat: <paramref name="building"/> straight to <paramref name="level"/> (its counter to that level's threshold).</summary>
        public void CheatCampServer(CampBuilding building, int level)
        {
            if (!m_IsServer || (int)building >= MetaProgress.BuildingCount) return;
            Camp.Set(building, MetaRules.CountFor(building, level, CampRules));
        }

        /// <summary>Server: the camp from nothing again (the cheat, the menu's «reset the camp»), saved a moment later.</summary>
        public void ResetCampServer()
        {
            if (!m_IsServer) return;
            Camp.Clear();
            Debug.Log("[Camp] reset");
        }

        /// <summary>
        /// Server: a player used an offer of a sewer stall (<see cref="Stealth.Level.SewerStallView"/>, M10) — the draftsman's blueprint
        /// into the backpack (or onto the counter when it is full), the collector's two things a colour lower onto the counter
        /// for the coloured loot thing in hand. The stall must stand now (the host's camp) and not have made its one deal.
        /// </summary>
        void StallServer(PlayerController player, int index)
        {
            if (Phase == RunPhase.Failed) return;
            int depth = Stealth.Level.SewerStallRules.DepthOf(index), slot = Stealth.Level.SewerStallRules.SlotOf(index);
            var stall = Stealth.Level.SewerStallView.Of(depth);
            if (stall == null || IsOpened(OpenKeys.Stall(depth))) return;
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
                        SpawnItemServer(Stealth.Items.ItemCatalog.Blueprint, (byte)recipe, stall.GivePoint(0), stall.transform.eulerAngles.y);
                    break;
                }
                case SewerStall.Collector:
                {
                    int hand = inv.HandIndex();
                    if (hand < 0) return;
                    var held = inv.Items[hand];
                    if (!Stealth.Level.SewerStallRules.CanTrade(held.Shape, held.Color)) return;
                    if (!inv.TakeServer(new System.Collections.Generic.List<int> { hand })) return;
                    var give = Stealth.Level.SewerStallRules.Trade(held.Color, RunSeed, depth);
                    for (int i = 0; i < give.Count; i++)
                        SpawnItemServer(give[i].shape, give[i].color, stall.GivePoint(i), stall.transform.eulerAngles.y + 90f);
                    break;
                }
                default: return; // the stranger has nothing yet
            }
            m_Opened.Add(OpenKeys.Stall(depth));
            OpenedVersion++;
        }

        void OnApplicationQuit() => SaveCampServer();
    }
}
