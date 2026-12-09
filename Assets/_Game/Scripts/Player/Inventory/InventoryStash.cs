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
        readonly PlayerInventory m_Inv;

        internal InventoryStash(PlayerInventory owner)
        {
            m_Inv = owner;
        }

        public void RequestStash(int index, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestStash(index, x, y, rot);
        }

        public void RequestUnstash(InventoryEntry from, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestUnstash(from, x, y, rot);
        }

        public void RequestStashMove(InventoryEntry from, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestStashMove(from, x, y, rot);
        }

        public void RequestSellStashed(InventoryEntry from)
        {
            m_Inv.Link.RequestSellStashed(from);
        }

        public void RequestStashWorld(WorldItem item, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestStashWorld(item, x, y, rot);
        }

        public void RequestSellWorld(WorldItem item)
        {
            m_Inv.Link.RequestSellWorld(item);
        }

        public void RequestStashAll()
        {
            m_Inv.Link.RequestStashAll();
        }

        /// <summary>An item of the team stash dropped into the world (like from the backpack).</summary>
        public void RequestDropStashed(InventoryEntry from, Vector3 position, float yaw)
        {
            m_Inv.Link.RequestDropStashed(from, position, yaw);
        }

        /// <summary>Server: an item of the stash at this hatch dropped into the world.</summary>
        public void DropStashedServer(InventoryEntry from, Vector3 position, float yaw)
        {
            if (!AtHatch(out var stash) || stash.IndexOf(from) < 0) return;
            if (!ServerReach.Within(m_Inv.transform.position, position, PlayerInventory.ReachDistance))
                position = m_Inv.transform.position + m_Inv.transform.forward * 0.8f;
            stash.Take(from);
            GameManager.Instance?.SpawnItemServer(from.Shape, from.Color, position, yaw);
        }

        bool AtHatch(out TeamStash stash)
        {
            var gm = GameManager.Instance;
            stash = m_Inv.CanAct && gm != null ? gm.Sewer.StashAt(m_Inv.transform.position) : null;
            return stash != null;
        }

        public void StashServer(int index, byte x, byte y, byte rot)
        {
            if (index < 0 || index >= m_Inv.Backpack.Entries.Count || !AtHatch(out var stash) || m_Inv.Backpack.Locked(index)) return;
            var e = m_Inv.Backpack.Entries[index];
            if (!stash.Add(e.Shape, e.Color, x, y, rot)) return;
            m_Inv.Backpack.Entries.RemoveAt(index);
            m_Inv.Backpack.Changed();
        }

        /// <summary>
        /// Every carried item into the first free spot, biggest first — of Linus's backpack when he is in reach, else of the
        /// car's bed when the car is; what does not fit stays in the backpack.
        /// </summary>
        public void StashAllServer()
        {
            var game = GameManager.Instance;
            var carried = m_Inv.Backpack.Entries.FindAll(e => !Backpack.Worn(e)); // (the worn belt bag stays on)
            if (carried.Count == 0) return;
            if (!AtHatch(out var stash))
            {
                if (game == null || game.Phase is not (RunPhase.Sewer or RunPhase.Playing) || Vehicles.Car.Active == null || !m_Inv.CanAct ||
                    (Vehicles.Car.Active.transform.position - m_Inv.transform.position).magnitude >= 5f) return;
                // at the car: onto its bed
                carried.Sort((a, b) => ItemCatalog.Cells(b.Shape).CompareTo(ItemCatalog.Cells(a.Shape)));
                bool any = false;
                foreach (var e in carried)
                    if (game.Cargo.TryPut(e.Shape, e.Color, null, out _)) { m_Inv.Backpack.Entries.Remove(e); any = true; }
                if (any) m_Inv.Backpack.Changed();
                return;
            }
            if (stash.AddAll(carried, out var left) == 0) return;
            m_Inv.Backpack.Entries.RemoveAll(e => !Backpack.Worn(e));
            m_Inv.Backpack.Entries.AddRange(left);
            m_Inv.Backpack.Changed();
        }

        public void UnstashServer(InventoryEntry from, byte x, byte y, byte rot)
        {
            if (!AtHatch(out var stash) || stash.IndexOf(from) < 0 || !m_Inv.Backpack.CanTake(from.Shape, rot, x, y)) return;
            stash.Take(from);
            m_Inv.Backpack.PlaceTaken(from.Shape, from.Color, x, y, rot, out var evicted);
            if (evicted is not { } held) return;
            if (stash.AddAll(new[] { held }, out _) == 0) // (no room for its shape there either: at the feet)
                GameManager.Instance?.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.6f + Vector3.up * 0.3f, 0f);
        }

        public void StashMoveServer(InventoryEntry from, byte x, byte y, byte rot)
        {
            if (AtHatch(out var stash)) stash.Move(from, x, y, rot);
        }

        /// <summary>Server: a thing from the entry hatch's stash dropped on its burn zone becomes fuel (tools too).</summary>
        public void SellStashedServer(InventoryEntry from)
        {
            var game = GameManager.Instance;
            if (ItemCatalog.Unburnable(from.Shape) || !AtHatch(out var stash) || game == null || !game.Sewer.CanBurnStashAt(m_Inv.transform.position, stash) || !stash.Take(from)) return;
            game.Sewer.BurnServer(m_Inv.GetComponent<PlayerController>(), from.Value);
        }

        public void StashWorldServer(WorldItem item, byte x, byte y, byte rot)
        {
            if (!m_Inv.InReach(item) || !AtHatch(out var stash) || !stash.Add(item.Shape, item.Color, x, y, rot)) return;
            Session.Despawn(item.gameObject);
        }

        /// <summary>Server: a thing on the floor dragged onto the entry hatch's burn zone becomes fuel.</summary>
        public void SellWorldServer(WorldItem item)
        {
            var game = GameManager.Instance;
            if (!m_Inv.InReach(item) || game == null || !game.Sewer.CanBurnAt(m_Inv.transform.position) || ItemCatalog.Unburnable(item.Shape)) return;
            int fuel = item.Value;
            byte shape = item.Shape, color = item.Color;
            Session.Despawn(item.gameObject);
            if (game.Sewer.AtCar(m_Inv.transform.position)) game.Sewer.GrindServer(m_Inv.GetComponent<PlayerController>(), shape, color);
            else game.Sewer.BurnServer(m_Inv.GetComponent<PlayerController>(), fuel);
        }
    }
}
