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
    /// and the trunk's shelves (<see cref="GameManager.Shelves"/>) the same way, each by its number.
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

        public void RequestBench(int index, byte x, byte y, byte rot) => m_Inv.Link.RequestBench(index, x, y, rot);

        public void RequestUnbench(InventoryEntry from, byte x, byte y, byte rot) => m_Inv.Link.RequestUnbench(from, x, y, rot);

        public void RequestBenchMove(InventoryEntry from, byte x, byte y, byte rot) => m_Inv.Link.RequestBenchMove(from, x, y, rot);

        public void RequestCombine() => m_Inv.Link.RequestCombine();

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
            m_Inv.Backpack.Entries.RemoveAt(index);
            m_Inv.Backpack.Changed();
        }

        /// <summary>Server: a thing of the bench into the backpack.</summary>
        public void UnbenchServer(InventoryEntry from, byte x, byte y, byte rot)
        {
            if (!AtBench(out var bench) || bench.IndexOf(from) < 0 || !m_Inv.Backpack.CanTake(from.Shape, rot, x, y)) return;
            bench.Take(from);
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

        public void RequestShelf(int shelf, int index, byte x, byte y, byte rot) => m_Inv.Link.RequestShelf((byte)shelf, index, x, y, rot);

        public void RequestUnshelf(int shelf, InventoryEntry from, byte x, byte y, byte rot) => m_Inv.Link.RequestUnshelf((byte)shelf, from, x, y, rot);

        public void RequestShelfMove(int shelf, InventoryEntry from, byte x, byte y, byte rot) => m_Inv.Link.RequestShelfMove((byte)shelf, from, x, y, rot);

        /// <summary>The shelf of this number is fitted and in reach (and the player can act).</summary>
        bool AtShelf(int number, out TeamStash shelf)
        {
            shelf = m_Inv.CanAct && InRun && UpgradeBench.AtShelf(m_Inv.transform.position, number) ? UpgradeBench.Shelf(number) : null;
            return shelf != null;
        }

        /// <summary>Server: a thing of the backpack onto a shelf.</summary>
        public void ShelfServer(int number, int index, byte x, byte y, byte rot)
        {
            if (index < 0 || index >= m_Inv.Backpack.Entries.Count || !AtShelf(number, out var shelf) || m_Inv.Backpack.Locked(index)) return;
            var e = m_Inv.Backpack.Entries[index];
            if (!shelf.Add(e.Shape, e.Color, x, y, rot)) return;
            m_Inv.Backpack.Entries.RemoveAt(index);
            m_Inv.Backpack.Changed();
        }

        /// <summary>Server: a thing of a shelf into the backpack.</summary>
        public void UnshelfServer(int number, InventoryEntry from, byte x, byte y, byte rot)
        {
            if (!AtShelf(number, out var shelf) || shelf.IndexOf(from) < 0 || !m_Inv.Backpack.CanTake(from.Shape, rot, x, y)) return;
            shelf.Take(from);
            // (into a busy hand: the held thing makes way; with no room for it, it goes onto the shelf, else the floor)
            m_Inv.Backpack.PlaceTaken(from.Shape, from.Color, x, y, rot, out var evicted);
            if (evicted is not { } held) return;
            if (shelf.AddAll(new[] { held }, out _) == 0)
                Items?.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.6f + UnityEngine.Vector3.up * 0.3f, 0f);
        }

        public void ShelfMoveServer(int number, InventoryEntry from, byte x, byte y, byte rot)
        {
            if (AtShelf(number, out var shelf)) shelf.Move(from, x, y, rot);
        }
    }
}
