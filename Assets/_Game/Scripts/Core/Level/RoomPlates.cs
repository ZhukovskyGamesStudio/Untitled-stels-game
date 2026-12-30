using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The plate by a room's door: its number, what the room is, its department, where it hangs.</summary>
    public struct RoomPlateSpot
    {
        public int Room, Floor;
        /// <summary>The storey's number (the ground floor is 1) and two digits: 214.</summary>
        public int Number;
        /// <summary>The room's name (<see cref="RoomTitles"/>).</summary>
        public string Title;
        public HospitalUnit Unit;
        /// <summary>The plate's middle on the wall's face, and the way it looks: onto the corridor.</summary>
        public Vector3 Position, Facing;
        /// <summary>Over the doorway: no wall beside it takes the plate.</summary>
        public bool Over;
        /// <summary>The door is on the side of the plate's own +X.</summary>
        public bool DoorAtX;
        /// <summary>Whose room it is: a number in <see cref="HospitalNames"/>' list (0: nobody's), whether they are a doctor, and whether the name is a paper card in a holder.</summary>
        public int Person;
        public bool Doctor, Card;
        /// <summary>What has happened to it (<see cref="SignWear"/>), and the roll its small differences come from.</summary>
        public PlateWear Wear;
        public PlateMark Mark;
        public bool Dusty;
        public int Roll;
    }

    /// <summary>
    /// A hospital's rooms are numbered and named (user, 2026-12-29: a room's purpose cannot be told from its door): by every
    /// door off a corridor, the lobby or a waiting hall a plate, on the wall by the handle, else on the other side, else over
    /// the doorway. Numbers go along the corridors, a department's rooms one after another. Pure: from the finished layout,
    /// the same on every peer. The hidden room has none and no number is missing for it.
    /// </summary>
    public static class RoomPlates
    {
        public const float HalfWidth = 0.2f, HalfHeight = 0.13f;
        /// <summary>The plate's middle over its floor: beside a door; over one (where the storage room's sign hangs).</summary>
        public const float PlateY = 1.6f, OverY = LevelMetrics.WallHeight - 0.15f;
        /// <summary>Between the doorway and the plate: the door's trim.</summary>
        const float FromDoor = 0.2f;
        /// <summary>Between the plate and a corner of the corridor.</summary>
        const float FromCorner = 0.2f;

        static readonly RoomPlateSpot[] s_None = new RoomPlateSpot[0]; // survives Play: empty
        static readonly ConditionalWeakTable<LevelLayout, List<RoomPlateSpot>> s_Plates = new(); // survives Play: keyed by the layout itself

        /// <summary>The house's plates (made once per finished layout); none but in a hospital.</summary>
        public static IReadOnlyList<RoomPlateSpot> Of(LevelLayout l) =>
            l?.Plan == null || l.PlanKind != HouseKind.Hospital ? s_None : s_Plates.GetValue(l, Make);

        static List<RoomPlateSpot> Make(LevelLayout l)
        {
            var plan = l.Plan;
            var list = new List<RoomPlateSpot>();
            for (int i = 0; i < l.AutoDoors.Count; i++)
            {
                var d = l.DoorwayOf(i);
                if (d.Exterior || d.Floor < plan.Ground || d.Wall < 0 || d.Wall >= plan.Walls.Count) continue;
                var across = d.Rotation * Vector3.forward;
                var front = RoomBeside(l, d, across);
                var back = RoomBeside(l, d, -across);
                if (front == null || back == null || Public(front) == Public(back)) continue;
                var room = Public(front) ? back : front;
                if (room.Id == l.HiddenRoom) continue;
                var spot = Hang(l, i, d, Public(front) ? across : -across, list);
                if (spot.Over && (i == l.StorageDoor || i == l.VaultDoor)) continue; // (their own signs hang there)
                spot.Room = room.Id;
                spot.Unit = room.Unit;
                spot.Title = RoomTitles.Of(l, room);
                list.Add(spot);
            }
            Number(l, list);
            Dress(l, list);
            return list;
        }

        /// <summary>The names under the plates and what has happened to them. A name goes by its room: two doors, one doctor; a plate over a doorway has none.</summary>
        static void Dress(LevelLayout l, List<RoomPlateSpot> list)
        {
            var style = HospitalNames.StyleOf(l.Seed);
            var people = HospitalNames.OrderOf(l.Seed);
            var whose = new Dictionary<int, int>();
            int next = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var room = l.Plan.Rooms[p.Room];
                bool taken = RoomTitles.Taken(l, room);
                (p.Wear, p.Mark, p.Dusty, p.Roll) = SignWear.Of(l.Seed, i, p.Over, taken);
                if (style != NameStyle.None && !taken && (room.Type is RoomType.Infirmary or RoomType.Office) && HospitalNames.Personal(room.Post))
                {
                    if (!whose.TryGetValue(p.Room, out int person)) whose[p.Room] = person = next < people.Count ? people[next++] : 0;
                    // (one that swung down hangs where the name would be)
                    if (!p.Over && p.Wear is not (PlateWear.Hanging or PlateWear.Gone)) { p.Person = person; p.Doctor = HospitalNames.Doctor(room.Post); p.Card = style == NameStyle.Card; }
                }
                list[i] = p;
            }
        }

        /// <summary>The first and the last number of a department's rooms on a floor (they run one after another), as a sign writes them: 201–212; empty: it has none there.</summary>
        public static string RangeOf(LevelLayout l, int floor, HospitalUnit unit)
        {
            int first = int.MaxValue, last = 0;
            foreach (var p in Of(l))
            {
                if (p.Floor != floor || p.Unit != unit) continue;
                first = Mathf.Min(first, p.Number);
                last = Mathf.Max(last, p.Number);
            }
            return last == 0 ? "" : first == last ? first.ToString() : $"{first}–{last}";
        }

        /// <summary>Where people walk past the doors: no plate of its own.</summary>
        internal static bool Public(PlanRoom r) => r.Type is RoomType.Corridor or RoomType.Hall or RoomType.Lobby || r.Landmark != Landmark.None;

        static PlanRoom RoomBeside(LevelLayout l, Doorway d, Vector3 way) =>
            l.Plan.RoomAt(d.Position + way * (LevelMetrics.WallThickness / 2f + HousePlan.Res / 2f) + Vector3.up * 0.3f);

        // ---------------------------------------------------------------- where it hangs

        static RoomPlateSpot Hang(LevelLayout l, int door, Doorway d, Vector3 facing, List<RoomPlateSpot> hung)
        {
            var wall = l.Plan.Walls[d.Wall];
            var a = new Vector3(wall.A.x, 0f, wall.A.y);
            var dir = new Vector3(wall.B.x, 0f, wall.B.y) - a;
            dir /= Mathf.Max(0.001f, dir.magnitude);
            float at = Vector3.Dot(d.Position - a, dir), y = LevelLayout.FloorY(d.Floor);
            var face = facing * (LevelMetrics.WallThickness / 2f + 0.006f);
            // the handle's side first: a leaf swung into the corridor stands on the hinges' side
            float first = 1f;
            if (door < l.DoorLooks.Count)
            {
                var look = l.DoorLooks[door];
                var hinges = d.Rotation * (look.HingeRight ? Vector3.right : Vector3.left);
                if (look.Back) hinges = -hinges;
                if (Vector3.Dot(hinges, dir) > 0f) first = -1f;
            }
            foreach (float side in new[] { first, -first })
            {
                float t = at + side * (d.Width / 2f + FromDoor + HalfWidth);
                var on = a + dir * t; // (on the wall's line; a narrow room's wall is short, but the corridor's face runs on past its corner)
                if (!Backed(l, d.Floor, on - dir * (HalfWidth + FromCorner), facing) || !Backed(l, d.Floor, on + dir * (HalfWidth + FromCorner), facing)) continue;
                var mid = on + Vector3.up * (y + PlateY) + face;
                if (Taken(l, d.Floor, on, dir) || Beside(hung, mid, facing) || Covered(l, d.Floor, mid, facing, dir)) continue;
                return new RoomPlateSpot { Floor = d.Floor, Position = mid, Facing = facing, DoorAtX = side * Vector3.Dot(dir, Vector3.Cross(Vector3.up, facing)) < 0f };
            }
            return new RoomPlateSpot { Floor = d.Floor, Position = new Vector3(d.Position.x, y + OverY, d.Position.z) + face, Facing = facing, Over = true };
        }

        /// <summary>At this spot of the wall's line there is a wall with people walking before it: public ground before it, a room's behind.</summary>
        static bool Backed(LevelLayout l, int floor, Vector3 on, Vector3 facing)
        {
            var up = Vector3.up * (LevelLayout.FloorY(floor) + 0.3f);
            var way = facing * (LevelMetrics.WallThickness / 2f + HousePlan.Res / 2f);
            var (before, behind) = (l.Plan.RoomAt(on + way + up), l.Plan.RoomAt(on - way + up));
            return before != null && Public(before) && (behind == null || !Public(behind));
        }

        /// <summary>An opening of this wall, or of the next one along the same line, is there.</summary>
        static bool Taken(LevelLayout l, int floor, Vector3 on, Vector3 dir)
        {
            foreach (var o in l.Doorways)
            {
                if (o.Floor != floor) continue;
                var to = o.Position - on;
                to.y = 0f;
                float along = Vector3.Dot(to, dir);
                if ((to - dir * along).magnitude < 0.2f && Mathf.Abs(along) < o.Width / 2f + 0.1f + HalfWidth) return true;
            }
            return false;
        }

        /// <summary>A neighbour's plate hangs there.</summary>
        static bool Beside(List<RoomPlateSpot> hung, Vector3 mid, Vector3 facing)
        {
            foreach (var p in hung)
                if (Vector3.Dot(p.Facing, facing) > 0.9f && (p.Position - mid).magnitude < 2f * HalfWidth + 0.05f) return true;
            return false;
        }

        /// <summary>Something tall stands before it, or hangs there already: furniture, the vault's consoles, a stairwell's number, a flight of stairs.</summary>
        static bool Covered(LevelLayout l, int floor, Vector3 mid, Vector3 facing, Vector3 dir)
        {
            var centre = mid + facing * 0.08f;
            float halfX = Mathf.Abs(dir.x) * (HalfWidth + 0.05f) + Mathf.Abs(dir.z) * 0.1f, halfZ = Mathf.Abs(dir.z) * (HalfWidth + 0.05f) + Mathf.Abs(dir.x) * 0.1f;
            var foot = new Rect(centre.x - halfX, centre.z - halfZ, 2f * halfX, 2f * halfZ);
            foreach (var p in l.Props)
                if ((PropFootprints.Tall.Contains(p.Kind) || PropFootprints.OnWall.Contains(p.Kind)) && LevelLayout.FloorOf(p.Position.y + 0.1f) == floor
                    && PropFootprints.FootAt(p.Kind, p.Position, p.RotationY).Overlaps(foot)) return true;
            foreach (var c in l.VaultConsoles)
                if (LevelLayout.FloorOf(c.position.y) == floor && new Rect(c.position.x - 0.5f, c.position.z - 0.5f, 1f, 1f).Overlaps(foot)) return true;
            foreach (var st in l.Stairs)
                if ((st.Floor == floor || st.Floor + 1 == floor) && StairHoles.StairArea(st, 0.05f).Overlaps(foot)) return true;
            if (Wayfinding.Of(l) is { } ways)
                foreach (var p in ways.Plates)
                    if (p.Floor == floor && Vector3.Dot(p.Facing, facing) > 0.9f && (p.Position - mid).magnitude < HalfWidth + Wayfinding.PlateHalfWidth + 0.05f) return true;
            return false;
        }

        // ---------------------------------------------------------------- the numbers

        /// <summary>
        /// Each floor from 1 (101, 102 …): the departments in the order one comes to them from the lobby or the first
        /// stairwell, a department's rooms by the walk along the corridors to their doors. A room with two doors has one
        /// number.
        /// </summary>
        static void Number(LevelLayout l, List<RoomPlateSpot> plates)
        {
            var plan = l.Plan;
            for (int f = plan.Ground; f < plan.Floors; f++)
            {
                var steps = Walk(plan, f);
                var rooms = new Dictionary<int, int>(); // the nearest of its doors
                var units = new Dictionary<HospitalUnit, int>();
                foreach (var p in plates)
                {
                    if (p.Floor != f) continue;
                    int far = StepsTo(plan, steps, p);
                    rooms[p.Room] = rooms.TryGetValue(p.Room, out int had) ? Mathf.Min(had, far) : far;
                    units[p.Unit] = units.TryGetValue(p.Unit, out int near) ? Mathf.Min(near, far) : far;
                }
                var order = new List<int>(rooms.Keys);
                order.Sort((x, y) =>
                {
                    var (ux, uy) = (plan.Rooms[x].Unit, plan.Rooms[y].Unit);
                    if (ux != uy) return units[ux] != units[uy] ? units[ux].CompareTo(units[uy]) : ux.CompareTo(uy);
                    return rooms[x] != rooms[y] ? rooms[x].CompareTo(rooms[y]) : x.CompareTo(y);
                });
                for (int i = 0; i < plates.Count; i++)
                {
                    var p = plates[i];
                    if (p.Floor != f) continue;
                    p.Number = (f - plan.Ground + 1) * 100 + order.IndexOf(p.Room) + 1;
                    plates[i] = p;
                }
            }
        }

        /// <summary>Steps from the floor's lobby (else its first stairwell) to every cell people walk on (−1: not reached).</summary>
        static int[] Walk(HousePlan plan, int floor)
        {
            int nx = plan.NX, nz = plan.NZ;
            var steps = new int[nx * nz];
            for (int i = 0; i < steps.Length; i++) steps[i] = -1;
            PlanRoom from = null;
            foreach (var r in plan.Rooms)
                if (r.Floor == floor && (r.Type == RoomType.Lobby || r.Type == RoomType.Hall && from == null)) from = r;
            if (from == null) return steps;
            bool Open(int x, int z)
            {
                if (!plan.InRange(floor, x, z) || plan.KindAt(floor, x, z) != CellKind.Room) return false;
                int id = plan.IdAt(floor, x, z);
                return id >= 0 && id < plan.Rooms.Count && Public(plan.Rooms[id]);
            }
            var queue = new Queue<Vector2Int>();
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                    if (Open(x, z) && plan.IdAt(floor, x, z) == from.Id) { steps[x + z * nx] = 0; queue.Enqueue(new Vector2Int(x, z)); }
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int x = c.x + (k == 0 ? 1 : k == 1 ? -1 : 0), z = c.y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!Open(x, z) || steps[x + z * nx] >= 0) continue;
                    steps[x + z * nx] = steps[c.x + c.y * nx] + 1;
                    queue.Enqueue(new Vector2Int(x, z));
                }
            }
            return steps;
        }

        static int StepsTo(HousePlan plan, int[] steps, RoomPlateSpot p)
        {
            var at = p.Position + p.Facing * (HousePlan.Res / 2f);
            var c = HousePlan.CellOf(new Vector2(at.x, at.z));
            int s = plan.InRange(p.Floor, c.x, c.y) ? steps[c.x + c.y * plan.NX] : -1;
            return s < 0 ? int.MaxValue / 2 : s;
        }
    }
}
