using System.Collections.Generic;
using Stealth.Enemies;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// The house's guards and devices: who stands where by the roster and the danger zones, the storage workers, the
    /// dead renegades, the docked chargers, the cameras, lasers and sliding doors, kept away from the hatch.
    /// </summary>
    public static class SecurityPlanner
    {
        /// <summary>Fixed devices keep this far from the hatch on the ground floor (players start there).</summary>
        internal const float MinDeviceDistanceToHatch = 12.5f;

        /// <summary>
        /// The room a nurse keeps as her medical bay: one of <paramref name="open"/> with a bed of hers in it (<see cref="HaulRules.IsBed"/>). Of those,
        /// only on <paramref name="floor"/> if one is asked for (≥ 0: a floor's own robot does not leave it); then, in this
        /// order: not a green room while another will do (she is no staff of the calm rooms); not yet <paramref name="taken"/>
        /// by another nurse while there is a free one. Null where there is no such room (she stays where the roster put her).
        /// </summary>
        internal static PlanRoom BayFor(LevelLayout l, List<PlanRoom> open, HashSet<int> taken, System.Random rng, int floor = -1)
        {
            var from = new List<PlanRoom>();
            foreach (var p in l.Props)
            {
                if (!HaulRules.IsBed(p.Kind)) continue;
                var room = l.RoomAt(p.Position + Vector3.up * 0.3f);
                if (room != null && open.Contains(room) && !from.Contains(room)) from.Add(room);
            }
            if (floor >= 0) from = from.FindAll(r => r.Floor == floor);
            if (from.Count == 0) return null;
            from = Narrowed(from, r => l.ZoneOf(r.Id) != DangerZone.Green);
            from = Narrowed(from, r => !taken.Contains(r.Id));
            return from[rng.Next(from.Count)];
        }

        /// <summary>Those of <paramref name="rooms"/> that <paramref name="fit"/>, or all of them when none does.</summary>
        static List<PlanRoom> Narrowed(List<PlanRoom> rooms, System.Predicate<PlanRoom> fit)
        {
            var some = rooms.FindAll(fit);
            return some.Count > 0 ? some : rooms;
        }

        /// <summary>
        /// A house with a storage room has its workers: at least <paramref name="want"/> (once workers are on the roster),
        /// and all of them on the storage room's floor — wheels do not climb stairs, and their work is there.
        /// </summary>
        internal static void StorageWorkers(LevelLayout l, System.Random rng, SecuritySettings s, List<PlanRoom> candidates, int want, int fresh)
        {
            if (l.StorageRoom < 0) return;
            bool onRoster = false;
            foreach (var e in s.Roster.Robots) onRoster |= e.Kind == RobotKind.Worker && e.Weight > 0f && e.MinLevel <= l.LevelIndex;
            int workers = 0;
            foreach (var r in l.RobotSpawns) if (r.Kind == RobotKind.Worker) workers++;
            for (int i = l.RobotSpawns.Count - 1; onRoster && workers < want && i >= fresh; i--)
            {
                var r = l.RobotSpawns[i];
                if (r.Kind == RobotKind.Worker || RobotRoster.FactionOf(r.Kind) == Faction.Renegade) continue; // (a renegade keeps its lair)
                r.Kind = RobotKind.Worker;
                l.RobotSpawns[i] = r;
                workers++;
            }
            int floor = l.Plan.Rooms[l.StorageRoom].Floor;
            var rooms = candidates.FindAll(c => c.Floor == floor && c.Id != l.StorageRoom);
            if (rooms.Count == 0) return;
            for (int i = 0; i < l.RobotSpawns.Count; i++)
            {
                var r = l.RobotSpawns[i];
                if (r.Kind != RobotKind.Worker || r.Floor == floor) continue;
                var room = Weighted(rooms, rng);
                r.Floor = floor;
                r.Position = PatrolPlan.SpotIn(l, room, rng, 1.2f);
                l.RobotSpawns[i] = r;
            }
        }

        /// <summary>The house's robots, devices, cameras, lasers and doors (<see cref="SecurityPlacement"/>).</summary>
        internal static void Place(LevelLayout l, System.Random rng, BuildingSettings b, SecuritySettings s, int storageWorkers = 0) =>
            new SecurityPlacement(l, rng, b, s).Run(storageWorkers);

        /// <summary>
        /// Every dead part of the house without a renegade gets one by chance (<see cref="DangerSettings.DeadRenegadeChance"/>):
        /// a kind of the house's table, unlocked, that lives in this kind of house. Own stream: the other robots keep their rolls.
        /// </summary>
        internal static void DeadRenegades(LevelLayout l, SecuritySettings s, List<PlanRoom> dead)
        {
            if (dead.Count == 0 || !s.Enemies) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.DeadRenegades, 0));
            var kinds = new List<RosterEntry>();
            foreach (var e in s.Roster.Robots)
                if (e.MinLevel <= l.LevelIndex && e.Weight > 0f && RobotRoster.FactionOf(e.Kind) == Faction.Renegade && !RobotRoster.KeepsBay(e.Kind)
                    && RobotRoster.HouseScale(e.Kind, l.Kind, s.Roster.ByHouse) > 0f) kinds.Add(e);
            if (kinds.Count == 0) return;
            var seen = new HashSet<int>();
            foreach (var room in dead)
            {
                if (!seen.Add(room.Id) || room.Id == l.SealedRoom) continue; // (boarded up: none gets out)
                // the part this room belongs to: the dead rooms joined to it
                var part = new List<PlanRoom> { room };
                for (int k = 0; k < part.Count; k++)
                    foreach (var o in dead)
                        if (o.Id != l.SealedRoom && !seen.Contains(o.Id) && Joined(l, part[k].Id, o.Id)) { seen.Add(o.Id); part.Add(o); }
                bool lived = false;
                foreach (var sp in l.RobotSpawns)
                    if (RobotRoster.FactionOf(sp.Kind) == Faction.Renegade && part.Exists(r => l.RoomAt(sp.Position + Vector3.up * 0.3f) == r)) lived = true;
                if (lived || rng.NextDouble() >= s.Danger.DeadRenegadeChance) continue;
                var home = part[rng.Next(part.Count)];
                var kind = RobotRoster.PickRobot(kinds.ToArray(), l.LevelIndex, rng);
                l.RobotSpawns.Add(new RobotSpawn { Kind = kind, Floor = home.Floor, Position = PatrolPlan.SpotIn(l, home, rng, 1.2f), Rotation = Quaternion.Euler(0, rng.Next(360), 0) });
            }
        }

        internal static bool Joined(LevelLayout l, int a, int b)
        {
            foreach (var d in l.Doorways) if ((d.RoomA == a && d.RoomB == b) || (d.RoomA == b && d.RoomB == a)) return true;
            return false;
        }

        /// <summary>
        /// The new mode: every guard rests on a charging dock (<see cref="LevelLayout.ChargingDocks"/>; without a charging
        /// room, where it stands) — the workshop's charging rooms first — and at least <see cref="SecuritySettings.SleepingGuards"/>
        /// of them are there. Up to <see cref="ChargingSettings.RedSleepers"/> of the core's own robots (servants that walk)
        /// rest on the core's charging docks, only there (<see cref="ChargingRooms.MayCharge"/>); the rest of them patrol.
        /// Spare docks stay empty; robots beyond a room's docks rest on its open floor.
        /// </summary>
        internal static void DockGuards(LevelLayout l, SecuritySettings s)
        {
            int guards = 0;
            foreach (var r in l.RobotSpawns) if (r.Kind == RobotKind.Guard) guards++;
            var yellow = l.ChargingRooms.FindAll(c => l.ZoneOf(c) != DangerZone.Red);
            var red = l.ChargingRooms.FindAll(c => l.ZoneOf(c) == DangerZone.Red);
            var guardRooms = yellow.Count > 0 ? yellow : red;
            // (no charging room — the rooms test — no guards beyond the roster's)
            for (; guardRooms.Count > 0 && guards < s.SleepingGuards; guards++)
            {
                var p = l.Plan.Rooms[guardRooms[0]].Center;
                l.RobotSpawns.Add(new RobotSpawn { Kind = RobotKind.Guard, Floor = LevelLayout.FloorOf(p.y), Position = p, Rotation = Quaternion.identity });
            }
            // who rests where: the guards over the guards' rooms in turn, the core's sleepers over the core's rooms
            var who = new List<(int spawn, int room)>();
            int g = 0, sleepers = 0;
            for (int i = 0; i < l.RobotSpawns.Count; i++)
            {
                var kind = l.RobotSpawns[i].Kind;
                if (kind == RobotKind.Guard) who.Add((i, guardRooms.Count > 0 ? guardRooms[g++ % guardRooms.Count] : -1));
                else if (red.Count > 0 && sleepers < s.Charging.RedSleepers && Sleeper(kind)) who.Add((i, red[sleepers++ % red.Count]));
            }
            foreach (int room in l.ChargingRooms)
            {
                int n = 0;
                foreach (var (_, r) in who) if (r == room) n++;
                ChargingRooms.Docks(l, room, n); // a spot for every robot resting there
            }
            var taken = new HashSet<int>();
            foreach (var (i, room) in who)
            {
                var r = l.RobotSpawns[i];
                int dock = -1;
                for (int d = 0; d < l.ChargingDocks.Count && dock < 0; d++)
                    if (!taken.Contains(d) && l.RoomOfDock(l.ChargingDocks[d]) == room) dock = d;
                if (dock >= 0)
                {
                    taken.Add(dock);
                    var d = l.ChargingDocks[dock];
                    r.Position = d.position;
                    r.Rotation = d.rotation;
                    r.Floor = LevelLayout.FloorOf(d.position.y);
                }
                else if (r.Kind != RobotKind.Guard) continue; // (a core robot with no dock left: it patrols)
                r.Docked = true;
                l.RobotSpawns[i] = r;
            }
        }

        /// <summary>A robot of the core that may sleep on a core charging dock: a servant that walks (the renegades keep their lairs, the devices their walls).</summary>
        internal static bool Sleeper(RobotKind kind) => RobotRoster.ZoneOf(kind) == DangerZone.Red && RobotRoster.FactionOf(kind) == Faction.Servant
            && !RobotRoster.IsDevice(kind) && kind is not (RobotKind.Guard or RobotKind.Turret);

        /// <summary>A room picked with a chance growing with its area (a hall holds more guards than a closet).</summary>
        /// <summary>A room by size (bigger: likelier); with <paramref name="deep"/> &gt; 0 the rooms deep inside count more too.</summary>
        internal static PlanRoom Weighted(List<PlanRoom> rooms, System.Random rng, LevelLayout l = null, float deep = 0f)
        {
            float Weight(PlanRoom r) => Mathf.Sqrt(Mathf.Max(1f, r.Area)) * (1f + (l != null ? deep * l.DepthShare(r.Id) : 0f));
            float total = 0f;
            foreach (var r in rooms) total += Weight(r);
            float roll = (float)rng.NextDouble() * total;
            foreach (var r in rooms)
            {
                roll -= Weight(r);
                if (roll <= 0f) return r;
            }
            return rooms[rooms.Count - 1];
        }

        /// <summary>
        /// A random doorway for a pressure plate out of <paramref name="doors"/> (indices in <see cref="LevelLayout.Doorways"/>;
        /// not next to the hatch, not a calm one); it is removed from the list. False if none.
        /// </summary>
        internal static bool TakeDoorway(LevelLayout l, List<int> doors, System.Random rng, out int doorway, System.Func<int, bool> calm)
        {
            doorway = -1;
            var free = new List<int>();
            for (int i = 0; i < doors.Count; i++)
            {
                if (calm(doors[i])) continue;
                var p = l.Doorways[doors[i]].Position;
                if (LevelLayout.FloorOf(p.y) == 0 && Vector3.Distance(p, l.HatchPosition) < MinDeviceDistanceToHatch) continue;
                free.Add(i);
            }
            if (free.Count == 0) return false;
            int k = free[rng.Next(free.Count)];
            doorway = doors[k];
            doors.RemoveAt(k);
            return true;
        }

        /// <summary>
        /// The doors every house has, guarded or not: a flat's entry, a bathroom, a toilet, a bedroom, the plant room
        /// (<see cref="DoorRules.Always"/>), and the paint booth's sliding door (wide enough for a car, never locked).
        /// </summary>
        internal static void OwnDoors(LevelLayout l)
        {
            for (int i = 0; i < l.Doorways.Count; i++)
                if (DoorRules.Always(l, l.Doorways[i])) l.AutoDoors.Add(i);
            if (l.BoothDoorway < 0) return;
            l.BoothDoor = l.AutoDoors.Count;
            l.AutoDoors.Add(l.BoothDoorway);
        }
    }
}
