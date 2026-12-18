using System;
using System.Collections.Generic;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Unity.Netcode;
using UnityEngine;

namespace Stealth.Net
{
    /// <summary>Wire format of an <see cref="InventoryEntry"/> (5 bytes).</summary>
    public struct NetInventoryEntry : INetworkSerializeByMemcpy, IEquatable<NetInventoryEntry>
    {
        public byte Shape { get; private set; }
        public byte Color { get; private set; }
        public byte X { get; private set; }
        public byte Y { get; private set; }
        public byte Rot { get; private set; }

        public static NetInventoryEntry From(InventoryEntry e) => new() { Shape = e.Shape, Color = e.Color, X = e.X, Y = e.Y, Rot = e.Rot };
        public InventoryEntry ToEntry() => new() { Shape = Shape, Color = Color, X = X, Y = Y, Rot = Rot };
        public bool Equals(NetInventoryEntry o) => Shape == o.Shape && Color == o.Color && X == o.X && Y == o.Y && Rot == o.Rot;
    }

    /// <summary>
    /// Network twin of <see cref="PlayerInventory"/>: the server's contents are replicated to everyone (the
    /// owner draws the grid); the owner's drag-and-drop requests go to the server.
    /// </summary>
    public class InventoryNet : NetworkBehaviour, IInventoryLink, INetSync
    {
        NetworkList<NetInventoryEntry> m_Items;
        PlayerInventory m_Inventory;
        int m_PushedVersion = -1;
        readonly List<InventoryEntry> m_Buffer = new();

        void Awake()
        {
            m_Inventory = GetComponent<PlayerInventory>();
            m_Items = new NetworkList<NetInventoryEntry>();
        }

        public override void OnNetworkSpawn()
        {
            m_Inventory.Bind(this);
            if (IsServer) { PushState(); return; }
            Pull();
            m_Items.OnListChanged += _ => Pull();
        }

        public override void OnNetworkDespawn() => m_Inventory.Bind(null);

        void LateUpdate()
        {
            if (IsSpawned && IsServer) PushState();
        }

        public void PushState()
        {
            if (m_PushedVersion == m_Inventory.Version) return;
            m_PushedVersion = m_Inventory.Version;
            m_Items.Clear();
            foreach (var e in m_Inventory.Items) m_Items.Add(NetInventoryEntry.From(e));
        }

        void Pull()
        {
            m_Buffer.Clear();
            foreach (var e in m_Items) m_Buffer.Add(e.ToEntry());
            m_Inventory.Backpack.ApplyReplicated(m_Buffer);
        }

        // ------------------------------------------------------------------ requests (owner → server)

        public void RequestPickup(WorldItem item, byte x, byte y, byte rot) => PickupRpc(item.GetComponent<NetworkObject>(), x, y, rot);
        public void RequestMove(int index, byte x, byte y, byte rot) => MoveRpc(index, x, y, rot);
        public void RequestQuick(int slot) => QuickRpc((byte)slot);
        public void RequestSwapHand(int index) => SwapHandRpc(index);
        public void RequestDrop(int index, Vector3 position, float yaw) => DropRpc(index, position, yaw);
        public void RequestDeposit(int index) => DepositRpc(index);
        public void RequestCassette(int index) => CassetteRpc(index);
        public void RequestStash(int index, byte x, byte y, byte rot) => StashRpc(index, x, y, rot);
        public void RequestUnstash(InventoryEntry from, byte x, byte y, byte rot) => UnstashRpc(NetInventoryEntry.From(from), x, y, rot);
        public void RequestStashMove(InventoryEntry from, byte x, byte y, byte rot) => StashMoveRpc(NetInventoryEntry.From(from), x, y, rot);
        public void RequestBench(int index, byte x, byte y, byte rot) => BenchRpc(index, x, y, rot);
        public void RequestUnbench(InventoryEntry from, byte x, byte y, byte rot) => UnbenchRpc(NetInventoryEntry.From(from), x, y, rot);
        public void RequestBenchMove(InventoryEntry from, byte x, byte y, byte rot) => BenchMoveRpc(NetInventoryEntry.From(from), x, y, rot);
        public void RequestShelf(byte shelf, int index, byte x, byte y, byte rot) => ShelfRpc(shelf, index, x, y, rot);
        public void RequestUnshelf(byte shelf, InventoryEntry from, byte x, byte y, byte rot) => UnshelfRpc(shelf, NetInventoryEntry.From(from), x, y, rot);
        public void RequestShelfMove(byte shelf, InventoryEntry from, byte x, byte y, byte rot) => ShelfMoveRpc(shelf, NetInventoryEntry.From(from), x, y, rot);
        public void RequestCombine() => CombineRpc();

        [Rpc(SendTo.Server)]
        void ShelfRpc(byte shelf, int index, byte x, byte y, byte rot) => m_Inventory.Bench.ShelfServer(shelf, index, x, y, rot);

        [Rpc(SendTo.Server)]
        void UnshelfRpc(byte shelf, NetInventoryEntry from, byte x, byte y, byte rot) => m_Inventory.Bench.UnshelfServer(shelf, from.ToEntry(), x, y, rot);

        [Rpc(SendTo.Server)]
        void ShelfMoveRpc(byte shelf, NetInventoryEntry from, byte x, byte y, byte rot) => m_Inventory.Bench.ShelfMoveServer(shelf, from.ToEntry(), x, y, rot);
        public void RequestCarUpgrade(byte upgrade) => CarUpgradeRpc(upgrade);

        [Rpc(SendTo.Server)]
        void BenchRpc(int index, byte x, byte y, byte rot) => m_Inventory.Bench.BenchServer(index, x, y, rot);

        [Rpc(SendTo.Server)]
        void UnbenchRpc(NetInventoryEntry from, byte x, byte y, byte rot) => m_Inventory.Bench.UnbenchServer(from.ToEntry(), x, y, rot);

        [Rpc(SendTo.Server)]
        void BenchMoveRpc(NetInventoryEntry from, byte x, byte y, byte rot) => m_Inventory.Bench.BenchMoveServer(from.ToEntry(), x, y, rot);

        [Rpc(SendTo.Server)]
        void CombineRpc() => m_Inventory.Bench.CombineServer();

        [Rpc(SendTo.Server)]
        void CarUpgradeRpc(byte upgrade) => m_Inventory.Upgrades.CarUpgradeServer(upgrade);
        public void RequestSellStashed(InventoryEntry from) => SellStashedRpc(NetInventoryEntry.From(from));
        public void RequestStashWorld(WorldItem item, byte x, byte y, byte rot) => StashWorldRpc(item.GetComponent<NetworkObject>(), x, y, rot);
        public void RequestSellWorld(WorldItem item) => SellWorldRpc(item.GetComponent<NetworkObject>());
        public void RequestStashAll() => StashAllRpc();
        public void RequestTakeCargo(ulong cargo, byte x, byte y, byte rot) => TakeCargoRpc(cargo, x, y, rot);

        [Rpc(SendTo.Server)]
        void TakeCargoRpc(ulong cargo, byte x, byte y, byte rot) => m_Inventory.CarBed.TakeCargoServer(Vehicles.CargoItem.Unpack(cargo), x, y, rot);

        public void RequestCargo(int index, byte x, byte y, byte rot) => CargoRpc(index, x, y, rot);

        [Rpc(SendTo.Server)]
        void CargoRpc(int index, byte x, byte y, byte rot) => m_Inventory.CarBed.CargoServer(index, x, y, rot);

        public void RequestCargoMove(ulong cargo, byte x, byte y, byte rot) => CargoMoveRpc(cargo, x, y, rot);

        [Rpc(SendTo.Server)]
        void CargoMoveRpc(ulong cargo, byte x, byte y, byte rot) => m_Inventory.CarBed.CargoMoveServer(Vehicles.CargoItem.Unpack(cargo), x, y, rot);

        public void RequestTakeRobotCargo(ulong robot, byte x, byte y, byte rot) => TakeRobotCargoRpc(robot, x, y, rot);

        [Rpc(SendTo.Server)]
        void TakeRobotCargoRpc(ulong robot, byte x, byte y, byte rot) => m_Inventory.CarBed.TakeRobotCargoServer(robot, x, y, rot);

        public void RequestRecharge(int battery, int flashlight) => RechargeRpc(battery, flashlight);
        public void RequestRechargeWorld(WorldItem battery, int flashlight) => RechargeWorldRpc(battery.GetComponent<NetworkObject>(), flashlight);
        public void RequestDropStashed(InventoryEntry from, Vector3 position, float yaw) => DropStashedRpc(NetInventoryEntry.From(from), position, yaw);

        [Rpc(SendTo.Server)]
        void RechargeRpc(int battery, int flashlight) => m_Inventory.RechargeServer(battery, flashlight);

        [Rpc(SendTo.Server)]
        void RechargeWorldRpc(NetworkObjectReference itemRef, int flashlight)
        {
            if (itemRef.TryGet(out var obj)) m_Inventory.RechargeWorldServer(obj.GetComponent<WorldItem>(), flashlight);
        }

        [Rpc(SendTo.Server)]
        void DropStashedRpc(NetInventoryEntry from, Vector3 position, float yaw) => m_Inventory.Stash.DropStashedServer(from.ToEntry(), position, yaw);

        [Rpc(SendTo.Server)]
        void StashAllRpc() => m_Inventory.Stash.StashAllServer();

        [Rpc(SendTo.Server)]
        void PickupRpc(NetworkObjectReference itemRef, byte x, byte y, byte rot)
        {
            if (itemRef.TryGet(out var obj)) m_Inventory.PickupServer(obj.GetComponent<WorldItem>(), x, y, rot);
        }

        [Rpc(SendTo.Server)]
        void MoveRpc(int index, byte x, byte y, byte rot) => m_Inventory.MoveServer(index, x, y, rot);

        [Rpc(SendTo.Server)]
        void QuickRpc(byte slot) => m_Inventory.QuickServer(slot);

        [Rpc(SendTo.Server)]
        void SwapHandRpc(int index) => m_Inventory.SwapHandServer(index);

        [Rpc(SendTo.Server)]
        void DropRpc(int index, Vector3 position, float yaw) => m_Inventory.DropServer(index, position, yaw);

        [Rpc(SendTo.Server)]
        void DepositRpc(int index) => m_Inventory.DepositServer(index);

        [Rpc(SendTo.Server)]
        void CassetteRpc(int index) => m_Inventory.CassetteServer(index);

        [Rpc(SendTo.Server)]
        void StashRpc(int index, byte x, byte y, byte rot) => m_Inventory.Stash.StashServer(index, x, y, rot);

        [Rpc(SendTo.Server)]
        void UnstashRpc(NetInventoryEntry from, byte x, byte y, byte rot) => m_Inventory.Stash.UnstashServer(from.ToEntry(), x, y, rot);

        [Rpc(SendTo.Server)]
        void StashMoveRpc(NetInventoryEntry from, byte x, byte y, byte rot) => m_Inventory.Stash.StashMoveServer(from.ToEntry(), x, y, rot);

        [Rpc(SendTo.Server)]
        void SellStashedRpc(NetInventoryEntry from) => m_Inventory.Stash.SellStashedServer(from.ToEntry());

        [Rpc(SendTo.Server)]
        void StashWorldRpc(NetworkObjectReference itemRef, byte x, byte y, byte rot)
        {
            if (itemRef.TryGet(out var obj)) m_Inventory.Stash.StashWorldServer(obj.GetComponent<WorldItem>(), x, y, rot);
        }

        [Rpc(SendTo.Server)]
        void SellWorldRpc(NetworkObjectReference itemRef)
        {
            if (itemRef.TryGet(out var obj)) m_Inventory.Stash.SellWorldServer(obj.GetComponent<WorldItem>());
        }
    }
}
