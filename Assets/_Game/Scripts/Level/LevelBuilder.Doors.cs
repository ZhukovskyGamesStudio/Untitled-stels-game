using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    // LevelBuilder: doors in the walls — the outer doors, the storage and vault signs, flat numbers, lift doors, which way
    // an inner door opens, the vault's and the booth's doorways.
    public sealed partial class LevelBuilder
    {
        int m_OuterDoors;

        /// <summary>
        /// Over the doorways, between their trim and the ceiling: the storage room's lit sign and the vault's plate of lamps
        /// (the middle's height over the floor, half the size; AssetBuilder builds them to these).
        /// </summary>
        public static readonly WallSign StorageSign = new() { Center = new Vector3(0f, LevelMetrics.WallHeight - 0.15f, 0f), HalfWidth = 0.55f, HalfHeight = 0.13f };

        public static readonly WallSign VaultSign = new() { Center = new Vector3(0f, LevelMetrics.WallHeight - 0.13f, 0f), HalfWidth = 0.37f, HalfHeight = 0.1f };

        /// <summary>An outer door (the street's, a balcony's): its spot comes after the inner doors', in the order they are built.</summary>
        void OuterDoor(GameObject go)
        {
            if (go != null && go.TryGetComponent<AutoDoor>(out var door)) door.Spot = m_Layout.AutoDoors.Count + m_OuterDoors++;
        }

        /// <summary>The doorway (index in <see cref="LevelLayout.Doorways"/>) whose opening is at <paramref name="at"/> on this floor.</summary>
        int DoorwayIndex(Vector3 at)
        {
            for (int i = 0; i < m_Layout.Doorways.Count; i++)
            {
                var d = m_Layout.Doorways[i];
                if (d.Floor == m_Floor && new Vector2(d.Position.x - at.x, d.Position.z - at.z).sqrMagnitude < 0.01f) return i;
            }
            return -1;
        }

        /// <summary>
        /// The number of the flat a door opens (its rooms' flat, counted from 1 on the ground floor up, as on a real block's
        /// doors), or empty for any other door.
        /// </summary>
        static string FlatNumber(LevelLayout l, int door)
        {
            var d = DoorRules.DoorwayAt(l, l.AutoDoors[door].position);
            foreach (int id in new[] { d.RoomA, d.RoomB })
                if (id >= 0 && l.Plan.Rooms[id].Flat >= 0) return (l.Plan.Rooms[id].Flat + 1).ToString();
            return "";
        }

        /// <summary>
        /// An exit sign goes only over the doorways on the way out, as in a real building: into a stairwell (the evacuation
        /// route) and from the lobby onto the corridors leading to the street door — not over every room's door.
        /// </summary>
        bool OnEscapeRoute(PlanWall w)
        {
            RoomType? Type(int id) => id >= 0 && id < m_Plan.Rooms.Count ? m_Plan.Rooms[id].Type : null;
            var a = Type(w.RoomA);
            var b = Type(w.RoomB);
            if (a == RoomType.Hall || b == RoomType.Hall) return true;
            return (a == RoomType.Lobby && b == RoomType.Corridor) || (b == RoomType.Lobby && a == RoomType.Corridor);
        }

        /// <summary>
        /// The lift's doors on this floor's landing (+Z out onto the landing, the room's side of the wall) and, on the ground
        /// floor, the cab in the well behind them (+Z towards the landings).
        /// </summary>
        void PlaceLiftDoor(Vector3 mid, Vector3 along, List<Vector3> inner)
        {
            var landing = inner.Count > 0 ? inner[0] : Quaternion.Euler(0f, -90f, 0f) * along;
            if (m_Art.LiftDoor != null)
                Place(m_Art.LiftDoor, $"LiftDoor{m_Floor}", mid, Quaternion.LookRotation(landing)).GetComponent<LiftDoor>()?.Configure(m_Floor);
            if (m_Floor != 0 || m_Art.LiftCab == null) return;
            var cab = m_Art.LiftCab.GetComponent<LiftCab>();
            float half = cab != null ? cab.HalfSize.y : 1.05f;
            // the cab's front a few centimetres off the shaft's wall, its middle in the well across
            var well = m_Layout.LiftWell;
            var at = new Vector3(well.center.x, 0f, well.center.y);
            var front = mid - landing * (LevelMetrics.WallThickness / 2f + 0.03f + half);
            at += Vector3.Project(front - at, landing);
            Place(m_Art.LiftCab, "LiftCab", at, Quaternion.LookRotation(landing)).GetComponent<LiftCab>()?.Configure(m_Layout.Floors);
        }

        /// <summary>
        /// The sides of a wall a room sees: both for a wall between rooms, only the room's side otherwise. A bent wall (a
        /// chamfer, an arc) has the sealed pocket on one side, and the room's cells next to it are pocket too (a margin):
        /// look a little further out before deciding.
        /// </summary>
        List<Vector3> InnerNormals(PlanWall w)
        {
            var list = new List<Vector3>();
            m_Inner = list;
            m_InnerRooms.Clear();
            m_InnerSpans.Clear();
            var d = w.Dir;
            var n = new Vector2(-d.y, d.x);
            var mid = w.At(w.Length / 2f);
            foreach (var side in new[] { n, -n })
            {
                var k = CellKind.Pocket;
                var c = Vector2Int.zero;
                for (float s = HousePlan.Res * 0.5f; s <= 0.8f && k == CellKind.Pocket; s += HousePlan.Res * 0.5f)
                {
                    c = HousePlan.CellOf(mid + side * s);
                    k = m_Plan.KindAt(w.Floor, c.x, c.y);
                }
                if (k == CellKind.Room || k == CellKind.Void)
                {
                    list.Add(new Vector3(side.x, 0f, side.y));
                    m_InnerRooms.Add(k == CellKind.Room ? m_Plan.IdAt(w.Floor, c.x, c.y) : -1); // (over an atrium's void: no room on this storey — its look's band would float)
                    m_InnerSpans.Add((float.NegativeInfinity, float.PositiveInfinity));
                }
                else if (k == CellKind.Pocket && !w.Shaped && OpenPast(w, side, m_Plan.IdAt(w.Floor, c.x, c.y), out float s0, out float s1, out int room))
                {
                    // a straight wall running on behind a cut corner or a rotunda into its pocket: its stretch between the bent
                    // wall's end and the room's cells is in the room's sight — it stood bare, a cream strip in the corner
                    // between the wallpaper (play of 2026-12-06). Only that stretch (switches and posters stay out of the pocket).
                    list.Add(new Vector3(side.x, 0f, side.y));
                    m_InnerRooms.Add(room);
                    m_InnerSpans.Add((s0, s1));
                }
            }
            m_InnerWall = w;
            return list;
        }

        /// <summary>
        /// Where a straight wall with the pocket of a cut corner (or a rotunda) on this side is still seen from the room: from
        /// the point where a bent wall of its floor ends on its line to its end that meets the room's cells (metres from A).
        /// </summary>
        bool OpenPast(PlanWall w, Vector2 side, int pocketRoom, out float from, out float to, out int room)
        {
            from = to = 0f;
            room = pocketRoom;
            if (pocketRoom < 0) return false;
            float len = w.Length;
            var d = w.Dir;
            int end = -1;
            for (int e = 0; e < 2 && end < 0; e++)
            {
                // just past this end, on this side, the pocket's own room's cells (a pocket keeps its room's id): the end the
                // room sees — not a neighbour across the wall that meets this one at its corner
                float s = e == 0 ? -HousePlan.Res * 0.5f : len + HousePlan.Res * 0.5f;
                var c = HousePlan.CellOf(w.At(s) + side * (HousePlan.Res * 0.5f));
                if (m_Plan.KindAt(w.Floor, c.x, c.y) == CellKind.Room && m_Plan.IdAt(w.Floor, c.x, c.y) == pocketRoom) end = e;
            }
            if (end < 0) return false;
            float meet = float.NaN;
            foreach (var o in m_Plan.Walls)
            {
                if (o == w || !o.Shaped || o.Floor != w.Floor) continue;
                foreach (var (p, q) in new[] { (o.A, o.B), (o.B, o.A) })
                {
                    var v = p - w.A;
                    float along = Vector2.Dot(v, d);
                    if (Mathf.Abs(Vector2.Dot(v, side)) > 0.05f || along < 0.02f || along > len - 0.02f) continue;
                    if (Vector2.Dot(q - w.A, side) <= 0f) continue; // (a bent wall of the room on the far side)
                    // the bent wall's end nearest to the room's end bounds what the room sees
                    if (float.IsNaN(meet) || (end == 0 ? along < meet : along > meet)) meet = along;
                }
            }
            if (float.IsNaN(meet)) return false;
            from = end == 0 ? 0f : meet;
            to = end == 0 ? meet : len;
            return to - from > 0.03f;
        }

        /// <summary>The vault's doorway (<see cref="LevelLayout.VaultDoorway"/>) — wider, for the round bank door.</summary>
        bool IsVaultDoorway(int wall, PlanOpening o)
        {
            int v = m_Layout.VaultDoorway;
            if (v < 0 || v >= m_Plan.Openings.Count || m_Art.VaultDoor == null) return false;
            var vo = m_Plan.Openings[v];
            return vo.Wall == wall && Mathf.Abs(vo.At - o.At) < 0.01f && o.Kind == EdgeType.Door;
        }

        /// <summary>The paint booth's doorway (<see cref="LevelLayout.BoothDoorway"/>) — a car goes through it.</summary>
        bool IsBoothDoorway(int wall, PlanOpening o)
        {
            int v = m_Layout.BoothDoorway;
            if (v < 0 || v >= m_Plan.Openings.Count) return false;
            var vo = m_Plan.Openings[v];
            return vo.Wall == wall && Mathf.Abs(vo.At - o.At) < 0.01f && o.Kind == EdgeType.Door;
        }
    }
}
