using System;
using System.Collections.Generic;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// Tarkov-like grid inventory. Server-authoritative: the owner calls <c>Request…</c>, the server validates in
    /// <c>…Server</c> handlers. The network twin (InventoryNet) replicates <see cref="Items"/> and carries the requests.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static GameCarExtras CarExtras => Run.CarExtras;
        static Stealth.Vehicles.Cargo Cargo => Run.Cargo;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        /// <summary>
        /// In the camp the backpack holds what the stands gave (the class's tool in the hand, the start item) and nothing moves:
        /// no dropping, no rearranging, no swapping into the hand, no burning — a new pick changes them.
        /// </summary>
        public static bool Frozen => InRun && View != null && View.InCamp;
        static IItemSpawner RunItems => Run.Items;
        static GameSewer Sewer => Run.Sewer;
        static GameStats Stats => Run.Stats;

        /// <summary>What is carried (replicated).</summary>
        public readonly Backpack Backpack = new();
        /// <summary>Bumped on every change (the network twin replicates on change).</summary>
        public int Version => Backpack.Version;

        /// <summary>
        /// The backpack as it is now, for answers worked out once per change of it (several parts read them every frame): its
        /// version and size (a burn of worthless loot takes without a bump).
        /// </summary>
        internal (int version, int count) Stamp => (Backpack.Version, Backpack.Entries.Count);

        (int version, int count) m_HandFor = (-1, -1);
        int m_Hand = -1;

        /// <summary>The hand slot's thing (<see cref="Backpack.HandIndex"/>), once per change of the backpack.</summary>
        internal int HandNow
        {
            get
            {
                var stamp = Stamp;
                if (stamp != m_HandFor)
                {
                    m_HandFor = stamp;
                    m_Hand = Backpack.HandIndex();
                }
                return m_Hand;
            }
        }
        /// <summary>The backpack and the car's bed.</summary>
        public InventoryCarBed CarBed => m_CarBed ??= new InventoryCarBed(this);
        /// <summary>The backpack and the team stash.</summary>
        public InventoryStash Stash => m_Stash ??= new InventoryStash(this);
        /// <summary>The backpack and the car's workbench and shelves.</summary>
        public InventoryBench Bench => m_Bench ??= new InventoryBench(this);
        /// <summary>The backpack at the car upgrade bench.</summary>
        public InventoryUpgrades Upgrades => m_Upgrades ??= new InventoryUpgrades(this);
        InventoryCarBed m_CarBed;
        InventoryStash m_Stash;
        InventoryBench m_Bench;
        InventoryUpgrades m_Upgrades;
        internal PlayerController Player => m_Player;

        public const float ReachDistance = 3.5f;

        IInventoryLink m_Link;
        IInventoryLink m_Offline;
        /// <summary>Where the owner's requests go: the network twin, or (no twin) straight to the server side.</summary>
        internal IInventoryLink Link => m_Link ?? (m_Offline ??= new OfflineInventoryLink(this));
        PlayerController m_Player;

        public IReadOnlyList<InventoryEntry> Items => Backpack.Entries;

        void Awake() => m_Player = GetComponent<PlayerController>();

        public void Bind(IInventoryLink link) => m_Link = link;

        /// <summary>Owner: a thing picked up, dropped or stowed shows on the HUD's speaker.</summary>
        internal void ShowItemNoise()
        {
            if (m_Player != null) m_Player.Noise.ShowNoise(Configs.Tuning.Player.Noise.ItemRadius);
        }

        /// <summary>Server: the same, for the robots with ears.</summary>
        internal void ItemNoiseServer()
        {
            if (m_Player != null) m_Player.Noise.MadeServer(Configs.Tuning.Player.Noise.ItemRadius);
        }

        /// <summary>How far a thing made fuel here is heard: the car's shredder, or the burn zone at a hatch.</summary>
        float FeedNoise => InRun && Sewer.AtCar(transform.position)
            ? UseNoise.Radius(UseKind.CarHopper, Configs.Tuning.Player.Noise) : Configs.Tuning.Player.Noise.ItemRadius;

        /// <summary>Owner: a thing made fuel shows on the HUD's speaker.</summary>
        internal void ShowFeedNoise()
        {
            if (m_Player != null) m_Player.Noise.ShowNoise(FeedNoise);
        }

        /// <summary>Server: the same, for the robots with ears.</summary>
        internal void FeedNoiseServer()
        {
            if (m_Player != null) m_Player.Noise.MadeServer(FeedNoise);
        }

        // ------------------------------------------------------------------ requests (owner → server)

        public void RequestSwapHand(int index) => Link.RequestSwapHand(index);

        /// <summary>Owner: a quick slot's key (<see cref="Backpack.QuickToHand"/>).</summary>
        public void RequestQuick(int slot) => Link.RequestQuick(slot);

        public void RequestPickup(WorldItem item, byte x, byte y, byte rot)
        {
            Link.RequestPickup(item, x, y, rot);
            ShowItemNoise();
        }

        public void RequestMove(int index, byte x, byte y, byte rot)
        {
            Link.RequestMove(index, x, y, rot);
        }

        public void RequestDrop(int index, Vector3 position, float yaw)
        {
            Link.RequestDrop(index, position, yaw);
            ShowItemNoise();
        }

        public void RequestDeposit(int index)
        {
            Link.RequestDeposit(index);
            ShowFeedNoise();
        }

        /// <summary>Owner: a cassette dragged onto the car's radio.</summary>
        public void RequestCassette(int index)
        {
            Link.RequestCassette(index);
            ShowItemNoise();
        }

        /// <summary>Server: the radio takes a cassette of this backpack (GameManager.InsertCassetteServer checks the radio and the car).</summary>
        public void CassetteServer(int index) => CarExtras?.InsertCassetteServer(GetComponent<PlayerController>(), index);

        /// <summary>Server: the cassette at <paramref name="index"/> leaves the backpack for the radio (false: not a cassette, or not now).</summary>
        public bool TakeCassetteServer(int index, out int song)
        {
            song = -1;
            if (index < 0 || index >= Backpack.Entries.Count || !CanAct || Backpack.Locked(index) || Backpack.Entries[index].Shape != ItemCatalog.Cassette) return false;
            song = Mathf.Clamp(Backpack.Entries[index].Color, 0, ItemCatalog.CassetteSongs - 1);
            Backpack.Entries.RemoveAt(index);
            Backpack.Changed();
            return true;
        }

        /// <summary>A battery from the backpack onto a flashlight: the flashlight is full again, the battery is used up.</summary>
        public void RequestRecharge(int battery, int flashlight)
        {
            Link.RequestRecharge(battery, flashlight);
        }

        /// <summary>A battery lying in the world dragged onto a flashlight.</summary>
        public void RequestRechargeWorld(WorldItem battery, int flashlight)
        {
            Link.RequestRechargeWorld(battery, flashlight);
        }

        // ------------------------------------------------------------------ server

        /// <summary>Whether the player can handle things (not knocked out).</summary>
        public bool CanAct => m_Player == null || !m_Player.Downed;

        public void PickupServer(WorldItem item, byte x, byte y, byte rot)
        {
            if (!CanAct || item == null) return;
            if (!ServerReach.Within(transform.position, item.transform.position, ReachDistance)) return;
            if (!Backpack.PlaceTaken(item.Shape, item.Color, x, y, rot, out var evicted)) return;
            var at = item.transform.position;
            float yaw = item.transform.eulerAngles.y;
            Session.Despawn(item.gameObject);
            ItemNoiseServer();
            if (evicted is { } held) RunItems?.SpawnItemServer(held.Shape, held.Color, at, yaw);
            Stats?.NoteServer(GetComponent<PlayerController>(), StatKind.Pickups);
        }

        public void MoveServer(int index, byte x, byte y, byte rot)
        {
            if (Frozen || index < 0 || index >= Backpack.Entries.Count || (Backpack.Locked(index) && x != Backpack.WornX)) return;
            var e = Backpack.Entries[index];
            if (!Backpack.CanPlace(e.Shape, rot, x, y, index)) return;
            e.X = x; e.Y = y; e.Rot = rot;
            Backpack.Entries[index] = e;
            Backpack.Changed();
        }

        /// <summary>Server: a quick slot's thing into the hand, the held one into that slot.</summary>
        public void QuickServer(int slot)
        {
            if (Frozen || !CanAct) return;
            Backpack.QuickToHand(slot);
        }

        /// <summary>Server: the thing at <paramref name="index"/> into the occupied hand, the held one into the backpack (<see cref="CanSwapHand"/>).</summary>
        public void SwapHandServer(int index)
        {
            if (Frozen || !Backpack.CanSwapHand(index, out var x, out var y, out var rot)) return;
            int hand = Backpack.HandIndex();
            var e = Backpack.Entries[index];
            var held = Backpack.Entries[hand];
            e.X = Backpack.HandX; e.Y = 0; e.Rot = 0;
            held.X = x; held.Y = y; held.Rot = rot;
            Backpack.Entries[index] = e;
            Backpack.Entries[hand] = held;
            Backpack.Changed();
        }

        public void DropServer(int index, Vector3 position, float yaw)
        {
            if (Frozen || index < 0 || index >= Backpack.Entries.Count || Backpack.Locked(index)) return;
            if (!ServerReach.Within(transform.position, position, ReachDistance))
                position = transform.position + transform.forward * 0.8f;
            var e = Backpack.Entries[index];
            ItemNoiseServer();
            if (InRun && Sewer.DropOnCarServer(e.Shape, e.Color, position, yaw))
            {
                // onto the car's floor where it was let go (it rides along there)
                Backpack.Entries.RemoveAt(index);
                Backpack.Changed();
                return;
            }
            Backpack.Entries.RemoveAt(index);
            Backpack.Changed();
            if (!InRun) return;
            var item = RunItems.SpawnItemServer(e.Shape, e.Color, position, yaw);
            // a lure speaker dropped on the floor starts playing after a moment (time to walk away)
            if (e.Shape == ItemCatalog.Speaker && item != null)
            {
                var g = Configs.Tuning.Items.Gadgets;
                item.PlayServer(Session.ServerTime + g.LureDelay, g.LureDuration);
            }
        }

        /// <summary>
        /// Server: one thing dropped into the car's hopper (in the sewer) or into the entry hatch (in a house) burns into fuel
        /// at once — tools too (a key, the stun, the speaker burn at the grey rate); anywhere else nothing happens.
        /// </summary>
        public void DepositServer(int index)
        {
            if (Frozen || index < 0 || index >= Backpack.Entries.Count || !CanAct || Backpack.Locked(index)) return;
            if (!InRun || !Sewer.CanBurnAt(transform.position)) return;
            var e = Backpack.Entries[index];
            if (ItemCatalog.Unburnable(e.Shape)) return;
            Backpack.Entries.RemoveAt(index);
            Backpack.Changed();
            // at the car it goes into the shredder (fuel once chewed); in the entry hatch it burns at once
            FeedNoiseServer();
            if (Sewer.AtCar(transform.position)) Sewer.GrindServer(GetComponent<PlayerController>(), e.Shape, e.Color);
            else Sewer.BurnServer(GetComponent<PlayerController>(), e.Value);
        }

        /// <summary>Server: a battery recharges a flashlight below full charge and is used up.</summary>
        public void RechargeServer(int battery, int flashlight)
        {
            if (!CanAct || battery < 0 || battery >= Backpack.Entries.Count || Backpack.Entries[battery].Shape != ItemCatalog.Battery || !Backpack.CanRecharge(flashlight)) return;
            var e = Backpack.Entries[flashlight];
            e.Color = ItemCatalog.FullCharge;
            Backpack.Entries[flashlight] = e;
            Backpack.Entries.RemoveAt(battery);
            Backpack.Changed();
        }

        /// <summary>Server: a battery from the world (in reach) recharges a flashlight below full charge.</summary>
        public void RechargeWorldServer(WorldItem battery, int flashlight)
        {
            if (!CanAct || !InReach(battery) || battery.Shape != ItemCatalog.Battery || !Backpack.CanRecharge(flashlight)) return;
            var e = Backpack.Entries[flashlight];
            e.Color = ItemCatalog.FullCharge;
            Backpack.Entries[flashlight] = e;
            Backpack.Changed();
            Session.Despawn(battery.gameObject);
        }

        /// <summary>Server: the held thing's colour byte (the upgraded screwdriver marks the house it was used in).</summary>
        public void SetHeldColorServer(byte color)
        {
            int h = Backpack.HandIndex();
            if (h < 0 || Backpack.Entries[h].Color == color) return;
            var e = Backpack.Entries[h];
            e.Color = color;
            Backpack.Entries[h] = e;
            Backpack.Changed();
        }

        /// <summary>Server: the charge of the flashlight at this index (it drains while it shines).</summary>
        public void SetChargeServer(int index, byte charge)
        {
            if (index < 0 || index >= Backpack.Entries.Count || Backpack.Entries[index].Shape != ItemCatalog.Flashlight || Backpack.Entries[index].Color == charge) return;
            var e = Backpack.Entries[index];
            e.Color = charge;
            Backpack.Entries[index] = e;
            Backpack.Changed();
        }

        // Team stash: at the hatch of a house, or at the board in the sewer.

        /// <summary>Server, the car's hopper: every piece of loot leaves the backpack into <paramref name="into"/> (tools stay).</summary>
        public void TakeLootServer(List<(byte shape, byte color)> into)
        {
            bool any = false;
            for (int i = Backpack.Entries.Count - 1; i >= 0; i--)
            {
                if (ItemCatalog.IsTool(Backpack.Entries[i].Shape)) continue;
                into.Add((Backpack.Entries[i].Shape, Backpack.Entries[i].Color));
                Backpack.Entries.RemoveAt(i);
                any = true;
            }
            if (any) Backpack.Changed();
        }

        /// <summary>Server, the car's hopper: every piece of loot in the backpack becomes fuel (tools stay). Returns the fuel.</summary>
        public int BurnServer()
        {
            int fuel = 0;
            bool any = false;
            for (int i = Backpack.Entries.Count - 1; i >= 0; i--)
            {
                if (ItemCatalog.IsTool(Backpack.Entries[i].Shape)) continue;
                fuel += Backpack.Entries[i].Value;
                Backpack.Entries.RemoveAt(i);
                any = true;
            }
            if (any) Backpack.Changed(); // (by what left, not by the fuel: things worth nothing went too, and the clients must hear it)
            return fuel;
        }

        internal bool InReach(WorldItem item) => item != null && ServerReach.Within(transform.position, item.transform.position, ReachDistance);

        /// <summary>Server: put an item straight into the first free spot (rewards, scripted checks). False if it does not fit.</summary>
        /// <summary>Server: put a holdable thing straight into the empty hand slot. False if the hand is taken or it cannot be held.</summary>
        public bool GiveToHandServer(byte shape, byte color)
        {
            if (!Backpack.CanPlace(shape, 0, Backpack.HandX, 0)) return false;
            Backpack.Entries.Add(new InventoryEntry { Shape = shape, Color = color, X = Backpack.HandX, Y = 0, Rot = 0 });
            Backpack.Changed();
            return true;
        }

        public bool GiveServer(byte shape, byte color)
        {
            if (!Backpack.FindSpot(shape, out var x, out var y, out var rot)) return false;
            Backpack.Entries.Add(new InventoryEntry { Shape = shape, Color = color, X = x, Y = y, Rot = rot });
            Backpack.Changed();
            return true;
        }

        /// <summary>Server: use up one item of this shape (a key, a stun cube). False if there is none.</summary>
        /// <summary>Server: a copy of what is carried (a player who leaves keeps it for a reconnect).</summary>
        public List<InventoryEntry> SnapshotServer() => new(Backpack.Entries);

        /// <summary>Server: a player who came back gets their things again (what does not fit is dropped at their feet).</summary>
        public void RestoreServer(List<InventoryEntry> items)
        {
            foreach (var e in items)
            {
                if (Backpack.CanPlace(e.Shape, e.Rot, e.X, e.Y)) Backpack.Entries.Add(e);
                else if (!GiveServer(e.Shape, e.Color)) RunItems?.SpawnItemServer(e.Shape, e.Color, transform.position + Vector3.up * 0.3f, 0f);
            }
            Backpack.Changed();
        }

        /// <summary>Server: use up the item in the hand if it is of this shape.</summary>
        public bool TakeHeldServer(byte shape)
        {
            int h = Backpack.HandIndex();
            if (h < 0 || Backpack.Entries[h].Shape != shape) return false;
            Backpack.Entries.RemoveAt(h);
            Backpack.Changed();
            return true;
        }

        public bool TakeServer(byte shape)
        {
            int i = Backpack.Entries.FindIndex(e => e.Shape == shape);
            if (i < 0) return false;
            Backpack.Entries.RemoveAt(i);
            Backpack.Changed();
            return true;
        }

        public void ClearServer()
        {
            Backpack.Entries.Clear();
            Backpack.Changed();
        }
    }
}
