using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Vehicles;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The backpack and the car's workbench (<see cref="GameManager.Bench"/>): things onto it, off it, about on it, «combine»;
    /// and the car's crates (<see cref="GameManager.Crates"/>) the same way, each by its number.
    /// </summary>
    public sealed class InventoryBench
    {
        // what it takes from the run (null with no game)
        static TeamStash Bench => Run.Bench;
        static GameCrafting Crafting => Run.Crafting;
        static bool InRun => Run.Active;
        static IItemSpawner Items => Run.Items;
        static GameUpgradeBench UpgradeBench => Run.UpgradeBench;

        readonly PlayerInventory m_Inv;

        internal InventoryBench(PlayerInventory owner)
        {
            m_Inv = owner;
        }

        public void RequestBench(int index, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestBench(index, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        public void RequestUnbench(InventoryEntry from, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestUnbench(from, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        public void RequestBenchMove(InventoryEntry from, byte x, byte y, byte rot) => m_Inv.Link.RequestBenchMove(from, x, y, rot);

        public void RequestCombine()
        {
            m_Inv.Link.RequestCombine();
            m_Inv.Player.Noise.ShowNoise(UseNoise.Radius(Audio.GameSound.Craft, Configs.Tuning.Player.Noise));
        }

        bool AtBench(out TeamStash bench)
        {
            bench = m_Inv.CanAct && InRun && Crafting.AtBench(m_Inv.transform.position) ? Bench : null;
            return bench != null;
        }

        /// <summary>Server: a thing of the backpack onto the bench.</summary>
        public void BenchServer(int index, byte x, byte y, byte rot)
        {
            if (index < 0 || index >= m_Inv.Backpack.Entries.Count || !AtBench(out var bench) || m_Inv.Backpack.Locked(index)) return;
            var e = m_Inv.Backpack.Entries[index];
            if (!bench.Add(e.Shape, e.Color, x, y, rot)) return;
            m_Inv.ItemNoiseServer();
            m_Inv.Backpack.Entries.RemoveAt(index);
            m_Inv.Backpack.Changed();
        }

        /// <summary>Server: a thing of the bench into the backpack.</summary>
        public void UnbenchServer(InventoryEntry from, byte x, byte y, byte rot)
        {
            if (!AtBench(out var bench) || bench.IndexOf(from) < 0 || !m_Inv.Backpack.CanTake(from.Shape, rot, x, y)) return;
            bench.Take(from);
            m_Inv.ItemNoiseServer();
            // (into a busy hand: the held thing makes way, like from the stash; with no room for it, it goes onto the bench)
            m_Inv.Backpack.PlaceTaken(from.Shape, from.Color, x, y, rot, out var evicted);
            if (evicted is not { } held) return;
            if (bench.AddAll(new[] { held }, out _) == 0)
                Items?.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.6f + UnityEngine.Vector3.up * 0.3f, 0f);
        }

        public void BenchMoveServer(InventoryEntry from, byte x, byte y, byte rot)
        {
            if (AtBench(out var bench)) bench.Move(from, x, y, rot);
        }

        public void CombineServer()
        {
            if (m_Inv.CanAct) Crafting?.CombineServer(m_Inv.Player);
        }

        public void RequestCrate(int crate, int index, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestCrate((byte)crate, index, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        public void RequestUncrate(int crate, InventoryEntry from, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestUncrate((byte)crate, from, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        public void RequestCrateMove(int crate, InventoryEntry from, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestCrateMove((byte)crate, from, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        /// <summary>The crate of this number stands in the stack and is in reach (and the player can act).</summary>
        bool AtCrate(int number, out TeamStash crate)
        {
            crate = m_Inv.CanAct && InRun && UpgradeBench.AtCrate(m_Inv.transform.position, number) ? UpgradeBench.Crate(number) : null;
            return crate != null;
        }

        /// <summary>Server: a thing of the backpack into a crate.</summary>
        public void CrateServer(int number, int index, byte x, byte y, byte rot)
        {
            if (index < 0 || index >= m_Inv.Backpack.Entries.Count || !AtCrate(number, out var crate) || m_Inv.Backpack.Locked(index)) return;
            var e = m_Inv.Backpack.Entries[index];
            if (!crate.Add(e.Shape, e.Color, x, y, rot)) return;
            m_Inv.ItemNoiseServer();
            m_Inv.Backpack.Entries.RemoveAt(index);
            m_Inv.Backpack.Changed();
        }

        /// <summary>Server: a thing of a crate into the backpack.</summary>
        public void UncrateServer(int number, InventoryEntry from, byte x, byte y, byte rot)
        {
            if (!AtCrate(number, out var crate) || crate.IndexOf(from) < 0 || !m_Inv.Backpack.CanTake(from.Shape, rot, x, y)) return;
            crate.Take(from);
            m_Inv.ItemNoiseServer();
            // (into a busy hand: the held thing makes way; with no room for it, it goes into the crate, else the floor)
            m_Inv.Backpack.PlaceTaken(from.Shape, from.Color, x, y, rot, out var evicted);
            if (evicted is not { } held) return;
            if (crate.AddAll(new[] { held }, out _) == 0)
                Items?.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.6f + UnityEngine.Vector3.up * 0.3f, 0f);
        }

        /// <summary>A grid a thing goes between with <see cref="CrateMoveServer"/>: a crate of the stack, or the workbench (<see cref="CarCrates.Bench"/>).</summary>
        bool AtGrid(int number, out TeamStash grid)
        {
            if (number == CarCrates.Bench) return AtBench(out grid);
            return AtCrate(number, out grid);
        }

        /// <summary>
        /// Server: a thing between the car's grids — to other cells of its crate, into another crate of the stack, between
        /// a crate and the workbench (<see cref="CarCrates.Bench"/>, so its things are laid out for the bench straight from
        /// the crates). <paramref name="number"/> = (<see cref="CarCrates.Pair"/>) the source's number × 16 + the target's.
        /// </summary>
        public void CrateMoveServer(int number, InventoryEntry from, byte x, byte y, byte rot)
        {
            var (of, to) = CarCrates.Unpair(number);
            if (!AtGrid(of, out var source) || !AtGrid(to, out var crate) || source.IndexOf(from) < 0) return;
            if (source == crate) { crate.Move(from, x, y, rot); return; }
            if (!crate.Add(from.Shape, from.Color, x, y, rot)) return;
            source.Take(from);
            m_Inv.ItemNoiseServer();
        }
    }
}
