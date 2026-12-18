using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The links of a peer that is its own server (no network twin: tests, a game with no session): every request is
    /// handled right away by the server side of the same component — the code that sends it does not tell the two apart.
    /// </summary>
    public sealed class OfflinePlayerLink : IPlayerLink
    {
        readonly PlayerController m_P;
        public OfflinePlayerLink(PlayerController player) => m_P = player;

        static GameManager Game => GameManager.Instance;

        public void SendTerminal(int terminal, Detector steered, float yaw) => m_P.Terminals.TerminalServer(terminal, steered, yaw);
        public void SendUse(UseKind kind, int index) => Game?.Features.UseServer(m_P, kind, index);
        public void SendGadget() => Game?.Features.GadgetServer(m_P);
        public void SendBot(byte command) => Game?.Sewer.BotCommandServer(m_P, command);
        public void SendCheat(Cheat cheat, int arg) => m_P.Cheats.OnCheatRequest(cheat, arg);
        public void Teleport(Vector3 position, Quaternion rotation) { } // nothing to smooth: the transform is already there
        public void PlaceOwner(Vector3 position, float yaw) => m_P.Placement.PlaceFromServer(position, yaw);
        public void SendNoise(Vector3 position, float radius) => m_P.Noise.OnNoiseRequest(position, radius);
        public void SendGasKnockout() => m_P.Vitals.OnGasKnockoutRequest();
        public void SendRevive(PlayerController target) => m_P.Holds.OnReviveRequest(target);
        public void SendBuilt(int seed) => m_P.OnBuiltReport(seed);
        public void SendStruggle() => m_P.Ailments.OnStruggleRequest();
        public void SendHack(Detector target) => m_P.Holds.OnHackRequest(target);
        public void SendRemoteHack(Detector target, int terminal) => Game?.Hacks.RemoteHackServer(m_P, terminal, target);
        public void SendPing(Vector3 position) => m_P.Terminals.OnPingRequest(position);
        public void SendMark(Detector target) => m_P.Terminals.OnMarkRequest(target);
        public void SendMarkThing(Vector3 point) => m_P.Terminals.OnMarkThingRequest(point);
        public void SendHatch(bool hide) => m_P.Callouts.OnHatchRequest(hide);
        public void SendUseHand() => m_P.Hand.UseHandServer();
        public void SendHitFeedback(Vector3 awayFromSource) => m_P.OnHitFeedback(awayFromSource);
        public void SendFallHurt() => m_P.Loadout.OnFallHurtRequest();
        public void SendGear(GearAction action, Detector target, Vector3 point) => m_P.CraftedGear.OnGearRequest(action, target, point);
        public void SendLoadout(byte cls, byte item, bool ready) => m_P.Loadout.OnLoadoutRequest(cls, item, ready);
    }

    /// <summary>The backpack's requests on a peer that is its own server (<see cref="OfflinePlayerLink"/>).</summary>
    public sealed class OfflineInventoryLink : IInventoryLink
    {
        readonly PlayerInventory m_I;
        public OfflineInventoryLink(PlayerInventory inventory) => m_I = inventory;

        public void RequestPickup(WorldItem item, byte x, byte y, byte rot) => m_I.PickupServer(item, x, y, rot);
        public void RequestMove(int index, byte x, byte y, byte rot) => m_I.MoveServer(index, x, y, rot);
        public void RequestQuick(int slot) => m_I.QuickServer(slot);
        public void RequestSwapHand(int index) => m_I.SwapHandServer(index);
        public void RequestDrop(int index, Vector3 position, float yaw) => m_I.DropServer(index, position, yaw);
        public void RequestDeposit(int index) => m_I.DepositServer(index);
        public void RequestCassette(int index) => m_I.CassetteServer(index);
        public void RequestStash(int index, byte x, byte y, byte rot) => m_I.Stash.StashServer(index, x, y, rot);
        public void RequestUnstash(InventoryEntry from, byte x, byte y, byte rot) => m_I.Stash.UnstashServer(from, x, y, rot);
        public void RequestStashMove(InventoryEntry from, byte x, byte y, byte rot) => m_I.Stash.StashMoveServer(from, x, y, rot);
        public void RequestSellStashed(InventoryEntry from) => m_I.Stash.SellStashedServer(from);
        public void RequestStashWorld(WorldItem item, byte x, byte y, byte rot) => m_I.Stash.StashWorldServer(item, x, y, rot);
        public void RequestSellWorld(WorldItem item) => m_I.Stash.SellWorldServer(item);
        public void RequestStashAll() => m_I.Stash.StashAllServer();
        public void RequestTakeCargo(ulong cargo, byte x, byte y, byte rot) => m_I.CarBed.TakeCargoServer(Vehicles.CargoItem.Unpack(cargo), x, y, rot);
        public void RequestCargo(int index, byte x, byte y, byte rot) => m_I.CarBed.CargoServer(index, x, y, rot);
        public void RequestCargoMove(ulong cargo, byte x, byte y, byte rot) => m_I.CarBed.CargoMoveServer(Vehicles.CargoItem.Unpack(cargo), x, y, rot);
        public void RequestTakeRobotCargo(ulong robot, byte x, byte y, byte rot) => m_I.CarBed.TakeRobotCargoServer(robot, x, y, rot);
        public void RequestRecharge(int battery, int flashlight) => m_I.RechargeServer(battery, flashlight);
        public void RequestRechargeWorld(WorldItem battery, int flashlight) => m_I.RechargeWorldServer(battery, flashlight);
        public void RequestDropStashed(InventoryEntry from, Vector3 position, float yaw) => m_I.Stash.DropStashedServer(from, position, yaw);
        public void RequestBench(int index, byte x, byte y, byte rot) => m_I.Bench.BenchServer(index, x, y, rot);
        public void RequestUnbench(InventoryEntry from, byte x, byte y, byte rot) => m_I.Bench.UnbenchServer(from, x, y, rot);
        public void RequestBenchMove(InventoryEntry from, byte x, byte y, byte rot) => m_I.Bench.BenchMoveServer(from, x, y, rot);
        public void RequestShelf(byte shelf, int index, byte x, byte y, byte rot) => m_I.Bench.ShelfServer(shelf, index, x, y, rot);
        public void RequestUnshelf(byte shelf, InventoryEntry from, byte x, byte y, byte rot) => m_I.Bench.UnshelfServer(shelf, from, x, y, rot);
        public void RequestShelfMove(byte shelf, InventoryEntry from, byte x, byte y, byte rot) => m_I.Bench.ShelfMoveServer(shelf, from, x, y, rot);
        public void RequestCombine() => m_I.Bench.CombineServer();
        public void RequestCarUpgrade(byte upgrade) => m_I.Upgrades.CarUpgradeServer(upgrade);
    }

    /// <summary>The run's requests and broadcasts on a peer that is its own server (<see cref="OfflinePlayerLink"/>).</summary>
    public sealed class OfflineGameLink : IGameLink
    {
        readonly GameManager m_G;
        public OfflineGameLink(GameManager game) => m_G = game;

        public void RequestRestart() => m_G.RestartRunServer();
        public void BroadcastBanner(string text) => m_G.ShowBanner(text);
        public void BroadcastPing(ulong owner, PingKind kind, Vector3 position, ulong target) => m_G.ReceivePing(owner, kind, position, target);
        public void BroadcastHouseStats(string packed) => m_G.Stats.ReceiveHouseStats(packed);
        public void BroadcastSound(Stealth.Audio.GameSound sound, Vector3 at) => m_G.Features.ReceiveSound(sound, at);
    }
}
