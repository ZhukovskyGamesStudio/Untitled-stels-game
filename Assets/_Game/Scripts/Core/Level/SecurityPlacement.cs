using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.SecurityPlanner;

namespace Stealth.Level
{
    /// <summary>
    /// One house's security (<see cref="SecurityPlanner.Place"/>), in the order the rolls are drawn: the robots by the roster
    /// and the danger zones, the doorways that can take a plate or a laser, the fixed devices, the cameras, the lasers, the
    /// sliding doors and which of them are locked.
    /// </summary>
    internal sealed class SecurityPlacement
    {
        readonly LevelLayout m_L;
        readonly System.Random m_Rng;
        readonly BuildingSettings m_B;
        readonly SecuritySettings m_S;
        readonly int m_Level;
        /// <summary>Rooms for guards and devices: not the lobby nor right next to it.</summary>
        readonly List<PlanRoom> m_Candidates = new();
        /// <summary>Rooms a robot may start in: not the vault nor the hidden room, not a dead one while there are others.</summary>
        readonly List<PlanRoom> m_Open;
        /// <summary>The dead rooms: the renegades' lairs.</summary>
        readonly List<PlanRoom> m_Dead;
        /// <summary>Interior doorways: a plate, a laser or a door may go there.</summary>
        readonly List<LaserSpot> m_Doors = new();
        /// <summary>Doorways between calm rooms: no laser, no plate.</summary>
        readonly List<Vector3> m_CalmDoors = new();
        /// <summary>Doorways into a dead room: no plate (lying in the doorway it is half in that room).</summary>
        readonly List<Vector3> m_DeadDoors = new();
        /// <summary>Whether a green doorway or room gets a trap after all (own stream).</summary>
        readonly System.Random m_GreenTraps;

        internal SecurityPlacement(LevelLayout l, System.Random rng, BuildingSettings b, SecuritySettings s)
        {
            m_L = l;
            m_Rng = rng;
            m_B = b;
            m_S = s;
            m_Level = l.LevelIndex;
            foreach (var r in l.Rooms)
                if (r.Id != l.LobbyRoom && r.Id != l.SealedRoom && (r.Floor > 0 || (r.Depth >= 2 && Vector3.Distance(r.Center, l.HatchPosition) > MinDeviceDistanceToHatch + 1f)))
                    m_Candidates.Add(r);
            if (m_Candidates.Count == 0) foreach (var r in l.Rooms) if (r.Id != l.LobbyRoom) m_Candidates.Add(r);
            // robots are not shut in the vault or in the hidden room (they cannot get out of either)
            m_Open = m_Candidates.FindAll(r => r.Id != l.VaultRoom && r.Id != l.HiddenRoom && r.Id != l.SealedRoom);
            if (m_Open.Count == 0) m_Open = m_Candidates;
            // the dead rooms are not worth the servants' while: the renegades live there instead
            m_Dead = l.Plan.Rooms.FindAll(r => l.ZoneOf(r.Id) == DangerZone.Dead && r.Id != l.SealedRoom); // (boarded up: no lair in it)
            var alive = m_Open.FindAll(r => l.ZoneOf(r.Id) != DangerZone.Dead);
            if (alive.Count > 0) m_Open = alive;
            m_GreenTraps = new System.Random(LevelRandom.Mix(l.Seed, Salt.GreenTraps, 0));
        }

        /// <summary>The zones that get robots of their own, in the order their robots are placed (the green staff last: the storage workers come out of them).</summary>
        static readonly DangerZone[] Zones = { DangerZone.Red, DangerZone.Yellow, DangerZone.Green };

        internal void Run(int storageWorkers)
        {
            var freshDevices = RobotRoster.Newcomers(m_S.Roster.Devices, m_Level);
            Robots(storageWorkers);
            Doorways();
            // the valuable rooms are guarded by traps first (their doorways get no sliding door)
            if (!m_B.EveryRoomType) Wards.Place(m_L, m_Doors, m_S.Wards, m_S.MovingLasersFromHouse); // (the rooms test: workers only)
            Devices(freshDevices);
            Cameras();
            var quiet = Lasers();
            SlidingDoors(quiet);
            Locks();
        }

        /// <summary>
        /// The robots: each zone gets its own count by its floor area (<see cref="SecuritySettings.RobotsIn"/>: the green rooms'
        /// staff, the yellow and red ones by the house's number and the team), a robot in a room of its zone (bigger and deeper
        /// rooms more likely); the house that introduces a kind shows it; the storage workers, the dead parts' renegades, the
        /// guards on their docks, the prison.
        /// </summary>
        void Robots(int storageWorkers)
        {
            var l = m_L;
            var s = m_S;
            var rng = m_Rng;
            var open = m_Open;
            int level = m_Level;
            var table = s.Roster.Robots;
            var freshRobots = RobotRoster.Newcomers(table, level);
            var bays = new HashSet<int>(); // the rooms the nurses took as their bays
            // how many each zone wants, by its own floor (the open rooms: not the vault, the hidden room or the dead part)
            var want = new int[Zones.Length];
            for (int z = 0; z < Zones.Length; z++)
            {
                float area = 0f;
                foreach (var r in open) if (l.ZoneOf(r.Id) == Zones[z]) area += r.Area;
                want[z] = s.RobotsIn(Zones[z], area, level, l.Players);
            }
            int robots = 0;
            foreach (int n in want) robots += n;
            // the house that introduces a kind shows it (in its zone's count; a house of more new kinds than robots still shows each)
            var slots = new List<(DangerZone zone, bool fresh)>();
            var freshKinds = new List<RobotKind>();
            foreach (var k in robots > 0 ? freshRobots : new List<RobotKind>())
            {
                if (RobotRoster.HouseScale(k, l.Kind, s.Roster.ByHouse) <= 0f) continue;
                var z = RobotRoster.ZoneOf(k);
                slots.Add((z, true));
                freshKinds.Add(k);
                want[System.Array.IndexOf(Zones, z)]--;
            }
            for (int z = 0; z < Zones.Length; z++)
                for (int n = 0; n < want[z]; n++) slots.Add((Zones[z], false));
            for (int i = 0; i < slots.Count; i++)
            {
                var (own, fresh) = slots[i];
                // a robot of a zone in a room of that zone; none: a more dangerous one; none: any open room
                var rooms = fresh ? new List<PlanRoom>() : open.FindAll(c => l.ZoneOf(c.Id) == own);
                if (rooms.Count == 0) rooms = open.FindAll(c => DangerZones.Rank(l.ZoneOf(c.Id)) >= DangerZones.Rank(own));
                if (rooms.Count == 0) rooms = open;
                var room = Weighted(rooms, rng, l, s.DeepRoomWeight);
                var pos = PatrolPlan.SpotIn(l, room, rng, 1.2f);
                if (room.Floor == 0 && Vector3.Distance(pos, l.HatchPosition) < MinDeviceDistanceToHatch) pos = room.Center;
                // who works in a room is a matter of its zone: staff in the green ones, guards from the yellow, the worst in the red
                var zone = l.ZoneOf(room.Id);
                RobotKind Pick() => RobotRoster.PickRobot(table, level, rng, zone, l.Kind, s.Roster, s.Danger.OwnZoneWeight);
                bool Theirs(PlanRoom r) => l.IsChargingRoom(r.Id) || r.Type == RoomType.Prison;
                var kind = fresh ? freshKinds[i] : Pick();
                // workers haul loot to the storage room: no storage room, no workers
                for (int k = 0; k < 6 && kind == RobotKind.Worker && l.StorageRoom < 0; k++) kind = Pick();
                if (kind == RobotKind.Worker && l.StorageRoom < 0) kind = zone == DangerZone.Green ? RobotKind.Listener : RobotKind.Guard;
                // the spider webs its room shut: not the guards' charging room (it took it over, docks and all — play of P47,
                // 2026-12-05) nor their prison; the new roll only in that case, so other houses keep their robots
                if (kind == RobotKind.Spider && Theirs(room))
                {
                    var others = rooms.FindAll(c => !Theirs(c));
                    if (others.Count == 0) others = open.FindAll(c => !Theirs(c));
                    if (others.Count > 0)
                    {
                        room = Weighted(others, rng, l, s.DeepRoomWeight);
                        pos = PatrolPlan.SpotIn(l, room, rng, 1.2f);
                        if (room.Floor == 0 && Vector3.Distance(pos, l.HatchPosition) < MinDeviceDistanceToHatch) pos = room.Center;
                    }
                }
                // a renegade makes its lair in a dead room, where no servant comes (own stream: the rest keeps its rolls)
                if (RobotRoster.FactionOf(kind) == Faction.Renegade && !RobotRoster.KeepsBay(kind) && m_Dead.Count > 0)
                {
                    var lair = new System.Random(LevelRandom.Mix(l.Seed, Salt.DeadRenegades, i + 1));
                    room = m_Dead[lair.Next(m_Dead.Count)];
                    pos = PatrolPlan.SpotIn(l, room, lair, 1.2f);
                }
                // a nurse keeps a medical bay: a room with a hospital bed, each her own while there are enough (own stream)
                if (RobotRoster.KeepsBay(kind))
                {
                    var pick = new System.Random(LevelRandom.Mix(l.Seed, Salt.NurseBays, i + 1));
                    if (SecurityPlanner.BayFor(l, open, bays, pick, -1) is PlanRoom bay)
                    {
                        bays.Add(bay.Id);
                        room = bay;
                        pos = PatrolPlan.SpotIn(l, room, pick, 1.2f);
                        if (room.Floor == 0 && Vector3.Distance(pos, l.HatchPosition) < MinDeviceDistanceToHatch) pos = room.Center;
                    }
                }
                l.RobotSpawns.Add(new RobotSpawn { Kind = kind, Floor = room.Floor, Position = pos, Rotation = Quaternion.Euler(0, rng.Next(360), 0) });
            }
            StorageWorkers(l, rng, s, open, storageWorkers, freshKinds.Count);
            if (robots > 0) DeadRenegades(l, s, m_Dead); // (a house without robots: none there either)
            DockGuards(l, s);
            Prison.Plan(l); // where the guards take whoever they knock out
        }

        /// <summary>Doorways between rooms: pressure plates lie in some of them, lasers guard others.</summary>
        void Doorways()
        {
            var l = m_L;
            for (int i = 0; i < l.Doorways.Count; i++)
            {
                var d = l.Doorways[i];
                // (the paint booth's: its big door, nothing in the way; a flat's entry, a bathroom…: their doors, below)
                if (d.Kind == EdgeType.Door && !d.Exterior && i != l.BoothDoorway && !DoorRules.Always(l, d))
                {
                    m_Doors.Add(new LaserSpot { Position = d.Position, Rotation = d.Rotation, Width = ClearWidth(DoorWidth) });
                    var side = DangerZones.Of(l, d);
                    if (DangerZones.Untouched(side) || (side == DangerZone.Green && m_GreenTraps.NextDouble() >= m_S.Danger.GreenTraps)) m_CalmDoors.Add(d.Position);
                    if (DangerZones.Untouched(l.ZoneOf(d.RoomA)) || d.RoomB >= 0 && DangerZones.Untouched(l.ZoneOf(d.RoomB))) m_DeadDoors.Add(d.Position);
                }
            }
        }

        /// <summary>A doorway between green rooms: no laser, no plate (a door it may still have).</summary>
        bool Calm(Vector3 p)
        {
            foreach (var c in m_CalmDoors) if ((c - p).sqrMagnitude < 0.01f) return true;
            return false;
        }

        /// <summary>No plate here: a calm doorway, or one into a dead room.</summary>
        bool NoPlate(Vector3 p)
        {
            foreach (var c in m_DeadDoors) if ((c - p).sqrMagnitude < 0.01f) return true;
            return Calm(p);
        }

        /// <summary>A room for a device or a camera: a green one only now and then.</summary>
        bool CalmRoom(PlanRoom r) => DangerZones.Untouched(m_L.ZoneOf(r.Id)) || (m_L.ZoneOf(r.Id) == DangerZone.Green && m_GreenTraps.NextDouble() >= m_S.Danger.GreenTraps);

        /// <summary>Fixed security devices: pressure plates in doorways, motion sensors on walls, lidar poles.</summary>
        void Devices(List<RobotKind> freshDevices)
        {
            var l = m_L;
            var rng = m_Rng;
            int devices = m_S.DevicesFor(l.FloorArea, m_Level, l.Players);
            var hatch = l.HatchPosition;
            for (int i = 0; i < devices; i++)
            {
                var kind = RobotRoster.PickDevice(m_Level, rng, m_S.Roster);
                if (i < freshDevices.Count) kind = freshDevices[i];
                // A pressure plate lies across a doorway: whoever goes through jumps over it, hacks it, or trips it.
                if (kind == RobotKind.PressurePlate && TakeDoorway(m_Doors, rng, hatch, out var doorway, NoPlate))
                {
                    l.RobotSpawns.Add(new RobotSpawn { Kind = kind, Floor = LevelLayout.FloorOf(doorway.Position.y), Position = doorway.Position, Rotation = doorway.Rotation });
                    continue;
                }
                PlanRoom room = null;
                Vector3 pos = default;
                Quaternion rot = Quaternion.identity;
                bool placed = kind != RobotKind.MotionSensor;
                for (int tries = 0; tries < 20; tries++)
                {
                    room = Weighted(m_Candidates, rng);
                    switch (kind)
                    {
                        case RobotKind.MotionSensor:
                            // in the middle of the ceiling, clear of the lamps; a room that has one already, or no clear spot: another room
                            if (MotionSensorSpot.HasOne(l, room) || MotionSensorSpot.In(l, room) is not Vector3 ceiling) continue;
                            pos = ceiling;
                            rot = Quaternion.identity;
                            placed = true;
                            break;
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
                if (!placed) continue; // a motion sensor found no room to hang in: none
                l.RobotSpawns.Add(new RobotSpawn { Kind = kind, Floor = room.Floor, Position = pos, Rotation = rot });
                // a relay lures into a room with traps: two plates on its floor, between the ways in and the relay
                if (kind == RobotKind.Relay)
                    for (int k = 0; k < 2; k++)
                        l.RobotSpawns.Add(new RobotSpawn { Kind = RobotKind.PressurePlate, Floor = room.Floor, Position = PatrolPlan.SpotIn(l, room, rng, 2f), Rotation = Quaternion.identity });
            }
        }

        /// <summary>Cameras high in a corner of the guarded rooms, not over the team's heads at the hatch.</summary>
        void Cameras()
        {
            var l = m_L;
            var rng = m_Rng;
            int cameras = m_S.CamerasFor(l.FloorArea, m_Level, l.Players);
            var used = new HashSet<int>();
            for (int i = 0; i < cameras && used.Count < m_Candidates.Count; i++)
            {
                var room = m_Candidates[rng.Next(m_Candidates.Count)];
                if (!used.Add(room.Id)) { i--; continue; }
                if (CalmRoom(room)) { i--; continue; } // (the room is used up: the loop still ends)
                var (c, inward) = PatrolPlan.CornerOf(l, room, rng, 0.45f);
                if (room.Floor == 0 && Vector3.Distance(c, l.HatchPosition) < HatchPlacer.HatchUnwatched) continue; // not over the team's heads
                if (l.Plan.RoomAt(c + Vector3.up * 0.3f) != room) continue; // (a corner of a room of two rectangles in the next room)
                var pos = c + Vector3.up * (WallHeight - 0.3f);
                l.CameraSpots.Add(new Pose(pos, Quaternion.LookRotation(inward)));
            }
        }

        /// <summary>Lasers across doorways away from the lobby; the calm doorways passed over (they may still get a door).</summary>
        List<LaserSpot> Lasers()
        {
            var l = m_L;
            var rng = m_Rng;
            int lasers = m_S.LasersFor(l.FloorArea, m_Level, l.Players);
            var quiet = new List<LaserSpot>(); // green doorways passed over by the lasers: they may still get a door
            while (l.LaserSpots.Count < lasers && m_Doors.Count > 0)
            {
                int idx = rng.Next(m_Doors.Count);
                var spot = m_Doors[idx];
                m_Doors.RemoveAt(idx);
                if ((spot.Position - l.HatchPosition).magnitude < HatchPlacer.HatchClear) continue; // keep the lobby doorways free
                if (Calm(spot.Position)) { quiet.Add(spot); continue; }
                spot.Kind = (LaserPattern)rng.Next(m_Level >= m_S.MovingLasersFromHouse ? 3 : 2);
                l.LaserSpots.Add(spot);
            }
            return quiet;
        }

        /// <summary>
        /// Doors in some of the remaining doorways (never together with a laser), more of them in flats and the hospital; a
        /// flat's entry, a bathroom, a toilet, a bedroom, the plant room and the prison always have theirs.
        /// </summary>
        void SlidingDoors(List<LaserSpot> quiet)
        {
            var l = m_L;
            m_Doors.AddRange(quiet);
            foreach (var d in m_Doors)
                if (m_Rng.NextDouble() < DoorRules.Chance(l, DoorRules.DoorwayAt(l, d.Position), m_B.AutoDoorChance)) l.AutoDoors.Add(new Pose(d.Position, d.Rotation));
            OwnDoors(l);
        }

        /// <summary>Some of the doors are locked (own stream: the rest of the house does not shift). Never next to the lobby, of a lift's landing or the prison's (a teammate walks in for the prisoner).</summary>
        void Locks()
        {
            var l = m_L;
            if (m_Level < m_B.LockedDoorsFromHouse) return;
            var locks = new System.Random(LevelRandom.Mix(l.Seed, Salt.Locks, 0));
            for (int i = 0; i < l.AutoDoors.Count; i++)
            {
                bool lobby = (l.AutoDoors[i].position - l.HatchPosition).magnitude < HatchPlacer.HatchClear;
                if (locks.NextDouble() >= m_B.LockedDoorChance || lobby || i == l.BoothDoor) continue;
                var at = DoorRules.DoorwayAt(l, l.AutoDoors[i].position);
                if (l.IsLiftLobby(at.RoomA) || l.IsLiftLobby(at.RoomB)) continue;
                if (l.Plan.Rooms[at.RoomA].Type == RoomType.Prison || l.Plan.Rooms[at.RoomB].Type == RoomType.Prison) continue;
                l.LockedDoors.Add(i);
            }
        }
    }
}
