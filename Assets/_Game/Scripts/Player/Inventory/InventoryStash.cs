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
    /// The backpack and the team stash (Linus's backpack at a house's hatch, the board in the sewer): things in, out, about,
    /// burnt at the hatch, all at once.
    /// </summary>
    public sealed class InventoryStash
    {
        // what it takes from the run (null with no game)
        static Cargo Cargo => Run.Cargo;
        static bool InRun => Run.Active;
        static IItemSpawner Items => Run.Items;
        static GameSewer Sewer => Run.Sewer;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;

        readonly PlayerInventory m_Inv;

        internal InventoryStash(PlayerInventory owner)
        {
            m_Inv = owner;
        }

        public void RequestStash(int index, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestStash(index, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        public void RequestUnstash(InventoryEntry from, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestUnstash(from, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        public void RequestStashMove(InventoryEntry from, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestStashMove(from, x, y, rot);
        }

        public void RequestSellStashed(InventoryEntry from)
        {
            m_Inv.Link.RequestSellStashed(from);
            m_Inv.ShowFeedNoise();
        }

        public void RequestStashWorld(WorldItem item, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestStashWorld(item, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        public void RequestSellWorld(WorldItem item)
        {
            m_Inv.Link.RequestSellWorld(item);
            m_Inv.ShowFeedNoise();
        }

        public void RequestStashAll()
        {
            m_Inv.Link.RequestStashAll();
            m_Inv.ShowItemNoise();
        }

        /// <summary>An item of the team stash dropped into the world (like from the backpack).</summary>
        public void RequestDropStashed(InventoryEntry from, Vector3 position, float yaw)
        {
            m_Inv.Link.RequestDropStashed(from, position, yaw);
            m_Inv.ShowItemNoise();
        }

        /// <summary>Server: an item of the stash at this hatch dropped into the world.</summary>
        public void DropStashedServer(InventoryEntry from, Vector3 position, float yaw)
        {
            if (!AtHatch(out var stash) || stash.IndexOf(from) < 0) return;
            if (!ServerReach.Within(m_Inv.transform.position, position, PlayerInventory.ReachDistance))
                position = m_Inv.transform.position + m_Inv.transform.forward * 0.8f;
            stash.Take(from);
            m_Inv.ItemNoiseServer();
            Items?.SpawnItemServer(from.Shape, from.Color, position, yaw);
        }

        bool AtHatch(out TeamStash stash)
        {
            stash = m_Inv.CanAct && InRun ? Sewer.StashAt(m_Inv.transform.position) : null;
            return stash != null;
        }

        public void StashServer(int index, byte x, byte y, byte rot)
        {
            if (index < 0 || index >= m_Inv.Backpack.Entries.Count || !AtHatch(out var stash) || m_Inv.Backpack.Locked(index)) return;
            var e = m_Inv.Backpack.Entries[index];
            if (!stash.Add(e.Shape, e.Color, x, y, rot)) return;
            m_Inv.ItemNoiseServer();
            m_Inv.Backpack.Entries.RemoveAt(index);
            m_Inv.Backpack.Changed();
        }

        /// <summary>
        /// Every carried item into the first free spot, biggest first — of Linus's backpack when he is in reach (what does not
        /// fit stays in the backpack), else onto the car's floor when the car is (all of it: the floor has no end).
        /// </summary>
        public void StashAllServer()
        {
            var carried = m_Inv.Backpack.Entries.FindAll(e => Backpack.WornIn(e) == WearSlot.None); // (what is worn stays on)
            if (carried.Count == 0) return;
            if (!AtHatch(out var stash))
            {
                if (!InRun || View.Phase is not (RunPhase.Sewer or RunPhase.Playing) || TheCar == null || !m_Inv.CanAct ||
                    (TheCar.transform.position - m_Inv.transform.position).magnitude >= 5f) return;
                // at the car: onto its floor, round where the player stands
                Sewer.PutOnCarServer(carried.ConvertAll(e => (e.Shape, e.Color)), m_Inv.transform.position);
                m_Inv.ItemNoiseServer();
                m_Inv.Backpack.Entries.RemoveAll(e => !Backpack.Worn(e));
                m_Inv.Backpack.Changed();
                return;
            }
            if (stash.AddAll(carried, out var left) == 0) return;
            m_Inv.ItemNoiseServer();
            m_Inv.Backpack.Entries.RemoveAll(e => Backpack.WornIn(e) == WearSlot.None);
            m_Inv.Backpack.Entries.AddRange(left);
            m_Inv.Backpack.Changed();
        }

        public void UnstashServer(InventoryEntry from, byte x, byte y, byte rot)
        {
            if (!AtHatch(out var stash) || stash.IndexOf(from) < 0 || !m_Inv.Backpack.CanTake(from.Shape, rot, x, y)) return;
            stash.Take(from);
            m_Inv.ItemNoiseServer();
            m_Inv.Backpack.PlaceTaken(from.Shape, from.Color, x, y, rot, out var evicted);
            if (evicted is not { } held) return;
            if (stash.AddAll(new[] { held }, out _) == 0) // (no room for its shape there either: at the feet)
                Items?.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.6f + Vector3.up * 0.3f, 0f);
        }

        public void StashMoveServer(InventoryEntry from, byte x, byte y, byte rot)
        {
            if (AtHatch(out var stash)) stash.Move(from, x, y, rot);
        }

        /// <summary>Server: a thing from the entry hatch's stash dropped on its burn zone becomes fuel (tools too).</summary>
        public void SellStashedServer(InventoryEntry from)
        {
            if (ItemCatalog.Unburnable(from.Shape) || !AtHatch(out var stash) || !InRun || !Sewer.CanBurnStashAt(m_Inv.transform.position, stash) || !stash.Take(from)) return;
            m_Inv.FeedNoiseServer();
            Sewer.BurnServer(m_Inv.GetComponent<PlayerController>(), from.Value);
        }

        public void StashWorldServer(WorldItem item, byte x, byte y, byte rot)
        {
            if (!m_Inv.InReach(item) || !AtHatch(out var stash) || !stash.Add(item.Shape, item.Color, x, y, rot)) return;
            Session.Despawn(item.gameObject);
            m_Inv.ItemNoiseServer();
        }

        /// <summary>Server: a thing on the floor dragged onto the entry hatch's burn zone becomes fuel.</summary>
        public void SellWorldServer(WorldItem item)
        {
            if (!m_Inv.InReach(item) || !InRun || !Sewer.CanBurnAt(m_Inv.transform.position) || ItemCatalog.Unburnable(item.Shape)) return;
            int fuel = item.Value;
            byte shape = item.Shape, color = item.Color;
            Session.Despawn(item.gameObject);
            m_Inv.FeedNoiseServer();
            if (Sewer.AtCar(m_Inv.transform.position)) Sewer.GrindServer(m_Inv.GetComponent<PlayerController>(), shape, color);
            else Sewer.BurnServer(m_Inv.GetComponent<PlayerController>(), fuel);
        }
    }
}
