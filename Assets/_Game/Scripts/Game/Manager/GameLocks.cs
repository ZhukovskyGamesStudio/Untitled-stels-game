using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The server's locks: a locked door hacked open, the storage room's door held open from inside by its exit button, drawers and lockers opened and shut (hidden loot inside, what lies in a drawer goes in with it), a whole piece of furniture knocked open, safes cracked or opened by their code.
    /// </summary>
    public sealed class GameLocks
    {
        readonly GameManager m_Game;

        internal GameLocks(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Server: a player finished hacking a locked door.</summary>
        internal void UnlockDoorServer(PlayerController player, int door)
        {
            if (m_Game.Phase != RunPhase.Playing || player == null || player.Downed) return;
            var d = AutoDoor.ByIndex(door);
            if (d == null || !d.HasLock || d.NeedsKey) return; // a key door needs its key
            var at = player.transform.position;
            bool byHand = ServerReach.Within(at, d.transform.position, AutoDoor.HackReach);
            if (d.Storage)
            {
                // the storage room's door: from its terminal, or by hand from inside
                var terminal = SecurityTerminal.All.FirstOrDefault(t => t.Kind == TerminalKind.Doors
                    && ServerReach.WithinFlat(at, t.transform.position, SecurityTerminal.Reach) && Mathf.Abs(t.transform.position.y - at.y) < 2f);
                if (terminal == null) return; // (from inside: the exit button, EscapeStorageServer)
                if (!m_Game.OpenedKeys.Add(OpenKeys.Door(door))) return; // (open already: nothing done)
                m_Game.Stats.NoteServer(player, StatKind.Locks);
                m_Game.Danger.ComputerUsedServer(GameDanger.TerminalKey(terminal.Index)); // (unlocked from a computer: the house notices)
                return;
            }
            if (!byHand) return;
            if (m_Game.OpenedKeys.Add(OpenKeys.Door(door))) m_Game.Stats.NoteServer(player, StatKind.Locks);
        }

        /// <summary>Server: the exit button inside the storage room — the door opens for now, so who is in gets out; it locks again behind them (<see cref="UpdateStorageDoor"/>).</summary>
        public void EscapeStorageServer(PlayerController player, int door)
        {
            if (m_Game.Phase != RunPhase.Playing || player == null || player.Downed) return;
            var d = AutoDoor.ByIndex(door);
            if (d == null || !d.Storage || !AutoDoor.IsInside(d.transform.position, d.Inward, player.transform.position)) return;
            m_EscapeSeen = Time.time;
            m_Game.OpenedKeys.Add(OpenKeys.Escape(door));
        }

        /// <summary>Server: last time a player was in the storage room or at its door while it was held open from inside.</summary>
        float m_EscapeSeen;

        /// <summary>Server: how long the storage door stays open from inside with nobody left in the room or at the door, s.</summary>
        const float EscapeLinger = 1f;

        /// <summary>Server: the storage door opened from inside locks again once no player is in the room or at the door.</summary>
        internal void UpdateStorageDoor()
        {
            var d = AutoDoor.StorageDoor;
            if (d == null || !m_Game.IsOpened(OpenKeys.Escape(d.Index))) return;
            var at = d.transform.position;
            foreach (var p in PlayerController.All)
                if (AutoDoor.AtDoor(at, p.transform.position) || AutoDoor.InRoom(at, d.Inward, d.Room, p.transform.position))
                {
                    m_EscapeSeen = Time.time;
                    return;
                }
            if (Time.time - m_EscapeSeen < EscapeLinger) return;
            m_Game.OpenedKeys.Remove(OpenKeys.Escape(d.Index));
        }

        /// <summary>
        /// Server: a player opens or closes a drawer / locker door (looking right at it). A part with hidden loot opens:
        /// the item appears inside. One drawer of a column is open at a time (an open one covers those under it): opening
        /// one pushes the others back; and what lies in a drawer that shuts goes in with it (<see cref="StowServer"/>). A
        /// drawer pushed back empty stays ajar (<see cref="OpenKeys.Ajar"/>): the team sees it has been searched; one with
        /// something still in it shuts, like one never opened. A drawer a player shuts himself is left the same way.
        /// </summary>
        internal void ToggleStorageServer(PlayerController player, int prop, int part)
        {
            if (m_Game.Phase != RunPhase.Playing || player == null || player.Downed) return;
            var storage = Items.Storage.ByIndex(prop);
            if (storage == null || part < 0 || part >= storage.PartCount || storage.Locked) return;
            if (Vector3.Distance(storage.transform.position, player.transform.position) > StorageReach) return;
            int key = OpenKeys.Storage(prop, part);
            bool open = !m_Game.OpenedKeys.Remove(key);
            if (open)
            {
                m_Game.OpenedKeys.Add(key);
                m_Game.OpenedKeys.Remove(OpenKeys.Ajar(prop, part));
                foreach (int other in storage.Stacked(part))
                    if (m_Game.OpenedKeys.Remove(OpenKeys.Storage(prop, other)) && !StowServer(storage, other)) m_Game.OpenedKeys.Add(OpenKeys.Ajar(prop, other));
            }
            else if (storage.IsDrawer(part) && !StowServer(storage, part)) m_Game.OpenedKeys.Add(OpenKeys.Ajar(prop, part));
            if (!open || !m_Game.Hidden.Remove(key, out var loot)) return;
            var (pos, rot) = storage.LootPose(part, loot.shape);
            var item = Session.Spawn(m_Game.ItemPrefab, pos, rot, go => go.GetComponent<WorldItem>().SetLook(loot.shape, loot.color));
            if (item != null) item.GetComponent<WorldItem>().RideServer(storage, part);
        }

        /// <summary>
        /// Server: a player knocked a whole piece of furniture open with one blow (<see cref="HitRules"/>): every part of it is
        /// open now, the drawers of a column all together, and what lay in them — hidden, or in a drawer that was out —
        /// flies out into the room.
        /// </summary>
        internal void HitOpenServer(PlayerController player, int prop)
        {
            if (m_Game.Phase != RunPhase.Playing || player == null || player.Downed) return;
            var storage = Items.Storage.ByIndex(prop);
            if (storage == null || !storage.Knockable || Vector3.Distance(storage.transform.position, player.transform.position) > StorageReach) return;
            var rng = new System.Random(LevelRandom.Mix(m_Game.Level.Seed, Salt.KnockedOut, prop));
            var past = new List<Collider>(storage.GetComponentsInChildren<Collider>());
            if (player.Controller != null) past.Add(player.Controller);
            void Fling(WorldItem item, int part)
            {
                var (speed, spin) = HitRules.Throw(storage.Front, storage.Aside(part, player.transform.position), storage.Covered(part), rng, Tuning.Player.FurnitureHit);
                item.FlyServer(speed, spin, past);
            }
            // (first what lies in drawers that are out: once all of them are, their places are others)
            for (int part = 0; part < storage.PartCount; part++)
            {
                if (!storage.IsDrawer(part) || !storage.IsOpen(part)) continue;
                var inside = storage.OpenInside(part);
                foreach (var item in WorldItem.Around(inside.center, inside.extents.magnitude))
                    if (!item.Taking && inside.Contains(item.transform.position)) Fling(item, part);
            }
            for (int part = 0; part < storage.PartCount; part++)
            {
                int key = OpenKeys.Storage(prop, part);
                if (!m_Game.OpenedKeys.Add(key)) continue;
                m_Game.OpenedKeys.Remove(OpenKeys.Ajar(prop, part));
                if (!m_Game.Hidden.Remove(key, out var loot)) continue;
                var (pos, rot) = storage.ThrownFrom(part, loot.shape);
                var item = Session.Spawn(m_Game.ItemPrefab, pos, rot, go => go.GetComponent<WorldItem>().SetLook(loot.shape, loot.color));
                if (item != null) Fling(item.GetComponent<WorldItem>(), part);
            }
        }

        /// <summary>
        /// Server: a drawer shuts — the item lying in it goes back in with it, hidden again until the drawer is opened
        /// (left where the drawer had been, it hung in the air before the cabinet). One item a drawer, as hidden loot is.
        /// True: something is in the drawer now.
        /// </summary>
        bool StowServer(Items.Storage storage, int part)
        {
            int key = OpenKeys.Storage(storage.Index, part);
            if (m_Game.Hidden.ContainsKey(key)) return true;
            var inside = storage.OpenInside(part);
            foreach (var item in WorldItem.Around(inside.center, inside.extents.magnitude))
            {
                if (item.Taking || !inside.Contains(item.transform.position)) continue;
                m_Game.Hidden[key] = (item.Shape, item.Color);
                Session.Despawn(item.gameObject);
                return true;
            }
            return false;
        }

        /// <summary>How far from a drawer cabinet / lockers a player can be to use them (the client asks by looking at a part).</summary>
        const float StorageReach = 3.2f;

        /// <summary>Server: a player cracked a safe — its door unlocks, the valuables lie inside (behind the shut door: whoever opens it finds them).</summary>
        internal void OpenSafeServer(PlayerController player, int safe)
        {
            if (m_Game.Phase != RunPhase.Playing || player == null || player.Downed || m_Game.IsOpened(OpenKeys.Safe(safe))) return;
            var box = Items.SafeBox.ByIndex(safe);
            if (box == null || box.HasCode || !ServerReach.Within(player.transform.position, box.transform.position, Items.SafeBox.Reach)) return; // (a code safe: only its code)
            if (!Perception.ReachClear(player.Hands, box.transform.position + Vector3.up * 0.5f, box.transform)) return; // not through a wall
            UnlockSafeServer(player, box);
        }

        /// <summary>Server: a safe cracked at its dial or opened with its code (checked by the caller) — its door unlocks, the valuables lie inside.</summary>
        internal void UnlockSafeServer(PlayerController player, Items.SafeBox box)
        {
            int safe = box.Index;
            if (!m_Game.OpenedKeys.Add(OpenKeys.Safe(safe))) return;
            // the valuable end of the loot table, worth several loose things (Items.SafeLoot); its own stream of the house's seed.
            // No banner: what is inside is the reward, found by whoever opens the door.
            var rng = new System.Random(LevelRandom.Mix(m_Game.Level.Seed, Salt.SafeLoot, safe));
            var things = Items.SafeLoot.Plan(rng, Tuning.Items.Safes, shape => Items.SafeBox.FitsInside(ItemCatalog.ModelSize(shape)));
            for (int i = 0; i < things.Count; i++)
                m_Game.SpawnItemServer(things[i].shape, things[i].color, box.LootSpot(i), box.transform.eulerAngles.y + rng.Next(-8, 9));
            m_Game.Stats.NoteServer(player, StatKind.Locks);
        }
    }
}
