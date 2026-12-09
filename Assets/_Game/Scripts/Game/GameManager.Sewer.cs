using System.Collections.Generic;
using System.Linq;
using Stealth.Configs;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The sewer and the car on the server: the team comes down the house's exit, opens the gate for the car, feeds loot
    /// into its engine (fuel), heaps things in its bed and drives into a tunnel to choose the next house. The drive burns
    /// the house's quota of fuel; while the next house is built every peer shows the car driving on (<see cref="DriveUntil"/>).
    /// Linus's backpack (<see cref="Stash"/>) is his own and rides with him from house to house; nothing is put away at a
    /// hatch — loot is carried down to the car (its bed, its hopper).
    /// </summary>
    public partial class GameManager
    {
        [Tooltip("The team's pickup (networked, spawned in the sewer).")]
        public GameObject CarPrefab;
        [Tooltip("The team's storage robot (StorageBot): the stash rides in it.")]
        public GameObject StorageBotPrefab;

        /// <summary>What lies in the car's bed (the whole run, replicated).</summary>
        public Cargo Cargo { get; } = new();
        /// <summary>The car's shredder: things thrown into its hopper heap up and are torn up a few at a time into fuel (replicated).</summary>
        public Shredder Shredder { get; } = new();
        readonly List<(byte shape, byte color)> m_Chewed = new();
        int m_ChewFuel;
        string m_ChewBy = "";

        /// <summary>Within reach of the car's hopper (a thing let go there goes into the shredder).</summary>
        public bool AtCar(Vector3 position) => Car.Active != null && (Car.Active.transform.position - position).magnitude <= InventoryCarBed.CarReach;

        /// <summary>Server: a thing thrown into the car's hopper: onto the shredder's pile — its fuel comes once it is chewed.</summary>
        public void GrindServer(PlayerController player, byte shape, byte color)
        {
            if (ItemCatalog.Unburnable(shape)) return;
            Shredder.Add(shape, color, Session.ServerTime);
            if (player != null) m_ChewBy = player.Nick;
            NoteServer(player, StatKind.Fuel, ItemCatalog.Value(shape, color));
        }

        /// <summary>Server: what the blades have finished becomes fuel at once; the banner when the pile is gone.</summary>
        void UpdateShredderServer()
        {
            m_Chewed.Clear();
            if (Shredder.Tick(Session.ServerTime, m_Chewed) == 0) return;
            NoteBurnedForCampServer(m_Chewed.Count);
            int fuel = 0;
            foreach (var (shape, color) in m_Chewed) fuel += ItemCatalog.Value(shape, color);
            if (fuel > 0)
            {
                ChargeTeleport(Collected, fuel); // (what is over the drive's need recharges the red button)
                m_Run.Deposit(fuel);
                m_StrandedAt = -1f;
                m_BurnableAt = 0f;
                m_ChewFuel += fuel;
            }
            if (Shredder.Busy || m_ChewFuel <= 0) return;
            Banner(Loc.Pack("banner.fuel_added", m_ChewBy, m_ChewFuel, Collected, FuelNeeded));
            m_ChewFuel = 0;
        }
        /// <summary>Server time until which the drive to the next house is shown on every peer, 0 = not driving. Replicated.</summary>
        public double DriveUntil { get; set; }

        public bool GateOpen => IsOpened(OpenKeys.Gate);

        GameObject m_Car;
        float m_FuelNagAt, m_StrandedAt = -1f;

        // ------------------------------------------------------------------ stashes of the two hatches

        /// <summary>The stash of the hatch a player stands at (the entry or the exit of the house), null elsewhere.</summary>
        public TeamStash StashAt(Vector3 position)
        {
            // nothing is put away at the hatches (neither the entry nor the exit): only in the storage robot's crate
            var l = ActiveLevel.Layout;
            if (Phase != RunPhase.Playing || l == null) return null;
            return AtBot(position) ? Stash : null;
        }

        /// <summary>Next to the storage robot (its stash in reach).</summary>
        static bool AtBot(Vector3 position)
        {
            var bot = StorageBot.Active;
            return bot != null && StorageBotRules.InReach(bot.Mode, bot.transform.position, position);
        }

        // ------------------------------------------------------------------ the storage robot

        StorageBot m_Bot;

        /// <summary>Server, a house starts (the car parked in the basement): Linus sleeps curled up in the car's trunk until called (on the basement floor without a car).</summary>
        void SpawnStorageBotServer(LevelLayout l)
        {
            if (StorageBotPrefab == null) return;
            var trunk = StorageBot.TrunkSpot();
            var at = trunk ?? Basement.StashSpot(l.Cellar);
            var facing = Car.Active != null && Car.Active.Bed != null ? -Car.Active.Bed.forward : Vector3.left;
            facing.y = 0f;
            var go = Session.Spawn(StorageBotPrefab, at, Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing : Vector3.left));
            m_Spawned.Add(go);
            m_Bot = go.GetComponent<StorageBot>();
            m_Bot?.BeginServer(trunk != null);
        }

        /// <summary>Server: a player's command to the storage robot — 0: come to me; 1: back to the car's trunk with the load.</summary>
        public void BotCommandServer(PlayerController player, byte command)
        {
            if (player == null || Phase != RunPhase.Playing || m_Bot == null) return;
            var l = ActiveLevel.Layout;
            if (command == 0)
            {
                BotAnswer(m_Bot.CallServer(player.transform.position, l), "banner.bot_coming", player.Nick); // (to everyone: who called him)
                return;
            }
            BotAnswer(m_Bot.SendHomeServer(l), "banner.bot_home");
        }

        void BotAnswer(StorageBot.Answer answer, string coming, string caller = null)
        {
            if (answer == StorageBot.Answer.Busy) return;
            Banner(answer == StorageBot.Answer.Coming && caller != null ? Loc.Pack(coming, caller)
                : Loc.Pack(answer switch { StorageBot.Answer.Coming => coming, StorageBot.Answer.Riding => "banner.bot_riding", _ => "banner.bot_no_way" }));
        }

        /// <summary>Server: the storage robot reached the grate over the caller but a watcher is in the room: it waits up there.</summary>
        public void StorageBotWaitsServer() => Banner(Loc.Pack("banner.bot_unsafe"));

        /// <summary>Server: the lid over the shaft is opened (the storage robot pushes it open on its way through).</summary>
        public void OpenShaftServer()
        {
            if (Phase != RunPhase.Playing || m_Opened.Contains(OpenKeys.Shaft)) return;
            m_Opened.Add(OpenKeys.Shaft);
            OpenedVersion++;
        }

        /// <summary>In the basement the team arrives in.</summary>
        public static bool InBasement(Vector3 position)
        {
            var l = ActiveLevel.Layout;
            return l != null && Basement.Contains(l.Cellar, position);
        }

        /// <summary>Where the stash board of the hatch near this player hangs.</summary>
        public Vector3? TradePositionFor(Vector3 position)
        {
            var l = ActiveLevel.Layout;
            if (Phase != RunPhase.Playing || l == null) return null;
            var bot = StorageBot.Active;
            return bot != null ? bot.transform.position : null; // the board hangs over the robot (the hatches have none)
        }

        /// <summary>Whether a thing dropped here burns into fuel: only at the car (its hopper, in the sewer or the basement) — not at a hatch, not at the storage robot.</summary>
        public bool CanBurnAt(Vector3 position)
        {
            bool atCar = Car.Active != null && (Car.Active.transform.position - position).magnitude <= InventoryCarBed.CarReach;
            return atCar && Phase is RunPhase.Sewer or RunPhase.Playing;
        }

        /// <summary>
        /// Whether the stash board here has the burn zone: only the entry's stash where things burn — never the storage
        /// robot's crate (it may stand next to the car, but its board is a stash, not a fire).
        /// </summary>
        public bool CanBurnStashAt(Vector3 position, TeamStash stash) =>
            stash != null && stash == Stash && !AtBot(position) && CanBurnAt(position);

        /// <summary>Server: fuel a player put in (a thing into the hopper or the entry hatch).</summary>
        public void BurnServer(PlayerController player, int fuel)
        {
            if (fuel <= 0) return;
            NoteServer(player, StatKind.Fuel, fuel);
            NoteBurnedForCampServer(1); // (every caller burns one thing)
            m_Run.Deposit(fuel);
            m_StrandedAt = -1f;
            Banner(Loc.Pack("banner.fuel_added", player != null ? player.Nick : "", fuel, Collected, FuelNeeded));
        }

        /// <summary>
        /// Server: Linus is back in the trunk — what his backpack holds goes into the bed, where the team can reach it at the
        /// car (sent back with N he used to curl up with it all still on his back — play of P47, 2026-12-05), the biggest
        /// first; what finds no room in the bed stays in his backpack.
        /// </summary>
        public void StorageBotHomeServer()
        {
            if (Stash.Items.Count == 0) return;
            var order = Stash.Items.OrderByDescending(e => ItemCatalog.Cells(e.Shape)).ToList();
            foreach (var e in order)
                if (Cargo.TryPut(e.Shape, e.Color, null, out _)) Stash.Take(e);
        }

        /// <summary>
        /// Server, the car drives off from under the house: the house is left behind — the knocked out with it (each one raises
        /// the next quota, their things stay there); the bed and Linus's backpack ride along.
        /// </summary>
        bool LeaveHouseServer()
        {
            int down = PlayerController.All.Count(p => p.KnockedOut);
            float clock = HouseClock;
            if (!m_Run.EnterSewer(down)) return false;
            m_CarriedDanger = Escalation.Carry(clock, m_Run.Settings.Escalation);
            foreach (var p in PlayerController.All)
            {
                if (p.KnockedOut) p.GetComponent<PlayerInventory>()?.ClearServer();
                p.Callouts.LeaveHatchServer();
            }
            if (down > 0) Banner(Loc.Pack("banner.left_behind", down, Mathf.RoundToInt(m_Run.Settings.DeathPenalty * down * 100)));
            return true;
        }

        // ------------------------------------------------------------------ the car

        void SpawnCarServer()
        {
            DespawnCarServer();
            var sewer = SewerLocation.Active;
            if (CarPrefab == null || sewer == null) return;
            m_Car = Session.Spawn(CarPrefab, sewer.CarSpot.position, sewer.CarSpot.rotation);
        }

        void DespawnCarServer()
        {
            if (m_Car != null) Session.Despawn(m_Car);
            m_Car = null;
        }

        /// <summary>Server: E at a seat, the hopper, a thing in the bed or the gate's lever.</summary>
        void UseSewerServer(PlayerController player, UseKind kind, int index)
        {
            var car = Car.Active;
            switch (kind)
            {
                case UseKind.GateLever:
                    if (Phase is RunPhase.Sewer or RunPhase.Playing && !GateOpen) { m_Opened.Add(OpenKeys.Gate); OpenedVersion++; Banner(Loc.Pack("banner.gate_open")); }
                    break;
                case UseKind.CarSeat:
                    if (car != null && DriveUntil <= 0) car.SitServer(player, index);
                    break;
                case UseKind.CarPanic:
                    TeleportServer(player);
                    break;
                case UseKind.CarHopper:
                    FeedServer(player);
                    break;
                case UseKind.CarCargo:
                    if (index >= 0 && index < Cargo.Count)
                    {
                        var item = Cargo.Items[index];
                        if (player.GetComponent<PlayerInventory>().GiveServer(item.Shape, item.Color)) Cargo.Remove(item);
                    }
                    break;
            }
        }

        /// <summary>Server: loot into the engine — the backpack's, or with an empty backpack everything in the bed.</summary>
        void FeedServer(PlayerController player)
        {
            // the backpack's loot (or with an empty backpack the bed's) into the shredder: a pile it chews into fuel
            var inventory = player.GetComponent<PlayerInventory>();
            m_Chewed.Clear();
            if (inventory != null) inventory.TakeLootServer(m_Chewed);
            if (m_Chewed.Count == 0)
                foreach (var item in Cargo.Items.ToArray())
                {
                    if (ItemCatalog.IsTool(item.Shape)) continue;
                    m_Chewed.Add((item.Shape, item.Color));
                    Cargo.Remove(item);
                }
            foreach (var (shape, color) in m_Chewed) GrindServer(player, shape, color);
            m_Chewed.Clear();
        }

        /// <summary>Whether a point is over the car's bed (where a thing dropped would lie in it), and the spot there (bed cm).</summary>
        public bool OverCarBed(Vector3 at, out Vector2 spot)
        {
            spot = default;
            var car = Car.Active;
            return car != null && Phase is RunPhase.Sewer or RunPhase.Playing && car.OverBed(at, out spot);
        }

        /// <summary>
        /// Server: a thing dropped over the car's bed lies there, on the free cells nearest to the spot. False if it was not
        /// over the bed or the bed has no room for it (the caller keeps it).
        /// </summary>
        public bool DropOnCarServer(byte shape, byte color, Vector3 at) =>
            OverCarBed(at, out var spot) && Cargo.TryPut(shape, color, spot, out _);

        // ------------------------------------------------------------------ choosing the way and driving on

        /// <summary>
        /// Server, in the sewer: the car standing in an open tunnel chooses it — with fuel for the drive a short countdown
        /// starts, without it the HUD says how much is missing. If the team cannot get the fuel any more (the tank, the bed
        /// and the backpacks together are not enough), the run ends after a warning. The drive itself: <see cref="DriveUntil"/>.
        /// </summary>
        void UpdateSewer()
        {
            if (DriveUntil > 0)
            {
                UpdateDriveServer();
                return;
            }
            UpdateRouteServer();
        }

        /// <summary>
        /// Server: the way on — in the sewer between houses or in the house's own sewer under it. The car standing in an open
        /// tunnel chooses its way; the team goes once it has the fuel for that way and everyone who can is in the car (a
        /// short countdown) — till then the way stays chosen and the team may go back up into the house for more.
        /// </summary>
        void UpdateRouteServer()
        {
            var sewer = SewerLocation.Active;
            var car = Car.Active;
            var options = RouteOptions;
            if (car != null) car.ClearSeatsServer(c => PlayerController.Find(c) != null && !PlayerController.Find(c).Downed);
            if (sewer == null || car == null || options.Count == 0) return;
            CheckStranded();
            int way = SewerBranches.WayOf(sewer.BranchAt(car.transform.position), options.Count);
            if (way < 0)
            {
                GoAt = 0;
                ChosenLane = -1;
                return;
            }
            int lane = options[way];
            if (ChosenLane != lane)
            {
                ChosenLane = lane; // the way is chosen (the next house starts generating), fuel or not: the team may go back up for more
                GoAt = 0;
            }
            if (!AllAboard) { GoAt = 0; return; } // the car waits for the team
            if (Collected < CostOf(lane))
            {
                GoAt = 0;
                if (Time.time >= m_FuelNagAt)
                {
                    m_FuelNagAt = Time.time + 6f;
                    Banner(Loc.Pack("banner.fuel_short", Collected, CostOf(lane)));
                }
                return;
            }
            if (GoAt <= 0) { GoAt = Session.ServerTime + m_Run.Settings.VoteDelay; return; }
            if (Session.ServerTime >= GoAt) DepartServer();
        }

        /// <summary>Everyone who can sit is in the car (the knocked out stay behind: they come round in the next house with nothing).</summary>
        static bool AllAboard
        {
            get
            {
                bool any = false;
                foreach (var p in PlayerController.All)
                {
                    if (p.KnockedOut) continue;
                    if (p.SeatIndex < 0) return false;
                    any = true;
                }
                return any;
            }
        }

        void CheckStranded()
        {
            int cheapest = CheapestCost;
            if (Collected >= cheapest) { m_StrandedAt = -1f; return; }
            // (counted twice a second, not every frame: a walk over every item, stash and unopened crate — the crates'
            // contents drawn anew each time — ran every frame while the team was short of fuel; the grace is seconds)
            if (Time.time >= m_BurnableAt)
            {
                m_BurnableAt = Time.time + 0.5f;
                m_Burnable = BurnableLeft();
            }
            if (RunState.CanStillGo(Collected, cheapest, m_Burnable)) { m_StrandedAt = -1f; return; }
            if (m_StrandedAt < 0f)
            {
                m_StrandedAt = Time.time;
                Banner(Loc.Pack("banner.stranded", Collected, cheapest));
                return;
            }
            if (Time.time - m_StrandedAt < m_Run.Settings.StrandedGrace || !m_Run.Strand()) return;
            SyncLocation();
            Banner(Loc.Pack("banner.run_over", RunTotal));
        }

        float m_BurnableAt;
        int m_Burnable;

        /// <summary>The fuel the team could still burn: the car's bed, the backpacks, what lies in the house, its stashes and unopened crates.</summary>
        int BurnableLeft()
        {
            int burnable = CarHopper.BedFuel(Cargo);
            foreach (var p in PlayerController.All) burnable += CarHopper.BackpackFuel(p.GetComponent<PlayerInventory>());
            foreach (var item in WorldItem.All) if (!ItemCatalog.IsTool(item.Shape)) burnable += item.Value;
            foreach (var hidden in m_Hidden.Values) burnable += ItemCatalog.Value(hidden.shape, hidden.color); // in the house's drawers still
            var house = ActiveLevel.Layout;
            if (Phase == RunPhase.Playing) // (Linus's backpack: reachable only in a house — in the sewer it does not save the team)
                foreach (var e in Stash.Items)
                    if (!ItemCatalog.IsTool(e.Shape)) burnable += ItemCatalog.Value(e.Shape, e.Color);
            if (Phase == RunPhase.Playing && house != null)
                foreach (int c in house.Crates)
                    if (!IsOpened(OpenKeys.Crate(c)))
                        foreach (var (shape, color) in CrateContents(house, c, Gadgets, HouseLevel.Loot)) burnable += ItemCatalog.Value(shape, color);
            return burnable;
        }

        void DepartServer()
        {
            GoAt = 0;
            int cost = CostOf(ChosenLane);
            if (Collected < cost) return;
            bool fromHouse = Phase == RunPhase.Playing;
            bool fromCamp = InCamp;
            if (fromHouse && !LeaveHouseServer()) return;
            if (fromHouse) SendHouseStatsServer();
            if (m_Run.Advance(cost) != RunState.Exit.NextLevel) return;
            NoteDepartureForCampServer(fromHouse);
            if (fromCamp)
            {
                GiveCampLoadoutsServer();
                MetaRules.MarkAllSeen(Camp, CampRules); // (the board has shown what was new: the «new» stickers come off)
            }
            // the team stays in its seats: the car drives on down the tunnel to the next house's basement while the house is
            // built (GameManager.Arrival)
            DepartCarServer(Car.Active);
            DriveUntil = DepartAt + m_Run.Settings.DriveTime; // (provisional: the change into the basement is set once the house stands)
            ArriveAt = 0;
        }
    }
}
