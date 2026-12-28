using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Tuning of the traps on the house's valuable rooms (new enemy mode).</summary>
    [System.Serializable]
    public class WardSettings
    {
        [Tooltip("Valuable rooms guarded by traps in the first house (the vault and the hostage's room always are).")]
        public int Rooms = 2;
        [Tooltip("More guarded rooms per house.")]
        [SerializeField] internal float RoomsPerHouse = 0.5f;
        [SerializeField] internal int MaxRooms = 6;
        [Tooltip("Chance of a laser across a guarded room's door of its own.")]
        [Range(0f, 1f)] [SerializeField] internal float LaserChance = 0.5f;
        [Tooltip("Chance of a camera watching the loot (else a motion sensor in a corner).")]
        [Range(0f, 1f)] [SerializeField] internal float CameraChance = 0.4f;
        [Tooltip("Rooms a house whose floor is laid with sensors that go on and off by a beat: crossed over the furniture (LiveFloorPlan). None fits: none.")]
        [SerializeField] internal int LiveFloors = 1;
        [Tooltip("The farthest a player is asked to dash between two pieces of furniture while such a floor rests, metres (walked in the rest of SensorFloorConfig, with a second to look and climb).")]
        [SerializeField] internal float LiveFloorDash = 5f;
    }

    /// <summary>
    /// Traps on the valuable rooms (pure, own stream; the new enemy mode — the guards sleep in their charging room, so
    /// what is worth stealing is guarded by devices instead): the rooms are ranked by what lies in them — the vault, the
    /// hostage's cage, the hidden room first, then by the loot's value bonus (<see cref="RoomRules"/>), depth and the
    /// number of things to take — and the top ones get a ward: a laser across the way in, and a camera or a motion sensor
    /// watching the room. The best of them that can be crossed over its furniture gets a live floor instead of a watcher.
    /// </summary>
    public static class Wards
    {
        /// <summary>Nothing hostile closer than this to the entry hatch on the ground floor, metres (like every device).</summary>
        public const float NearHatch = 12.5f, CameraNearHatch = 8.5f;

        /// <summary>A room's worth to a thief (pure): what decides which rooms are guarded.</summary>
        public static float Worth(LevelLayout l, PlanRoom r, int cageRoom)
        {
            if (r.Id == l.VaultRoom) return 1000f;
            if (r.Id == cageRoom) return 900f;
            if (r.Id == l.HiddenRoom) return 800f;
            int items = 0;
            foreach (var p in l.ItemSpots)
                if (l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Id == r.Id) items++;
            if (items == 0) return 0f;
            return RoomRules.For(r.Type, l.RoomRules).LootBonus + 10f * l.DepthShare(r.Id) + Mathf.Min(items, 6) * 2f;
        }

        /// <summary>The rooms worth guarding, best first (no corridors, halls, the lobby, storage or charging room).</summary>
        public static List<PlanRoom> Ranked(LevelLayout l)
        {
            int cageRoom = -1;
            foreach (var p in l.Props)
                if (p.Kind == PropKind.Cage) { cageRoom = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id ?? -1; break; }
            var list = new List<(PlanRoom room, float worth)>();
            foreach (var r in l.Plan.Rooms)
            {
                if (r.Id == l.LobbyRoom || r.Id == l.StorageRoom || l.IsChargingRoom(r.Id)) continue;
                if (RoomTraits.Circulation(r.Type)) continue;
                float w = Worth(l, r, cageRoom);
                if (w > 0f) list.Add((r, w));
            }
            list.Sort((a, b) => b.worth.CompareTo(a.worth) != 0 ? b.worth.CompareTo(a.worth) : a.room.Id.CompareTo(b.room.Id));
            var result = new List<PlanRoom>();
            foreach (var (room, _) in list) result.Add(room);
            return result;
        }

        /// <summary>How many rooms get a ward in this house.</summary>
        public static int Count(WardSettings s, int house) => Mathf.Min(s.MaxRooms, s.Rooms + Mathf.FloorToInt(house * s.RoomsPerHouse));

        /// <summary>
        /// Places the wards: lasers (taken out of <paramref name="doors"/>, indices in <see cref="LevelLayout.Doorways"/>, so no sliding door goes there), live floors
        /// (<see cref="LevelLayout.LiveFloors"/>) and motion sensors (<see cref="LevelLayout.RobotSpawns"/>), cameras (<see cref="LevelLayout.CameraSpots"/>).
        /// Returns the guarded rooms.
        /// </summary>
        public static List<int> Place(LevelLayout l, List<int> doors, WardSettings s, int movingLasersFromHouse)
        {
            s ??= new WardSettings();
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.Wards, 0));
            var guarded = new List<int>();
            var ranked = Ranked(l);
            int want = Count(s, l.LevelIndex);
            foreach (var room in ranked)
            {
                if (l.LiveFloors.Count >= s.LiveFloors) break;
                if (Spared(l, room) || !LiveFloorPlan.Fits(l, room, s.LiveFloorDash)) continue;
                var box = LiveFloorPlan.Box(l, room, s.LiveFloorDash).Value;
                l.LiveFloors.Add(room.Id);
                l.RobotSpawns.Add(new RobotSpawn { Kind = RobotKind.LiveFloor, Floor = room.Floor, Position = box.position, Rotation = box.rotation });
            }
            foreach (var room in ranked)
            {
                // a dead room is the renegades' (DangerZones.Untouched): no trap, device or camera of the house's, whatever lies there
                if (DangerZones.Untouched(l.ZoneOf(room.Id))) continue;
                bool live = l.LiveFloors.Contains(room.Id);
                bool must = Must(l, room) || live;
                if (guarded.Count >= want && !must) continue;
                if (!must && Spared(l, room)) continue;
                guarded.Add(room.Id);
                bool any = live;
                float y = LevelLayout.FloorY(room.Floor);

                // a watcher over the loot: a camera high in a corner or a motion sensor in the middle of the ceiling
                var (corner, look) = Corner(l, room, rng);
                float fromHatch = room.Floor == 0 ? Vector3.Distance(corner, l.HatchPosition) : float.MaxValue;
                bool near = fromHatch <= CameraNearHatch;
                if (near || live) { } // (the team's way in: no watcher there; a live floor is watch enough: over it one has to stand up and jump)
                // (a camera may hang closer than a sensor; never from a corner in the next room — a room of two rectangles)
                else if ((fromHatch <= NearHatch || rng.NextDouble() < s.CameraChance) && l.Plan.SpaceAt(room.Floor, new Vector2(corner.x, corner.z)) == room.Id) // (the corner's y is 0 on every floor)
                {
                    l.CameraSpots.Add(new Pose(corner + Vector3.up * (y + LevelMetrics.WallHeight - 0.3f), Quaternion.LookRotation(look)));
                    any = true;
                }
                else if (MotionSensorSpot.In(l, room) is Vector3 ceiling) // a motion sensor in the middle of the ceiling, clear of the lamps
                {
                    l.RobotSpawns.Add(new RobotSpawn { Kind = RobotKind.MotionSensor, Floor = room.Floor, Position = ceiling, Rotation = Quaternion.identity });
                    any = true;
                }

                // the way in: a laser across the doorway (always, where nothing watches the room)
                int doorIndex = doors.FindIndex(d => l.Doorways[d].RoomA == room.Id || l.Doorways[d].RoomB == room.Id);
                if (doorIndex >= 0 && room.Id != l.VaultRoom && (rng.NextDouble() < s.LaserChance || !any)) // (the vault's round door: no laser in it)
                {
                    l.LaserSpots.Add(new LaserSpot { Doorway = doors[doorIndex], Kind = (LaserPattern)rng.Next(l.LevelIndex >= movingLasersFromHouse ? 3 : 2) });
                    doors.RemoveAt(doorIndex);
                    any = true;
                }
                if (!any) guarded.Remove(room.Id); // all of it would have stood by the hatch: not guarded after all
            }
            l.WardedRooms.AddRange(guarded);
            return guarded;
        }

        /// <summary>A room guarded whatever the count and the zone: the vault, the hostage's, the hidden one.</summary>
        static bool Must(LevelLayout l, PlanRoom room) => room.Id == l.VaultRoom || Worth(l, room, -1) >= 800f || l.HoldsCage(room.Id);

        /// <summary>No trap here: a dead room (the renegades'), a green one, or one by the team's way in, where nothing hostile starts.</summary>
        static bool Spared(LevelLayout l, PlanRoom room) =>
            DangerZones.Untouched(l.ZoneOf(room.Id)) || DangerZones.Rank(l.ZoneOf(room.Id)) == 0 ||
            (room.Floor == 0 && Vector3.Distance(room.Center, l.HatchPosition) < NearHatch);

        /// <summary>A corner of the room (0.45 m in from both walls, inside the room itself, flat) and the direction to its middle.</summary>
        static (Vector3 corner, Vector3 look) Corner(LevelLayout l, PlanRoom room, System.Random rng)
        {
            var b = room.Bounds;
            int first = rng.Next(4);
            Vector3? best = null;
            float bestFar = -1f;
            for (int k = 0; k < 4; k++)
            {
                int c4 = (first + k) % 4;
                var c = new Vector3((c4 & 1) == 0 ? b.xMin + 0.45f : b.xMax - 0.45f, 0f, (c4 & 2) == 0 ? b.yMin + 0.45f : b.yMax - 0.45f);
                if (l.Plan.SpaceAt(room.Floor, new Vector2(c.x, c.z)) != room.Id) continue; // an L-shaped room: not this corner
                // upstairs any corner (the first found, by chance); on the ground floor the one farthest from the hatch
                float far = room.Floor == 0 ? Vector3.Distance(c, new Vector3(l.HatchPosition.x, 0f, l.HatchPosition.z)) : 0f;
                if (best == null || far > bestFar + 0.01f) { best = c; bestFar = far; }
                if (room.Floor != 0) break;
            }
            if (best is Vector3 at)
            {
                var look = new Vector3(room.Center.x, 0f, room.Center.z) - at;
                if (look.sqrMagnitude < 0.01f) look = Vector3.forward;
                return (at, look.normalized);
            }
            return (new Vector3(room.Center.x, 0f, room.Center.z), Vector3.forward);
        }
    }
}
