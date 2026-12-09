using System.Collections.Generic;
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
        /// Some office desks become security terminals (own stream: the rest of the house does not shift). Not in the lobby,
        /// and as far from each other as the desks allow, so the two kinds are not side by side.
        /// </summary>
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

        internal static void Place(LevelLayout l, System.Random rng, BuildingSettings b, SecuritySettings s, int storageWorkers = 0)
        {
            int level = l.LevelIndex;
            // Rooms for guards and devices: not the lobby nor right next to it.
            var candidates = new List<PlanRoom>();
            foreach (var r in l.Rooms)
                if (r.Id != l.LobbyRoom && (r.Floor > 0 || (r.Depth >= 2 && Vector3.Distance(r.Center, l.HatchPosition) > MinDeviceDistanceToHatch + 1f)))
                    candidates.Add(r);
            if (candidates.Count == 0) foreach (var r in l.Rooms) if (r.Id != l.LobbyRoom) candidates.Add(r);

            // robots are not shut in the vault or in the hidden room (they cannot get out of either)
            var open = candidates.FindAll(r => r.Id != l.VaultRoom && r.Id != l.HiddenRoom);
            if (open.Count == 0) open = candidates;
            // the dead rooms are not worth the servants' while: the renegades live there instead
            var dead = l.Plan.Rooms.FindAll(r => l.ZoneOf(r.Id) == DangerZone.Dead);
            var alive = open.FindAll(r => l.ZoneOf(r.Id) != DangerZone.Dead);
            if (alive.Count > 0) open = alive;

            int robots = s.RobotsFor(l.FloorArea, level, l.Players);
            // the guards rest on their docks (at least SleepingGuards of them)
            var table = s.Roster.Robots;
            var freshRobots = RobotRoster.Newcomers(table, level);
            var freshDevices = RobotRoster.Newcomers(s.Roster.Devices, level);
            // (a house that introduces more kinds than it has robots still shows each of them)
            for (int i = 0; i < (robots > 0 ? Mathf.Max(robots, freshRobots.Count) : 0); i++)
            {
                // the house that introduces a kind shows it, in a room dangerous enough for it
                bool fresh = i < freshRobots.Count && RobotRoster.HouseScale(freshRobots[i], l.Kind, s.Roster.ByHouse) > 0f;
                var rooms = fresh ? open.FindAll(c => DangerZones.Rank(l.ZoneOf(c.Id)) >= DangerZones.Rank(RobotRoster.ZoneOf(freshRobots[i]))) : open;
                if (rooms.Count == 0) rooms = open;
                // Every floor gets at least one robot, then they spread (bigger rooms more likely; nobody is shut in the vault).
                PlanRoom room;
                if (i < l.Floors)
                {
                    var onFloor = rooms.FindAll(c => c.Floor == i);
                    room = onFloor.Count > 0 ? Weighted(onFloor, rng, l, s.DeepRoomWeight) : rooms[rng.Next(rooms.Count)];
                }
                else room = Weighted(rooms, rng, l, s.DeepRoomWeight);
                var pos = PatrolPlan.SpotIn(l, room, rng, 1.2f);
                if (room.Floor == 0 && Vector3.Distance(pos, l.HatchPosition) < MinDeviceDistanceToHatch) pos = room.Center;
                // who works in a room is a matter of its zone: staff in the green ones, guards from the yellow, the worst in the red
                var zone = l.ZoneOf(room.Id);
                RobotKind Pick() => RobotRoster.PickRobot(table, level, rng, zone, l.Kind, s.Roster, s.Danger.OwnZoneWeight);
                var kind = fresh ? freshRobots[i] : Pick();
                // workers haul loot to the storage room: no storage room, no workers
                for (int k = 0; k < 6 && kind == RobotKind.Worker && l.StorageRoom < 0; k++) kind = Pick();
                if (kind == RobotKind.Worker && l.StorageRoom < 0) kind = zone == DangerZone.Green ? RobotKind.Listener : RobotKind.Guard;
                // the spider webs its room shut: not the guards' charging room (it took it over, docks and all — play of P47,
                // 2026-12-05); the new roll only in that case, so other houses keep their robots
                if (kind == RobotKind.Spider && l.IsChargingRoom(room.Id))
                {
                    var others = rooms.FindAll(c => !l.IsChargingRoom(c.Id) && (i >= l.Floors || c.Floor == i)); // (every floor keeps its robot)
                    if (others.Count == 0) others = rooms.FindAll(c => !l.IsChargingRoom(c.Id));
                    if (others.Count == 0) others = open.FindAll(c => !l.IsChargingRoom(c.Id));
                    if (others.Count > 0)
                    {
                        room = Weighted(others, rng, l, s.DeepRoomWeight);
                        pos = PatrolPlan.SpotIn(l, room, rng, 1.2f);
                        if (room.Floor == 0 && Vector3.Distance(pos, l.HatchPosition) < MinDeviceDistanceToHatch) pos = room.Center;
                    }
                }
                // a renegade makes its lair in a dead room, where no servant comes (own stream: the rest keeps its rolls)
                if (RobotRoster.FactionOf(kind) == Faction.Renegade && dead.Count > 0)
                {
                    var lair = new System.Random(LevelRandom.Mix(l.Seed, Salt.DeadRenegades, i + 1));
                    room = dead[lair.Next(dead.Count)];
                    pos = PatrolPlan.SpotIn(l, room, lair, 1.2f);
                }
                l.RobotSpawns.Add(new RobotSpawn { Kind = kind, Floor = room.Floor, Position = pos, Rotation = Quaternion.Euler(0, rng.Next(360), 0) });
            }
            StorageWorkers(l, rng, s, open, storageWorkers, freshRobots.Count);
            if (robots > 0) DeadRenegades(l, s, dead); // (a house without robots: none there either)
            DockGuards(l, s);
            Prison.Plan(l); // where the guards take whoever they knock out

            // Doorways between rooms: pressure plates lie in some of them, lasers guard others.
            var doors = new List<LaserSpot>();
            var calmDoors = new List<Vector3>();
            var greenTraps = new System.Random(LevelRandom.Mix(l.Seed, Salt.GreenTraps, 0));
            for (int i = 0; i < l.Doorways.Count; i++)
            {
                var d = l.Doorways[i];
                // (the paint booth's: its big door, nothing in the way; a flat's entry, a bathroom…: their doors, below)
                if (d.Kind == EdgeType.Door && !d.Exterior && i != l.BoothDoorway && !DoorRules.Always(l, d))
                {
                    doors.Add(new LaserSpot { Position = d.Position, Rotation = d.Rotation, Width = ClearWidth(DoorWidth) });
                    var side = DangerZones.Of(l, d);
                    if (DangerZones.Untouched(side) || (side == DangerZone.Green && greenTraps.NextDouble() >= s.Danger.GreenTraps)) calmDoors.Add(d.Position);
                }
            }
            // a doorway between green rooms: no laser, no plate (a door it may still have)
            bool Calm(Vector3 p)
            {
                foreach (var c in calmDoors) if ((c - p).sqrMagnitude < 0.01f) return true;
                return false;
            }
            // a room for a device or a camera: a green one only now and then
            bool CalmRoom(PlanRoom r) => DangerZones.Untouched(l.ZoneOf(r.Id)) || (l.ZoneOf(r.Id) == DangerZone.Green && greenTraps.NextDouble() >= s.Danger.GreenTraps);
            // the valuable rooms are guarded by traps first (their doorways get no sliding door)
            if (!b.EveryRoomType) Wards.Place(l, doors, s.Wards, s.MovingLasersFromHouse); // (the rooms test: workers only)

            // Fixed security devices: pressure plates in doorways, motion sensors on walls, lidar poles.
            int devices = s.DevicesFor(l.FloorArea, level, l.Players);
            var hatch = l.HatchPosition;
            for (int i = 0; i < devices; i++)
            {
                var kind = RobotRoster.PickDevice(level, rng, s.Roster);
                if (i < freshDevices.Count) kind = freshDevices[i];
                // A pressure plate lies across a doorway: whoever goes through jumps over it, hacks it, or trips it.
                if (kind == RobotKind.PressurePlate && TakeDoorway(doors, rng, hatch, out var doorway, Calm))
                {
                    l.RobotSpawns.Add(new RobotSpawn { Kind = kind, Floor = LevelLayout.FloorOf(doorway.Position.y), Position = doorway.Position, Rotation = doorway.Rotation });
                    continue;
                }
                PlanRoom room = null;
                Vector3 pos = default;
                Quaternion rot = Quaternion.identity;
                for (int tries = 0; tries < 20; tries++)
                {
                    room = Weighted(candidates, rng);
                    switch (kind)
                    {
                        case RobotKind.MotionSensor:
                        {
                            var (c, inward) = PatrolPlan.CornerOf(l, room, rng, LevelMetrics.SensorCornerInset); // flush in the corner
                            pos = c + Vector3.up * 2.2f;
                            rot = Quaternion.LookRotation(inward);
                            break;
                        }
                        case RobotKind.PressurePlate:
                            pos = PatrolPlan.SpotIn(l, room, rng, 3f);
                            rot = Quaternion.identity;
                            break;
                        default:
                            pos = PatrolPlan.SpotIn(l, room, rng, 0.5f);
                            rot = Quaternion.identity;
                            break;
                    }
                    if ((room.Floor != 0 || Vector3.Distance(pos, hatch) >= MinDeviceDistanceToHatch) && (tries >= 12 ? !DangerZones.Untouched(l.ZoneOf(room.Id)) || tries >= 19 : !CalmRoom(room))) break;
                }
                l.RobotSpawns.Add(new RobotSpawn { Kind = kind, Floor = room.Floor, Position = pos, Rotation = rot });
                // a relay lures into a room with traps: two plates on its floor, between the ways in and the relay
                if (kind == RobotKind.Relay)
                    for (int k = 0; k < 2; k++)
                        l.RobotSpawns.Add(new RobotSpawn { Kind = RobotKind.PressurePlate, Floor = room.Floor, Position = PatrolPlan.SpotIn(l, room, rng, 2f), Rotation = Quaternion.identity });
            }

            int cameras = s.CamerasFor(l.FloorArea, level, l.Players);
            var used = new HashSet<int>();
            for (int i = 0; i < cameras && used.Count < candidates.Count; i++)
            {
                var room = candidates[rng.Next(candidates.Count)];
                if (!used.Add(room.Id)) { i--; continue; }
                if (CalmRoom(room)) { i--; continue; } // (the room is used up: the loop still ends)
                var (c, inward) = PatrolPlan.CornerOf(l, room, rng, 0.45f);
                if (room.Floor == 0 && Vector3.Distance(c, l.HatchPosition) < HatchPlacer.HatchUnwatched) continue; // not over the team's heads
                var pos = c + Vector3.up * (WallHeight - 0.3f);
                l.CameraSpots.Add(new Pose(pos, Quaternion.LookRotation(inward)));
            }

            int lasers = s.LasersFor(l.FloorArea, level, l.Players);
            var quiet = new List<LaserSpot>(); // green doorways passed over by the lasers: they may still get a door
            while (l.LaserSpots.Count < lasers && doors.Count > 0)
            {
                int idx = rng.Next(doors.Count);
                var spot = doors[idx];
                doors.RemoveAt(idx);
                if ((spot.Position - l.HatchPosition).magnitude < HatchPlacer.HatchClear) continue; // keep the lobby doorways free
                if (Calm(spot.Position)) { quiet.Add(spot); continue; }
                spot.Kind = (LaserPattern)rng.Next(level >= s.MovingLasersFromHouse ? 3 : 2);
                l.LaserSpots.Add(spot);
            }
            // Doors in some of the remaining doorways (never together with a laser), more of them in flats and the hospital;
            // a flat's entry, a bathroom, a toilet, a bedroom and the plant room always have theirs.
            doors.AddRange(quiet);
            foreach (var d in doors)
                if (rng.NextDouble() < DoorRules.Chance(l, DoorRules.DoorwayAt(l, d.Position), b.AutoDoorChance)) l.AutoDoors.Add(new Pose(d.Position, d.Rotation));
            OwnDoors(l);

            // Some of them are locked (own stream: the rest of the house does not shift). Never next to the lobby.
            if (level < b.LockedDoorsFromHouse) return;
            var locks = new System.Random(LevelRandom.Mix(l.Seed, Salt.Locks, 0));
            for (int i = 0; i < l.AutoDoors.Count; i++)
            {
                bool lobby = (l.AutoDoors[i].position - l.HatchPosition).magnitude < HatchPlacer.HatchClear;
                if (locks.NextDouble() < b.LockedDoorChance && !lobby && i != l.BoothDoor) l.LockedDoors.Add(i);
            }
        }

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
                if (e.MinLevel <= l.LevelIndex && e.Weight > 0f && RobotRoster.FactionOf(e.Kind) == Faction.Renegade
                    && RobotRoster.HouseScale(e.Kind, l.Kind, s.Roster.ByHouse) > 0f) kinds.Add(e);
            if (kinds.Count == 0) return;
            var seen = new HashSet<int>();
            foreach (var room in dead)
            {
                if (!seen.Add(room.Id)) continue;
                // the part this room belongs to: the dead rooms joined to it
                var part = new List<PlanRoom> { room };
                for (int k = 0; k < part.Count; k++)
                    foreach (var o in dead)
                        if (!seen.Contains(o.Id) && Joined(l, part[k].Id, o.Id)) { seen.Add(o.Id); part.Add(o); }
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

        /// <summary>A random doorway for a pressure plate (not next to the hatch); it is removed from the list. False if none.</summary>
        internal static bool TakeDoorway(List<LaserSpot> doors, System.Random rng, Vector3 hatch, out LaserSpot spot, System.Func<Vector3, bool> calm = null)
        {
            spot = default;
            var free = new List<int>();
            for (int i = 0; i < doors.Count; i++)
            {
                var p = doors[i].Position;
                if (calm != null && calm(p)) continue;
                if (LevelLayout.FloorOf(p.y) == 0 && Vector3.Distance(p, hatch) < MinDeviceDistanceToHatch) continue;
                free.Add(i);
            }
            if (free.Count == 0) return false;
            int k = free[rng.Next(free.Count)];
            spot = doors[k];
            doors.RemoveAt(k);
            return true;
        }

        /// <summary>
        /// The doors every house has, guarded or not: a flat's entry, a bathroom, a toilet, a bedroom, the plant room
        /// (<see cref="DoorRules.Always"/>), and the paint booth's sliding door (wide enough for a car, never locked).
        /// </summary>
        internal static void OwnDoors(LevelLayout l)
        {
            foreach (var d in l.Doorways)
                if (DoorRules.Always(l, d)) l.AutoDoors.Add(new Pose(d.Position, d.Rotation));
            if (l.BoothDoorway < 0) return;
            var bd = l.Doorways[l.BoothDoorway];
            l.BoothDoor = l.AutoDoors.Count;
            l.AutoDoors.Add(new Pose(bd.Position, bd.Rotation));
        }
    }
}
