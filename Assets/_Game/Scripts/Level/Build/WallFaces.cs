using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What each side of a wall looks into (a room, the outside, an atrium's void) and the faces it records into the shell for
    /// the style's architecture.
    /// </summary>
    public sealed class WallFaces : SiteBuilder
    {
        public WallFaces(BuildSite site) : base(site) { }

        /// <summary>The wall being built runs straight on past its ends (set by <see cref="WallBuilder"/>, see its RunsOn).</summary>
        internal bool StraightA, StraightB;

        internal void RecordFaces(Vector3 a, Vector3 b, float y0, float y1, bool outside, List<Vector3> sides, bool cornerA, bool cornerB,
            bool jointA = false, bool jointB = false)
        {
            if ((b - a).magnitude < 0.05f) return;
            bool known = ReferenceEquals(sides, m_Inner); // (the sides InnerNormals found: their rooms are known)
            for (int i = 0; i < sides.Count; i++)
            {
                Vector3 fa = a, fb = b;
                bool ca = cornerA, cb = cornerB, sa = cornerA && StraightA, sb = cornerB && StraightB, ja = jointA, jb = jointB;
                if (known && i < m_InnerSpans.Count && (!float.IsInfinity(m_InnerSpans[i].from) || !float.IsInfinity(m_InnerSpans[i].to)))
                {
                    // a side the room sees only in part (OpenPast): this piece cut to that stretch, a corner where it was cut
                    var (s0, s1) = m_InnerSpans[i];
                    var o = new Vector3(m_InnerWall.A.x, a.y, m_InnerWall.A.y);
                    var dir = new Vector3(m_InnerWall.Dir.x, 0f, m_InnerWall.Dir.y);
                    float ta = Vector3.Dot(a - o, dir), tb = Vector3.Dot(b - o, dir);
                    float lo = Mathf.Max(ta, s0), hi = Mathf.Min(tb, s1);
                    if (hi - lo < 0.03f) continue;
                    if (lo > ta + 0.001f) { fa = o + dir * lo; ca = true; sa = false; ja = false; }
                    if (hi < tb - 0.001f) { fb = o + dir * hi; cb = true; sb = false; jb = false; }
                }
                Shell.Walls.Add(new WallFace
                {
                    A = fa, B = fb, Y0 = y0, Y1 = y1, Normal = sides[i], Floor = CurrentFloor, Exterior = outside,
                    CornerA = ca, CornerB = cb, JointA = ja, JointB = jb,
                    StraightA = sa, StraightB = sb,
                    RoomTag = known && i < m_InnerRooms.Count ? m_InnerRooms[i] + 1 : 0,
                });
            }
        }

        List<Vector3> m_Inner;                       // the last InnerNormals list, and the room each of its sides looks into

        readonly List<int> m_InnerRooms = new();

        readonly List<(float from, float to)> m_InnerSpans = new(); // (where along the wall each side is seen: all of it, or OpenPast's stretch)

        PlanWall m_InnerWall;

        /// <summary>
        /// The sides of a wall a room sees: both for a wall between rooms, only the room's side otherwise. A bent wall (a
        /// chamfer, an arc) has the sealed pocket on one side, and the room's cells next to it are pocket too (a margin):
        /// look a little further out before deciding.
        /// </summary>
        internal List<Vector3> InnerNormals(PlanWall w)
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
                    k = Plan.KindAt(w.Floor, c.x, c.y);
                }
                if (k == CellKind.Room || k == CellKind.Void)
                {
                    list.Add(new Vector3(side.x, 0f, side.y));
                    m_InnerRooms.Add(k == CellKind.Room ? Plan.IdAt(w.Floor, c.x, c.y) : -1); // (over an atrium's void: no room on this storey — its look's band would float)
                    m_InnerSpans.Add((float.NegativeInfinity, float.PositiveInfinity));
                }
                else if (k == CellKind.Pocket && !w.Shaped && OpenPast(w, side, Plan.IdAt(w.Floor, c.x, c.y), out float s0, out float s1, out int room))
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
                if (Plan.KindAt(w.Floor, c.x, c.y) == CellKind.Room && Plan.IdAt(w.Floor, c.x, c.y) == pocketRoom) end = e;
            }
            if (end < 0) return false;
            float meet = float.NaN;
            foreach (var o in Plan.Walls)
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
    }
}
