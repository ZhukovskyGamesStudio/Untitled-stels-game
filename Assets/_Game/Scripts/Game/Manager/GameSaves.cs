using System;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The run on the host's disk (server): saved whenever the team arrives at a house, continued from there — the same house,
    /// the team beside the car in its basement with what it had on arriving —, and gone once the run has failed. Leaving in the
    /// middle of a house or a drive goes back to the last arrival.
    /// </summary>
    public sealed class GameSaves
    {
        readonly GameManager m_Game;

        internal GameSaves(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>This run's name among the saves; null — not saved yet.</summary>
        string m_Id;

        /// <summary>Server, a new run: it gets a save of its own at its first house.</summary>
        internal void BeginRunServer() => m_Id = null;

        /// <summary>Server: the run has failed — it cannot be continued.</summary>
        internal void ForgetServer()
        {
            RunSaves.Delete(m_Id);
            m_Id = null;
        }

        /// <summary>Server: the team has arrived at a house (not the autopilot's runs: their player's saves are left alone).</summary>
        internal void SaveServer()
        {
            if (DevFlags.SkipLobby || m_Game.Phase != RunPhase.Playing || Session.Launcher?.Lobby is not { } lobby) return;
            m_Id ??= Guid.NewGuid().ToString("N");
            var save = Capture(lobby);
            if (RunSaves.Write(save)) Debug.Log($"[Save] run {m_Id} saved at house {save.House} ({save.Team.Count} in the team)");
        }

        RunSave Capture(LobbyState lobby)
        {
            var level = m_Game.Level;
            var run = m_Game.Run;
            // (what the shredder still chews was fed: it is fuel)
            int chewed = 0;
            foreach (var piece in m_Game.Shredder.Pile) chewed += Items.ItemCatalog.Value(piece.Shape, piece.Color);
            var save = new RunSave
            {
                Id = m_Id,
                SavedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Steam = Session.Launcher.OverSteam,
                RunSeed = level.RunSeed,
                HouseSeed = level.Seed,
                House = level.Index,
                Lane = level.Lane,
                Players = level.Players,
                Terms = level.Terms,
                Collected = run.Collected + chewed,
                RunTotal = run.RunTotal + chewed,
                Penalties = run.Penalties,
                FuelSpent = run.FuelSpent,
                Recipes = m_Game.KnownRecipes,
                Combines = m_Game.Crafting.Combines,
                Upgrades = m_Game.Upgrades.Pack(),
                TeleportCharge = m_Game.TeleportCharge,
                Cassette = m_Game.Cassette,
                PartHouse = m_Game.PartHouse,
                Errand = m_Game.Errand,
                ErrandTarget = m_Game.ErrandTarget,
                ErrandFromCar = m_Game.ErrandFromCar,
                Cargo = RunSave.Keep(m_Game.Cargo.Items),
                Stash = RunSave.Keep(m_Game.Stash.Items),
                Bench = RunSave.Keep(m_Game.Bench.Items),
            };
            foreach (var crate in m_Game.Crates) save.Crates.Add(new SavedCrate { Items = RunSave.Keep(crate.Items) });
            foreach (var m in lobby.Members)
            {
                var member = new SavedMember { Slot = m.Slot, Id = m.Id, Name = m.Name, Host = m.IsHost };
                // whoever is out of the game now keeps what they had (one just back is still without it)
                if (!m_Game.Reconnects.KeptServer(member)) KeepPlayer(member);
                save.Team.Add(member);
            }
            return save;
        }

        static void KeepPlayer(SavedMember member)
        {
            foreach (var p in PlayerController.All)
            {
                if (p.Slot != member.Slot || !p.TryGetComponent<PlayerInventory>(out var inventory)) continue;
                member.Items = RunSave.Keep(inventory.SnapshotServer());
                member.Traumas = (int)p.Traumas;
                member.Radio = (int)p.LoadoutRadio;
                (member.Class, member.StartItem) = (p.LoadoutClass, p.LoadoutItem);
                return;
            }
        }

        /// <summary>
        /// Server: a saved run goes on from the house it was saved at. Who is not here yet finds their things on joining
        /// (<see cref="GameReconnects"/>).
        /// </summary>
        internal void ContinueServer(RunSave save)
        {
            m_Id = save.Id;
            m_Game.m_RunSeed = save.RunSeed;
            m_Game.m_Run.Continue(save.Collected, save.RunTotal, save.Penalties, save.FuelSpent);
            int parts = m_Game.Camp.Count(CampBuilding.Reactor);
            m_Game.Upgrades.Apply(save.Upgrades);
            m_Game.UpgradeBench.FitStash();
            m_Game.Stash.ApplyReplicated(RunSave.Back(save.Stash, parts));
            m_Game.Bench.ApplyReplicated(RunSave.Back(save.Bench, parts));
            for (int i = 0; i < m_Game.Crates.Length && i < save.Crates.Count; i++) m_Game.Crates[i].ApplyReplicated(RunSave.Back(save.Crates[i].Items, parts));
            m_Game.Cargo.ApplyReplicated(RunSave.Back(save.Cargo, parts));
            m_Game.KnownRecipes = save.Recipes;
            m_Game.Crafting.Combines = save.Combines;
            m_Game.TeleportCharge = save.TeleportCharge;
            m_Game.Cassette = save.Cassette;
            m_Game.PartHouse = save.PartHouse;
            m_Game.CampSite.ApplyErrand(save.Errand, save.ErrandTarget, save.ErrandFromCar);
            m_Game.Reconnects.KeepTeamServer(save.Team, parts); // (before the house: a reactor part among their things is not laid in it again)
            m_Game.Starts.StartLevel(save.House, save.Lane, save.HouseSeed, save.Players);
            m_Game.Reconnects.HandOutServer();
            m_Game.Banner(Loc.Pack("banner.house", save.House + 1));
            Debug.Log($"[Save] run {m_Id} continued at house {save.House}");
        }
    }
}
