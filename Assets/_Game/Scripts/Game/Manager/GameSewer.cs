using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The sewer and the car on the server: the team comes down the house's exit, opens the gate for the car, feeds loot
    /// into its engine (fuel), heaps things in its bed and drives into a tunnel to choose the next house. The drive burns
    /// the house's quota of fuel; while the next house is built every peer shows the car driving on (<see cref="DriveUntil"/>).
    /// Linus's backpack (<see cref="Stash"/>) is his own and rides with him from house to house; nothing is put away at a
    /// hatch — loot is carried down to the car (its bed, its hopper).
    /// </summary>
    public sealed class GameSewer
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;
        static SewerLocation TheSewer => SewerLocation.Active;
        static StorageBot TheStorageBot => StorageBot.Active;

        readonly GameManager m_Game;

        internal GameSewer(GameManager owner)
        {
            m_Game = owner;
        }

        readonly List<(byte shape, byte color)> m_Chewed = new();

        int m_ChewFuel;

        string m_ChewBy = "";

        /// <summary>Within reach of the car's hopper (a thing let go there goes into the shredder).</summary>
        public bool AtCar(Vector3 position) => TheCar != null && (TheCar.transform.position - position).magnitude <= InventoryCarBed.CarReach;

        /// <summary>Server: a thing thrown into the car's hopper: onto the shredder's pile — its fuel comes once it is chewed.</summary>
        public void GrindServer(PlayerController player, byte shape, byte color)
        {
            if (ItemCatalog.Unburnable(shape)) return;
            m_Game.Shredder.Add(shape, color, Session.ServerTime);
            if (player != null) m_ChewBy = player.Nick;
            m_Game.Stats.NoteServer(player, StatKind.Fuel, ItemCatalog.Value(shape, color));
        }

        /// <summary>Server: what the blades have finished becomes fuel at once; the banner when the pile is gone.</summary>
        internal void UpdateShredderServer()
        {
            m_Chewed.Clear();
            if (m_Game.Shredder.Tick(Session.ServerTime, m_Chewed) == 0) return;
            m_Game.CampSite.NoteBurnedForCampServer(m_Chewed.Count);
            int fuel = 0;
            foreach (var (shape, color) in m_Chewed) fuel += ItemCatalog.Value(shape, color);
            if (fuel > 0)
            {
                m_Game.CarExtras.ChargeTeleport(m_Game.Collected, fuel); // (what is over the drive's need recharges the red button)
                m_Game.Run.Deposit(fuel);
                m_StrandedAt = -1f;
                m_BurnableAt = 0f;
                m_ChewFuel += fuel;
            }
            if (m_Game.Shredder.Busy || m_ChewFuel <= 0) return;
            m_Game.Banner(Loc.Pack("banner.fuel_added", m_ChewBy, m_ChewFuel, m_Game.Collected, m_Game.FuelNeeded));
            m_ChewFuel = 0;
        }

        internal GameObject TeamCar;

        float m_FuelNagAt, m_StrandedAt = -1f;

        /// <summary>The stash of the hatch a player stands at (the entry or the exit of the house), null elsewhere.</summary>
        public TeamStash StashAt(Vector3 position)
        {
            // nothing is put away at the hatches (neither the entry nor the exit): only in the storage robot's crate
            var l = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || l == null) return null;
            return AtBot(position) ? m_Game.Stash : null;
        }

        /// <summary>Next to the storage robot (its stash in reach).</summary>
        static bool AtBot(Vector3 position)
        {
            var bot = TheStorageBot;
            return bot != null && StorageBotRules.InReach(bot.Mode, bot.transform.position, position);
        }

        internal StorageBot Bot;

        /// <summary>Server, a house starts (the car parked in the basement): Linus sleeps curled up in the car's trunk until called (on the basement floor without a car).</summary>
        internal void SpawnStorageBotServer(LevelLayout l)
        {
            if (m_Game.StorageBotPrefab == null) return;
            var trunk = StorageBot.TrunkSpot();
            var at = trunk ?? Basement.StashSpot(l.Cellar);
            var facing = StorageBot.Berth is Transform berth ? -berth.forward : Vector3.left;
            facing.y = 0f;
            var go = Session.Spawn(m_Game.StorageBotPrefab, at, Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing : Vector3.left));
            m_Game.Spawned.Add(go);
            Bot = go.GetComponent<StorageBot>();
            Bot?.BeginServer(trunk != null);
        }

        /// <summary>Server: a player's command to the storage robot — 0: come to me; 1: back to the car's trunk with the load.</summary>
        public void BotCommandServer(PlayerController player, byte command)
        {
            if (player == null || m_Game.Phase != RunPhase.Playing || Bot == null) return;
            var l = ActiveLevel.Layout;
            if (command == 0)
            {
                var answer = Bot.CallServer(player.transform.position, l);
                BotAnswer(answer, "banner.bot_coming", player.Nick); // (to everyone: who called him)
                if (answer == StorageBot.Answer.Coming) m_Game.Link.BroadcastPing(player.ClientId, PingKind.Linus, Bot.transform.position, 0);
                return;
            }
            BotAnswer(Bot.SendHomeServer(l), "banner.bot_home");
        }

        void BotAnswer(StorageBot.Answer answer, string coming, string caller = null)
        {
            if (answer == StorageBot.Answer.Busy) return;
            m_Game.Banner(answer == StorageBot.Answer.Coming && caller != null ? Loc.Pack(coming, caller)
                : Loc.Pack(answer switch { StorageBot.Answer.Coming => coming, StorageBot.Answer.Riding => "banner.bot_riding", _ => "banner.bot_no_way" }));
        }

        /// <summary>Server: the storage robot reached the grate over the caller but a watcher is in the room: it waits up there.</summary>
        public void StorageBotWaitsServer() => m_Game.Banner(Loc.Pack("banner.bot_unsafe"));

        /// <summary>Server: the lid over the shaft is opened (the storage robot pushes it open on its way through).</summary>
        public void OpenShaftServer()
        {
            if (m_Game.Phase != RunPhase.Playing || m_Game.OpenedKeys.Contains(OpenKeys.Shaft)) return;
            m_Game.OpenedKeys.Add(OpenKeys.Shaft);
        }

        /// <summary>Where the stash board of the hatch near this player hangs.</summary>
        public Vector3? TradePositionFor(Vector3 position)
        {
            var l = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || l == null) return null;
            var bot = TheStorageBot;
            return bot != null ? bot.transform.position : null; // the board hangs over the robot (the hatches have none)
        }

        /// <summary>Whether a thing dropped here burns into fuel: only at the car (its hopper, in the sewer or the basement) — not at a hatch, not at the storage robot.</summary>
        public bool CanBurnAt(Vector3 position)
        {
            bool atCar = TheCar != null && (TheCar.transform.position - position).magnitude <= InventoryCarBed.CarReach
                         && TheCar.DoorOpen(Vehicles.CarDoors.Bonnet); // (the van's shredder takes things with its bonnet open)
            return atCar && m_Game.Phase is RunPhase.Sewer or RunPhase.Playing;
        }

        /// <summary>
        /// Whether the stash board here has the burn zone: only the entry's stash where things burn — never the storage
        /// robot's crate (it may stand next to the car, but its board is a stash, not a fire).
        /// </summary>
        public bool CanBurnStashAt(Vector3 position, TeamStash stash) =>
            stash != null && stash == m_Game.Stash && !AtBot(position) && CanBurnAt(position);

        /// <summary>Server: fuel a player put in (a thing into the hopper or the entry hatch).</summary>
        public void BurnServer(PlayerController player, int fuel)
        {
            if (fuel <= 0) return;
            m_Game.Stats.NoteServer(player, StatKind.Fuel, fuel);
            m_Game.CampSite.NoteBurnedForCampServer(1); // (every caller burns one thing)
            m_Game.Run.Deposit(fuel);
            m_StrandedAt = -1f;
            m_Game.Banner(Loc.Pack("banner.fuel_added", player != null ? player.Nick : "", fuel, m_Game.Collected, m_Game.FuelNeeded));
        }

        /// <summary>
        /// Server: Linus is back in the trunk — what his backpack holds goes onto the car's floor by his den, where the team
        /// can reach it at the car (sent back with N he used to curl up with it all still on his back — play of P47, 2026-12-05).
        /// </summary>
        public void StorageBotHomeServer()
        {
            if (m_Game.Stash.Items.Count == 0) return;
            var things = m_Game.Stash.Items.ToList();
            PutOnCarServer(things.Select(e => (e.Shape, e.Color)), StorageBot.TrunkSpot() ?? (TheCar != null ? TheCar.transform.position : Vector3.zero));
            foreach (var e in things) m_Game.Stash.Take(e);
        }

        /// <summary>
        /// Server: things onto the car's floor, the biggest first, each at the clear spot nearest to <paramref name="near"/>
        /// (a world point) — all of them: the floor has no end.
        /// </summary>
        public void PutOnCarServer(IEnumerable<(byte shape, byte color)> things, Vector3 near)
        {
            var car = TheCar;
            var spot = car != null && car.Bed != null ? car.Bed.InverseTransformPoint(near) * 100f : Vector3.zero;
            m_Game.Cargo.PutAll(things, spot, car != null ? car.Floor : null);
        }

        /// <summary>
        /// Server, the car drives off from under the house: the house is left behind — the knocked out with it (each one raises
        /// the next quota, their things stay there); the bed and Linus's backpack ride along.
        /// </summary>
        bool LeaveHouseServer()
        {
            int down = PlayerController.All.Count(p => p.Downed);
            if (!m_Game.Run.EnterSewer(down)) return false;
            foreach (var p in PlayerController.All)
            {
                if (p.Downed) p.GetComponent<PlayerInventory>()?.ClearServer();
                p.Callouts.LeaveHatchServer();
            }
            if (down > 0) m_Game.Banner(Loc.Pack("banner.left_behind", down, Mathf.RoundToInt(m_Game.Run.Settings.DeathPenalty * down * 100)));
            return true;
        }

        internal void SpawnCarServer()
        {
            DespawnCarServer();
            var sewer = TheSewer;
            var prefab = m_Game.TeamCarPrefab;
            if (prefab == null || sewer == null) return;
            TeamCar = Session.Spawn(prefab, sewer.CarSpot.position, sewer.CarSpot.rotation);
        }

        internal void DespawnCarServer()
        {
            if (TeamCar != null) Session.Despawn(TeamCar);
            TeamCar = null;
        }

        /// <summary>Server: E at a seat, a door, the hopper, a thing lying in the car or the gate's lever.</summary>
        internal void UseSewerServer(PlayerController player, UseKind kind, int index)
        {
            var car = TheCar;
            switch (kind)
            {
                case UseKind.GateLever:
                    if (m_Game.Phase is RunPhase.Sewer or RunPhase.Playing && !m_Game.GateOpen) { m_Game.OpenedKeys.Add(OpenKeys.Gate); m_Game.Banner(Loc.Pack("banner.gate_open")); }
                    break;
                case UseKind.CarSeat:
                    // (on the drive nobody gets out, but may move over: the car goes by the clock, whoever sits at the wheel)
                    if (car != null && (m_Game.DriveUntil <= 0 || car.SeatOf(player.ClientId) is >= 0 and var now && now != index)) SitServer(player, car, index);
                    break;
                case UseKind.CarOut:
                    // (a front seat's door from inside; not on the drive: nobody gets out)
                    if (car != null && m_Game.DriveUntil <= 0)
                    {
                        int was = car.SeatOf(player.ClientId);
                        car.LeaveByDoorServer(player, index);
                        if (car.SeatOf(player.ClientId) != was) player.Noise.MadeServer(UseNoise.Radius(kind, Tuning.Player.Noise));
                    }
                    break;
                case UseKind.CarDoor:
                    if (car != null && m_Game.DriveUntil <= 0)
                    {
                        bool bonnet = car.DoorOpen(Vehicles.CarDoors.Bonnet);
                        car.ToggleDoorServer(index);
                        player.Noise.MadeServer(UseNoise.Radius(kind, Tuning.Player.Noise));
                        // the bonnet shut over the shredder: it finishes what it holds at once (the fuel comes on the next tick)
                        if (bonnet && !car.DoorOpen(Vehicles.CarDoors.Bonnet)) m_Game.Shredder.FinishNow(Session.ServerTime);
                    }
                    break;
                case UseKind.CarPanic:
                    m_Game.CarExtras.TeleportServer(player);
                    break;
                case UseKind.CarHopper:
                    FeedServer(player);
                    break;
                case UseKind.CarCargo:
                    if (index >= 0 && index < m_Game.Cargo.Count)
                    {
                        var item = m_Game.Cargo.Items[index];
                        if (player.GetComponent<PlayerInventory>().GiveServer(item.Shape, item.Color))
                        {
                            m_Game.Cargo.Remove(item);
                            player.Noise.MadeServer(UseNoise.Radius(kind, Tuning.Player.Noise));
                        }
                    }
                    break;
            }
        }

        /// <summary>Server: loot into the engine — the backpack's (what is held, worn or in a quick slot stays), or with none there everything in the bed.</summary>
        void FeedServer(PlayerController player)
        {
            // the backpack's loot (or with none in it the bed's) into the shredder: a pile it chews into fuel
            if (TheCar != null && !TheCar.DoorOpen(Vehicles.CarDoors.Bonnet)) return; // (the van's: under its shut bonnet)
            var inventory = player.GetComponent<PlayerInventory>();
            m_Chewed.Clear();
            if (inventory != null) inventory.TakeLootServer(m_Chewed);
            if (m_Chewed.Count == 0)
                foreach (var item in m_Game.Cargo.Items.ToArray())
                {
                    if (ItemCatalog.IsTool(item.Shape)) continue;
                    m_Chewed.Add((item.Shape, item.Color));
                    m_Game.Cargo.Remove(item);
                }
            foreach (var (shape, color) in m_Chewed) GrindServer(player, shape, color);
            if (m_Chewed.Count > 0) player.Noise.MadeServer(UseNoise.Radius(UseKind.CarHopper, Tuning.Player.Noise));
            m_Chewed.Clear();
        }

        /// <summary>Server: into a seat, or out of one — heard when it was done.</summary>
        static void SitServer(PlayerController player, Vehicles.Car car, int seat)
        {
            int was = car.SeatOf(player.ClientId);
            car.SitServer(player, seat);
            if (car.SeatOf(player.ClientId) != was) player.Noise.MadeServer(UseNoise.Radius(UseKind.CarSeat, Tuning.Player.Noise));
        }

        /// <summary>Whether a point is in the car, over its floor (where a thing dropped would lie in it), and the spot there (the floor's frame, cm).</summary>
        public bool OverCarBed(Vector3 at, out Vector3 spot)
        {
            spot = default;
            var car = TheCar;
            return car != null && m_Game.Phase is RunPhase.Sewer or RunPhase.Playing && car.OverBed(at, out spot);
        }

        /// <summary>
        /// Server: a thing dropped over the car's floor lies there, at the clear spot nearest to where it was let go, turned
        /// to <paramref name="yaw"/> (a world heading). False if it was not over the floor (the caller keeps it).
        /// </summary>
        public bool DropOnCarServer(byte shape, byte color, Vector3 at, float yaw)
        {
            if (!OverCarBed(at, out var spot)) return false;
            m_Game.Cargo.Put(shape, color, spot, TheCar.FloorYaw(yaw), TheCar.Floor);
            return true;
        }

        /// <summary>
        /// Server, in the sewer: the car standing in an open tunnel chooses it — with fuel for the drive a short countdown
        /// starts, without it the HUD says how much is missing. If the team cannot get the fuel any more (the tank, the bed
        /// and the backpacks together are not enough), the run ends after a warning. The drive itself: <see cref="DriveUntil"/>.
        /// </summary>
        internal void UpdateSewer()
        {
            if (m_Game.DriveUntil > 0)
            {
                m_Game.Arrivals.UpdateDriveServer();
                return;
            }
            UpdateRouteServer();
        }

        /// <summary>
        /// Server: the way on — in the sewer between houses or in the house's own sewer under it. The car standing in an open
        /// tunnel chooses its way; the team goes once it has the fuel for that way and everyone who can is in the car (a
        /// short countdown) — till then the way stays chosen and the team may go back up into the house for more.
        /// </summary>
        internal void UpdateRouteServer()
        {
            var sewer = TheSewer;
            var car = TheCar;
            var options = m_Game.RouteOptions;
            if (car != null) car.ClearSeatsServer(c => PlayerController.Find(c) != null && !PlayerController.Find(c).Downed);
            if (sewer == null || car == null || options.Count == 0) return;
            CheckStranded();
            int way = SewerBranches.WayOf(sewer.BranchAt(car.transform.position), options.Count);
            if (way < 0)
            {
                m_Game.GoAt = 0;
                m_Game.ChosenLane = -1;
                return;
            }
            int lane = options[way];
            if (m_Game.ChosenLane != lane)
            {
                m_Game.ChosenLane = lane; // the way is chosen (the next house starts generating), fuel or not: the team may go back up for more
                m_Game.GoAt = 0;
            }
            if (!AllAboard) { m_Game.GoAt = 0; return; } // the car waits for the team
            if (m_Game.Collected < m_Game.CostOf(lane))
            {
                m_Game.GoAt = 0;
                if (Time.time >= m_FuelNagAt)
                {
                    m_FuelNagAt = Time.time + 6f;
                    m_Game.Banner(Loc.Pack("banner.fuel_short", m_Game.Collected, m_Game.CostOf(lane)));
                }
                return;
            }
            if (m_Game.GoAt <= 0) { m_Game.GoAt = Session.ServerTime + m_Game.Run.Settings.VoteDelay; return; }
            if (Session.ServerTime >= m_Game.GoAt) DepartServer();
        }

        /// <summary>Everyone who can sit is in the car (the knocked out stay behind: they come round in the next house with nothing).</summary>
        static bool AllAboard
        {
            get
            {
                bool any = false;
                foreach (var p in PlayerController.All)
                {
                    if (p.Downed) continue;
                    if (p.SeatIndex < 0) return false;
                    any = true;
                }
                return any;
            }
        }

        void CheckStranded()
        {
            int cheapest = m_Game.CheapestCost;
            if (m_Game.Collected >= cheapest) { m_StrandedAt = -1f; return; }
            // (counted twice a second, not every frame: a walk over every item, stash and unopened crate — the crates'
            // contents drawn anew each time — ran every frame while the team was short of fuel; the grace is seconds)
            if (Time.time >= m_BurnableAt)
            {
                m_BurnableAt = Time.time + 0.5f;
                m_Burnable = BurnableLeft();
            }
            if (RunState.CanStillGo(m_Game.Collected, cheapest, m_Burnable)) { m_StrandedAt = -1f; return; }
            if (m_StrandedAt < 0f)
            {
                m_StrandedAt = Time.time;
                m_Game.Banner(Loc.Pack("banner.stranded", m_Game.Collected, cheapest));
                return;
            }
            if (Time.time - m_StrandedAt < m_Game.Run.Settings.StrandedGrace || !m_Game.Run.Strand()) return;
            m_Game.Saves.ForgetServer();
            m_Game.SewerScene.SyncLocation();
            m_Game.Banner(Loc.Pack("banner.run_over", m_Game.RunTotal));
        }

        float m_BurnableAt;

        int m_Burnable;

        /// <summary>The fuel the team could still burn: the car's bed, the backpacks, what lies in the house, its stashes and unopened crates.</summary>
        int BurnableLeft()
        {
            int burnable = CarHopper.BedFuel(m_Game.Cargo);
            foreach (var p in PlayerController.All) burnable += CarHopper.BackpackFuel(p.GetComponent<PlayerInventory>());
            foreach (var item in WorldItem.All) if (!ItemCatalog.IsTool(item.Shape)) burnable += item.Value;
            foreach (var hidden in m_Game.Hidden.Values) burnable += ItemCatalog.Value(hidden.shape, hidden.color); // in the house's drawers still
            var house = ActiveLevel.Layout;
            if (m_Game.Phase == RunPhase.Playing) // (Linus's backpack: reachable only in a house — in the sewer it does not save the team)
                foreach (var e in m_Game.Stash.Items)
                    if (!ItemCatalog.IsTool(e.Shape)) burnable += ItemCatalog.Value(e.Shape, e.Color);
            if (m_Game.Phase == RunPhase.Playing && house != null)
                foreach (int c in house.Crates)
                    if (!m_Game.IsOpened(OpenKeys.Crate(c)))
                        foreach (var (shape, color) in GameManager.CrateContents(house, c, m_Game.Features.Gadgets, GameManager.HouseLevel.Loot)) burnable += ItemCatalog.Value(shape, color);
            return burnable;
        }

        void DepartServer()
        {
            m_Game.GoAt = 0;
            int cost = m_Game.CostOf(m_Game.ChosenLane);
            if (m_Game.Collected < cost) return;
            bool fromHouse = m_Game.Phase == RunPhase.Playing;
            bool fromCamp = m_Game.InCamp;
            if (fromHouse && !LeaveHouseServer()) return;
            if (fromHouse) m_Game.Stats.SendHouseStatsServer();
            if (m_Game.Run.Advance(cost) != RunState.Exit.NextLevel) return;
            m_Game.CampSite.NoteDepartureForCampServer(fromHouse);
            if (fromCamp)
            {
                m_Game.CampSite.GiveCampLoadoutsServer();
                MetaRules.MarkAllSeen(m_Game.Camp, GameManager.CampRules); // (the board has shown what was new: the «new» stickers come off)
            }
            // the team stays in its seats: the car drives on down the tunnel to the next house's basement while the house is
            // built (GameManager.Arrival)
            m_Game.Arrivals.DepartCarServer(TheCar);
            m_Game.DriveUntil = m_Game.DepartAt + m_Game.Run.Settings.DriveTime; // (provisional: the change into the basement is set once the house stands)
            m_Game.ArriveAt = 0;
        }
    }
}
