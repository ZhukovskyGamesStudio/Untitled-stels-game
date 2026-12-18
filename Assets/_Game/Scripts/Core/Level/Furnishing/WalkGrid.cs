using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>The walkable grid of the house for one check.</summary>
    internal sealed class WalkGrid
    {
        const float S = 0.25f, Agent = 0.4f, Clutter = 0.55f; // a robot's half width; around furniture a little more (the baked navmesh erodes more there)
        readonly LevelLayout m_L;
        readonly int m_NX, m_NZ, m_F;
        readonly bool[] m_Free;
        readonly int[] m_Owner; // the furniture group blocking a cell (−1 none, −2 wall)

        public WalkGrid(LevelLayout l, FurnishSite fur)
        {
            m_L = l;
            m_F = l.Floors;
            m_NX = Mathf.CeilToInt(l.SizeX / S);
            m_NZ = Mathf.CeilToInt(l.SizeZ / S);
            // the building itself (floors, walls, stairs) does not change while furniture is taken out: built once per
            // furnisher, copied for every check, and only the furniture is stamped on the copy
            if (fur.WalkFree != null)
            {
                m_Free = (bool[])fur.WalkFree.Clone();
                m_Owner = (int[])fur.WalkOwner.Clone();
                Furniture(l, fur);
                return;
            }
            m_Free = new bool[m_F * m_NX * m_NZ];
            m_Owner = new int[m_F * m_NX * m_NZ];
            for (int f = 0; f < m_F; f++)
                for (int x = 0; x < m_NX; x++)
                    for (int z = 0; z < m_NZ; z++)
                    {
                        int i = Index(f, x, z);
                        m_Owner[i] = -1;
                        var c = Center(x, z);
                        m_Free[i] = l.Plan.IsFloor(f, c);
                    }
            // solid walls (openings cut out) with the walker's half width around them
            for (int w = 0; w < l.Plan.Walls.Count; w++)
            {
                var wall = l.Plan.Walls[w];
                var cuts = new List<(float a, float b)>();
                bool open = false;
                foreach (var o in l.Plan.OpeningsOf(w))
                {
                    if (o.Kind == EdgeType.Open) open = true;
                    else if (o.Kind is EdgeType.Door or EdgeType.Breach) cuts.Add((o.At - LevelMetrics.ClearWidth(o.Width) / 2f, o.At + LevelMetrics.ClearWidth(o.Width) / 2f));
                }
                if (open) continue;
                cuts.Sort();
                float from = 0f;
                foreach (var (a, b) in cuts) { Band(wall.Floor, wall.At(from), wall.At(a), LevelMetrics.WallThickness / 2f + Agent, -2); from = b; }
                Band(wall.Floor, wall.At(from), wall.At(wall.Length), LevelMetrics.WallThickness / 2f + Agent, -2);
            }
            // the stairs' squares (their flights are walked through the links below)
            foreach (var s in l.Stairs)
            {
                var a = StairHoles.StairArea(s, Agent + 0.05f); // the flights and rails, with a robot's half width
                Box(s.Floor, a, -2);
                if (s.Floor + 1 < m_F) Box(s.Floor + 1, a, -2);
            }
            fur.WalkFree = (bool[])m_Free.Clone();
            fur.WalkOwner = (int[])m_Owner.Clone();
            Furniture(l, fur);
        }

        void Furniture(LevelLayout l, FurnishSite fur)
        {
            for (int i = 0; i < l.Props.Count; i++)
            {
                var p = l.Props[i];
                if (!PropFootprints.InTheWay(p.Kind)) continue; // on a top or up on a wall, or flat on the floor
                var r = PropFootprints.FootAt(p.Kind, p.Position, p.RotationY);
                Box(LevelLayout.FloorOf(p.Position.y), Grow(r, Clutter), fur.GroupOf[i] >= 0 ? fur.GroupOf[i] : -2);
            }
        }

        int Index(int f, int x, int z) => (f * m_NZ + z) * m_NX + x;
        static Vector2 Center(int x, int z) => new((x + 0.5f) * S, (z + 0.5f) * S);
        Vector2Int CellOf(Vector2 p) => new(Mathf.FloorToInt(p.x / S), Mathf.FloorToInt(p.y / S));
        bool In(int f, int x, int z) => f >= 0 && f < m_F && x >= 0 && z >= 0 && x < m_NX && z < m_NZ;

        void Block(int f, int x, int z, int owner)
        {
            if (!In(f, x, z)) return;
            int i = Index(f, x, z);
            if (!m_Free[i] && m_Owner[i] == -2) return;
            m_Free[i] = false;
            if (m_Owner[i] != -2) m_Owner[i] = owner == -2 ? -2 : (m_Owner[i] == -1 ? owner : m_Owner[i]);
        }

        void Box(int f, Rect r, int owner)
        {
            var a = CellOf(r.min);
            var b = CellOf(r.max);
            for (int x = a.x; x <= b.x; x++)
                for (int z = a.y; z <= b.y; z++)
                    if (r.Overlaps(new Rect(x * S, z * S, S, S))) Block(f, x, z, owner);
        }

        void Band(int f, Vector2 a, Vector2 b, float half, int owner)
        {
            float len = (b - a).magnitude;
            var box = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - half, Mathf.Min(a.y, b.y) - half, Mathf.Max(a.x, b.x) + half, Mathf.Max(a.y, b.y) + half);
            var lo = CellOf(box.min);
            var hi = CellOf(box.max);
            for (int x = lo.x; x <= hi.x; x++)
                for (int z = lo.y; z <= hi.y; z++)
                {
                    var c = Center(x, z);
                    float t = len > 1e-4f ? Mathf.Clamp(Vector2.Dot(c - a, (b - a) / len), 0f, len) : 0f;
                    var near = len > 1e-4f ? a + (b - a) / len * t : a;
                    if ((c - near).magnitude < half) Block(f, x, z, owner);
                }
        }

        /// <summary>Cells reached from the hatch (stairs link their ends on two floors).</summary>
        public bool[] Flood()
        {
            var seen = new bool[m_Free.Length];
            var q = new Queue<int>();
            void Seed(Vector3 p)
            {
                int f = LevelLayout.FloorOf(p.y);
                var c = Nearest(f, new Vector2(p.x, p.z));
                if (c < 0 || seen[c]) return;
                seen[c] = true;
                q.Enqueue(c);
            }
            Seed(m_L.HatchPosition + new Vector3(1.6f, 0f, 0f));
            Seed(m_L.HatchPosition - new Vector3(1.6f, 0f, 0f));
            Seed(m_L.HatchPosition + new Vector3(0f, 0f, 1.6f));
            Seed(m_L.HatchPosition - new Vector3(0f, 0f, 1.6f));
            void Visit(int j)
            {
                if (seen[j] || !m_Free[j]) return;
                seen[j] = true;
                q.Enqueue(j);
            }
            bool more = true;
            var linked = new HashSet<int>();
            while (more)
            {
                while (q.Count > 0)
                {
                    int i = q.Dequeue();
                    int x = i % m_NX, z = i / m_NX % m_NZ;
                    if (x > 0) Visit(i - 1);
                    if (x < m_NX - 1) Visit(i + 1);
                    if (z > 0) Visit(i - m_NX);
                    if (z < m_NZ - 1) Visit(i + m_NX);
                }
                more = false;
                for (int k = 0; k < m_L.Stairs.Count; k++)
                {
                    if (linked.Contains(k)) continue;
                    var s = m_L.Stairs[k];
                    var (bottom, top) = LevelLayout.StairEnds(s);
                    int bi = Nearest(s.Floor, new Vector2(bottom.x, bottom.z), s.Room);
                    int ti = Nearest(s.Floor + 1, new Vector2(top.x, top.z), s.RoomAbove);
                    if (bi < 0 || ti < 0) { WalkReport.LastNotes.Add($"stair {k} floor {s.Floor}: bottom {bottom} cell {bi} room {s.Room} space {m_L.Plan.SpaceAt(s.Floor, new Vector2(bottom.x, bottom.z))}, top {top} cell {ti} room {s.RoomAbove} space {m_L.Plan.SpaceAt(s.Floor + 1, new Vector2(top.x, top.z))}"); continue; }
                    if (seen[bi] && !seen[ti]) { seen[ti] = true; q.Enqueue(ti); linked.Add(k); more = true; }
                    else if (seen[ti] && !seen[bi]) { seen[bi] = true; q.Enqueue(bi); linked.Add(k); more = true; }
                }
            }
            return seen;
        }

        /// <summary>The free cell nearest to a point of a floor (within 1.5 m, or <paramref name="reach"/> cells; of that room when given), or −1.</summary>
        int Nearest(int f, Vector2 p, int room = -1, int reach = 6)
        {
            var c = CellOf(p);
            int best = -1;
            float bestD = reach * S;
            for (int dx = -reach; dx <= reach; dx++)
                for (int dz = -reach; dz <= reach; dz++)
                {
                    if (!In(f, c.x + dx, c.y + dz)) continue;
                    int i = Index(f, c.x + dx, c.y + dz);
                    if (!m_Free[i]) continue;
                    if (room >= 0 && m_L.Plan.SpaceAt(f, Center(c.x + dx, c.y + dz)) != room) continue;
                    float d = (Center(c.x + dx, c.y + dz) - p).magnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
            return best;
        }

        public bool Reached(bool[] seen, Vector3 p, int reach = 6)
        {
            int f = LevelLayout.FloorOf(p.y);
            int i = Nearest(f, new Vector2(p.x, p.z), m_L.Plan.SpaceAt(f, new Vector2(p.x, p.z)), reach);
            return i >= 0 && seen[i];
        }

        /// <summary>
        /// A walker gets into the room: to its middle, or, where the middle is furniture (a meeting room's table, a
        /// restroom's stalls, the hostage's cage) and no free floor lies near it, to any of the room's free floor —
        /// as the check while furnishing has it (StaysWalkable: the doors, not the middle). Asking for a spot within
        /// 3.5 m of the middle stripped long meeting rooms with their door at the short end of the table and chairs.
        /// </summary>
        public bool Reached(bool[] seen, PlanRoom r)
        {
            if (!WalkGuard.MiddleIsFurniture(m_L, r))
            {
                int i = Nearest(r.Floor, new Vector2(r.Center.x, r.Center.z), r.Id);
                if (i >= 0) return seen[i];
            }
            return AnyReached(seen, r);
        }

        /// <summary>
        /// At least half of the room's free floor is reached (a room whose middle is furniture: the table must not cut it in two —
        /// with the thick walls a meeting room 4 m wide has no way round its table left); a room with almost no free floor:
        /// any of it.
        /// </summary>
        bool AnyReached(bool[] seen, PlanRoom r)
        {
            var a = CellOf(r.Bounds.min);
            var b = CellOf(r.Bounds.max);
            int free = 0, reached = 0;
            for (int x = a.x; x <= b.x; x++)
                for (int z = a.y; z <= b.y; z++)
                {
                    if (!In(r.Floor, x, z)) continue;
                    int i = Index(r.Floor, x, z);
                    if (!m_Free[i] || m_L.Plan.SpaceAt(r.Floor, Center(x, z)) != r.Id) continue;
                    free++;
                    if (seen[i]) reached++;
                }
            return reached > 0 && (free < 12 || reached >= free * 0.5f);
        }

        const int Reach = 6; // 1.5 m in cells: how close a blocking group has to be to both sides

        /// <summary>
        /// The furniture between the reached part of the house and the rooms out of reach: groups owning blocked cells
        /// within 1.5 m (Chebyshev, same floor) of both a reached cell and a free cell on the lost side (flooded from
        /// the lost rooms' middles). One flood of the lost side, two summed-area tables, then one look per blocked cell.
        /// </summary>
        public HashSet<int> Barrier(bool[] seen, List<PlanRoom> rooms)
        {
            var found = new HashSet<int>();
            int n = m_Free.Length, plane = m_NX * m_NZ;
            // the lost side: free unreached cells connected to a lost room's middle
            var lost = new bool[n];
            var stack = new Stack<int>();
            foreach (var room in rooms)
            {
                int start = Nearest(room.Floor, new Vector2(room.Center.x, room.Center.z));
                if (start < 0 || seen[start] || lost[start]) continue;
                lost[start] = true;
                stack.Push(start);
            }
            // and the unreached ends of stairs: furniture can wall off the approach to a flight inside a room that is
            // reached itself (a narrow strip beside the stair), and then the whole floor beyond is lost
            foreach (var s in m_L.Stairs)
            {
                var (bottom, top) = LevelLayout.StairEnds(s);
                foreach (int end in new[] { Nearest(s.Floor, new Vector2(bottom.x, bottom.z), s.Room), Nearest(s.Floor + 1, new Vector2(top.x, top.z), s.RoomAbove) })
                {
                    if (end < 0 || seen[end] || lost[end]) continue;
                    lost[end] = true;
                    stack.Push(end);
                }
            }
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                int x = i % m_NX, z = i / m_NX % m_NZ;
                if (x > 0) Visit(i - 1);
                if (x < m_NX - 1) Visit(i + 1);
                if (z > 0) Visit(i - m_NX);
                if (z < m_NZ - 1) Visit(i + m_NX);
            }
            void Visit(int j)
            {
                if (!m_Free[j] || seen[j] || lost[j]) return;
                lost[j] = true;
                stack.Push(j);
            }
            var near = new List<int>();
            var nearSeen = Table(seen);
            var nearLost = Table(lost);
            int w = m_NX + 1;
            for (int f = 0; f < m_F; f++)
            {
                int tb = f * w * (m_NZ + 1);
                for (int z = 0; z < m_NZ; z++)
                {
                    int z0 = Mathf.Max(0, z - Reach), z1 = Mathf.Min(m_NZ, z + Reach + 1);
                    for (int x = 0; x < m_NX; x++)
                    {
                        int i = f * plane + z * m_NX + x;
                        if (m_Free[i] || m_Owner[i] < 0) continue;
                        int x0 = Mathf.Max(0, x - Reach), x1 = Mathf.Min(m_NX, x + Reach + 1);
                        int a = tb + z0 * w + x0, b = tb + z0 * w + x1, c = tb + z1 * w + x0, d = tb + z1 * w + x1;
                        if (nearSeen[d] - nearSeen[b] - nearSeen[c] + nearSeen[a] > 0 &&
                            nearLost[d] - nearLost[b] - nearLost[c] + nearLost[a] > 0) { found.Add(m_Owner[i]); near.Add(i); }
                    }
                }
            }
            // (every such cell of a group, not only its first: a corridor cart's first cell lay over the next room's line,
            // the group never counted as in its own room, and the fallback took out a whole wing's furniture through its
            // walls — the nurse station's counter with it, 2026-12-17)
            // ...and of those, the groups that stand between the two sides in their own room: the reached and the lost
            // floor near them on their side of the walls. Counted through walls, a wing out of reach took with it every
            // piece standing against the far side of a wall (toilet stalls, a hospital bed, lab benches), not just the
            // one in the way.
            var mine = new HashSet<int>();
            foreach (int i in near)
            {
                if (mine.Contains(m_Owner[i])) continue;
                int f = i / plane, x = i % m_NX, z = i / m_NX % m_NZ;
                int space = m_L.Plan.SpaceAt(f, Center(x, z));
                bool r = false, l = false;
                for (int dz = -Reach; dz <= Reach && !(r && l); dz++)
                    for (int dx = -Reach; dx <= Reach && !(r && l); dx++)
                    {
                        if (!In(f, x + dx, z + dz)) continue;
                        int j = Index(f, x + dx, z + dz);
                        if (!m_Free[j] || !(seen[j] || lost[j])) continue;
                        if (m_L.Plan.SpaceAt(f, Center(x + dx, z + dz)) != space) continue;
                        if (seen[j]) r = true; else l = true;
                    }
                if (r && l) mine.Add(m_Owner[i]);
            }
            return mine.Count > 0 ? mine : found;
        }

        /// <summary>Summed-area table of the marked free cells, per floor ((NX + 1) × (NZ + 1) each, zero first row and column).</summary>
        int[] Table(bool[] marked)
        {
            int w = m_NX + 1, h = m_NZ + 1, plane = m_NX * m_NZ;
            var sum = new int[m_F * w * h];
            for (int f = 0; f < m_F; f++)
            {
                int tb = f * w * h;
                for (int z = 0; z < m_NZ; z++)
                {
                    int row = 0;
                    for (int x = 0; x < m_NX; x++)
                    {
                        int i = f * plane + z * m_NX + x;
                        if (marked[i] && m_Free[i]) row++;
                        sum[tb + (z + 1) * w + x + 1] = sum[tb + z * w + x + 1] + row;
                    }
                }
            }
            return sum;
        }
    }
}
