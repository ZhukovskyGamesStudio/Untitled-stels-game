using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// Where the team comes up and leaves: the entry hatch (the shaft from the basement), the exit room and its hatch corner,
    /// and the clear ring round the shaft that locked doors, lasers, terminals and cameras keep out of.
    /// </summary>
    public static class HatchPlacer
    {
        /// <summary>
        /// The room of the exit hatch, on the ground floor and far from the entry (the team has to cross the house): where a
        /// building's drains are — a restroom, a kitchen, a locker room — among the farthest rooms, else the farthest room;
        /// in the auto repair shop its workshop (the oil separator's chamber in the floor). Never the lobby, the hidden room,
        /// a corridor, the storage room or the paint booth. A hospital's brief names it (<see cref="BriefClaim.Exit"/>): that room,
        /// if a hatch fits it and the ducts reach it.
        /// </summary>
        internal static PlanRoom ExitRoom(LevelLayout l, System.Func<Vector3, bool> spot = null, bool generic = false)
        {
            // the crawl ducts must reach it (VentPlan): a room with a ceiling of its own and a void over it
            var reach = VentPlan.VoidReach(l, l.LobbyRoom);
            if (!generic && HouseRules.Of(l).ExitRoom(l, reach) is PlanRoom own) return own;
            if (!generic && l.Plan.Claimed(BriefClaim.Exit) is PlanRoom named && TryHatchCorner(l, named, null, out _, spot) && VentPlan.CanReach(l, named, reach)) return named;
            PlanRoom best = null, wet = null;
            float far = -1f, farWet = -1f;
            foreach (var r in l.Rooms)
            {
                if (r.Floor != 0 || r.Id == l.LobbyRoom || r.Id == l.HiddenRoom || (RoomTraits.FloorTaken(r.Type) && !Below(l, r)) || r.Area < 10f || r.ClaimedBut(BriefClaim.Exit)) continue; // (the booth: its car; the theatres, imaging and the station: their equipment)
                if (l.NearStair(0, r.Center, 1.4f) || l.IsLiftLobby(r.Id)) continue;
                if (!TryHatchCorner(l, r, null, out _, spot)) continue; // no place by its walls (all doorways and open sides)
                float d = (r.Center - l.HatchPosition).magnitude;
                if (!VentPlan.CanReach(l, r, reach)) continue;
                if (d > far) { far = d; best = r; }
                if (RoomTraits.Wet(r.Type) && r.Type != RoomType.Bathroom && d > farWet) { farWet = d; wet = r; }
            }
            if (wet != null && farWet >= far * 0.6f && farWet > 8.5f) return wet;
            return best ?? (generic ? null : l.Lobby);
        }

        /// <summary>
        /// A plant room of the apartment block's basement but the one the team comes up into: its floor takes the way out
        /// (a plant room's floor is otherwise taken, <see cref="RoomTraits.FloorTaken"/>; down there every room is one).
        /// </summary>
        static bool Below(LevelLayout l, PlanRoom r) =>
            r.Floor < l.Ground && r.Type == RoomType.Utility && !r.Bounds.Contains(new Vector2(l.HatchPosition.x, l.HatchPosition.z));

        /// <summary>The entry hatch: in the plant room's corner (the brief's, where it names one; the lobby's, where a house has no plant room).</summary>
        internal static Vector3 EntryHatch(LevelLayout l)
        {
            var room = l.Plan.Claimed(BriefClaim.EntryHatch);
            foreach (var r in l.Rooms)
                if (room == null && r.Type == RoomType.Utility && r.Floor == 0) room = r;
            room ??= l.Lobby;
            return OnCells(HatchCorner(l, room, null), room.Center);
        }

        /// <summary>
        /// The shaft's middle on a plan cell's middle, the nearer one towards the room's middle: its hole in the floor is
        /// exactly 3 × 3 cells (the slab is cut by cells) and the lid's frame lies right round it.
        /// </summary>
        public static Vector3 OnCells(Vector3 p, Vector3 toward)
        {
            float Snap(float v, float t)
            {
                const float res = HousePlan.Res;
                float lo = Mathf.Floor(v / res) * res + res / 2f;
                if (lo > v + 1e-4f) lo -= res;
                float hi = lo + res;
                return Mathf.Abs(t - hi) < Mathf.Abs(t - lo) ? hi : lo;
            }
            return new Vector3(Snap(p.x, toward.x), p.y, Snap(p.z, toward.z));
        }

        /// <summary>The side of the shaft a climber steps off to: the axis towards the room's middle (away from its walls).</summary>
        public static Vector3 ShaftExit(Vector3 shaft, Vector3 roomCenter)
        {
            var to = roomCenter - shaft;
            return Mathf.Abs(to.x) > Mathf.Abs(to.z) ? new Vector3(Mathf.Sign(to.x), 0f, 0f) : new Vector3(0f, 0f, to.z >= 0f ? 1f : -1f);
        }

        /// <summary>The corner of a room's back wall (away from the street, z = 0: the workshop's bays are there) farthest from the entry hatch.</summary>
        internal static Vector3 FarFrom(LevelLayout l, PlanRoom r)
        {
            var b = r.Bounds;
            Vector3 best = r.Center;
            float far = -1f;
            foreach (var c in new[] { new Vector3(b.xMin, 0, b.yMax), new Vector3(b.xMax, 0, b.yMax) })
            {
                float d = (c - l.HatchPosition).magnitude;
                if (d > far) { far = d; best = c; }
            }
            return best;
        }

        /// <summary>How far a hatch's middle stays from the walls' lines (its 1.8 m cover, the wall's half, a hand's width).</summary>
        public const float HatchFromWall = 1.1f;

        /// <summary>
        /// A hatch's place in a room: in a corner by the walls, never in the middle — where the drain stack comes down and the
        /// cleanout is. The corner with the most outside walls first (the drain leaves the building there), or the one
        /// nearest <paramref name="near"/>; clear of doorways and stairs, on the room's own floor. The room's middle if no corner holds it.
        /// </summary>
        public static Vector3 HatchCorner(LevelLayout l, PlanRoom r, Vector3? near) => TryHatchCorner(l, r, near, out var p) ? p : r.Center;

        /// <summary>A hatch's place by the walls of a room (see <see cref="HatchCorner"/>); false when the room has none.</summary>
        /// <summary>The sewer's passage can come under an exit hatch here (its shaft on the plan cell this snaps to).</summary>
        public static bool ExitReachable(LevelLayout l, Vector3 p) => ExitReachable(l.Cellar, p);

        /// <summary>The same from a basement that lies so.</summary>
        internal static bool ExitReachable(BasementFrame cellar, Vector3 p)
        {
            var d = cellar.ToLocal(OnCells(p, p));
            return SewerPlan.PassageFits(new Vector2(d.x, d.z));
        }

        internal static bool TryHatchCorner(LevelLayout l, PlanRoom r, Vector3? near, out Vector3 spot, System.Func<Vector3, bool> allowed = null)
        {
            var plan = l.Plan;
            float y = LevelLayout.FloorY(r.Floor);
            var spots = new List<(Vector3 p, float score)>();
            bool Out(Vector3 q) => plan.RoomAt(q + Vector3.up * 0.3f) == null;
            foreach (var rect in r.Rects)
            {
                float x0 = rect.xMin * HousePlan.Res + HatchFromWall, x1 = rect.xMax * HousePlan.Res - HatchFromWall;
                float z0 = rect.yMin * HousePlan.Res + HatchFromWall, z1 = rect.yMax * HousePlan.Res - HatchFromWall;
                if (x0 > x1 || z0 > z1) continue;
                // along the walls every half metre (the corners best: two walls to run the stack down)
                void Spot(float x, float z, bool corner)
                {
                    var p = new Vector3(x, y, z);
                    float wall = HatchFromWall + 0.3f;
                    int outside = (Out(p + Vector3.left * wall) ? 1 : 0) + (Out(p + Vector3.right * wall) ? 1 : 0)
                                + (Out(p + Vector3.back * wall) ? 1 : 0) + (Out(p + Vector3.forward * wall) ? 1 : 0);
                    float score = (corner ? 20f : 0f) + (near is Vector3 n ? -3f * new Vector2(p.x - n.x, p.z - n.z).magnitude : outside * 10f);
                    spots.Add((p, score));
                }
                for (float x = x0; x <= x1 + 0.01f; x += 0.5f) { Spot(x, z0, false); Spot(x, z1, false); }
                for (float z = z0; z <= z1 + 0.01f; z += 0.5f) { Spot(x0, z, false); Spot(x1, z, false); }
                Spot(x0, z0, true); Spot(x1, z0, true); Spot(x0, z1, true); Spot(x1, z1, true);
            }
            spots.Sort((a, b) => b.score.CompareTo(a.score));
            // clear of the doorways' walk-through (a smaller margin if the room's walls are all doors), then the middle
            foreach (float margin in new[] { 1.6f, 0.7f })
            foreach (var (p, _) in spots)
            {
                bool ok = !l.NearStair(r.Floor, p, 1.2f) && (allowed == null || allowed(p));
                for (float dx = -0.95f; dx <= 0.96f && ok; dx += 0.95f)
                    for (float dz = -0.95f; dz <= 0.96f && ok; dz += 0.95f)
                    {
                        var q = p + new Vector3(dx, 0f, dz);
                        if (plan.RoomAt(q + Vector3.up * 0.3f) != r || !plan.IsFloor(r.Floor, new Vector2(q.x, q.z))) ok = false;
                    }
                foreach (var d in l.Doorways)
                    if (ok && d.Floor == r.Floor && new Vector2(d.Position.x - p.x, d.Position.z - p.z).magnitude < d.Width / 2f + margin) ok = false;
                if (ok) { spot = p; return true; }
            }
            spot = r.Center;
            return false;
        }

        /// <summary>
        /// Round the shaft the team climbs up by: no locked door, laser, terminal or spare desk this close (the way in stays
        /// open), and no camera over the team's heads this close.
        /// </summary>
        public const float HatchClear = 7.5f, HatchUnwatched = 9f;
    }
}
