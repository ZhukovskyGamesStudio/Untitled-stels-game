using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The walls of a floor as the plan draws them: straight runs, diagonals and arcs of short pieces, posts and smooth joints,
    /// real holes for the windows, railings on the edges of galleries, the windows of the facade.
    /// </summary>
    public sealed class WallBuilder : SiteBuilder
    {
        readonly DoorPlacer m_Doors;
        readonly WallFaces m_Faces;

        public WallBuilder(BuildSite site, DoorPlacer doors) : base(site)
        {
            m_Doors = doors;
            m_Faces = new WallFaces(site);
        }

        /// <summary>Posts of the floor being built: by their place rounded to a centimetre (shared ends meet there), the exact place and the height.</summary>
        readonly Dictionary<Vector3, (Vector3 at, float height)> m_Posts = new();

        /// <summary>Where windows cut the outer walls: wall index → positions along it and widths (<see cref="LevelGeometry.WindowCuts"/>).</summary>
        readonly Dictionary<int, List<(float at, float width)>> m_WindowCuts = new();

        /// <summary>Walls of the floor by their end points (cm keys): to find bent walls whose pieces meet at a shallow angle.</summary>
        readonly Dictionary<Vector3, List<int>> m_Ends = new();

        static Vector3 EndKey(Vector2 p) => new(Mathf.Round(p.x * 100f) / 100f, 0f, Mathf.Round(p.y * 100f) / 100f);

        /// <summary>
        /// The two walls meeting at <paramref name="p"/> continue each other at a shallow angle (the pieces of a chamfer or an
        /// arc, not a corner): their joint gets a post turned between them and decoration that meets at the joint.
        /// </summary>
        bool SmoothJoint(Vector2 p, out float yaw)
        {
            yaw = 0f;
            if (!m_Ends.TryGetValue(EndKey(p), out var walls) || walls.Count != 2) return false;
            var a = Plan.Walls[walls[0]];
            var b = Plan.Walls[walls[1]];
            if (a.Railing || b.Railing) return false;
            // directions pointing away from the joint
            var da = (EndKey(a.A) == EndKey(p) ? a.Dir : -a.Dir);
            var db = (EndKey(b.A) == EndKey(p) ? b.Dir : -b.Dir);
            float turn = 180f - Vector2.Angle(da, db); // 0 = straight on
            if (turn > 60f || turn < 1f) return false;
            var mean = (da - db).normalized; // along the wall through the joint
            yaw = Mathf.Atan2(mean.x, mean.y) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>
        /// Walls of a floor without overlapping geometry (overlaps z-fight and look like clipping): every piece stops half a
        /// wall thickness short of its ends, and every end gets one post. Openings are cut between the pieces; the lintel
        /// above a doorway fills exactly the gap. Railings edge the galleries over atriums.
        /// </summary>
        internal IEnumerable<bool> BuildWalls(int f)
        {
            m_Posts.Clear();
            m_Ends.Clear();
            for (int i = 0; i < Plan.Walls.Count; i++)
            {
                var w = Plan.Walls[i];
                if (w.Floor != f || w.Railing) continue;
                foreach (var e in new[] { EndKey(w.A), EndKey(w.B) })
                {
                    if (!m_Ends.TryGetValue(e, out var l)) m_Ends[e] = l = new List<int>();
                    l.Add(i);
                }
            }
            for (int i = 0; i < Plan.Walls.Count; i++)
            {
                if (Plan.Walls[i].Floor != f) continue;
                Wall(i);
                if (FrameBudget.Over) yield return true;
            }
            const float t = LevelMetrics.WallThickness;
            float y = LevelLayout.FloorY(f);
            // the roof terraces' railings round their open edges (a gap over a fire ladder)
            foreach (var (floor, a, b) in TerraceRails.Of(Plan))
                if (floor == f) RailingPiece(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y));
            foreach (var kv in m_Posts)
            {
                // a post between two pieces of a bent wall turns with them: its faces run on with the wall's, no cube sticks out;
                // it stands at the walls' exact end (the rounded key moved it up to 5 mm out of the facade: a seam outside)
                var (p, h) = kv.Value;
                var at = new Vector2(p.x, p.z);
                var rot = SmoothJoint(at, out float yaw) ? Quaternion.Euler(0f, yaw, 0f) : (Quaternion?)null;
                Block(Art.WallBlock, "WallPost", p + Vector3.up * (y + h / 2f), new Vector3(t, h, t), rot);
                RecordPost(kv.Key, p + Vector3.up * y, h, rot ?? Quaternion.identity);
                if (FrameBudget.Over) yield return true;
            }
        }

        /// <summary>The room in front of a post's face (out past the pocket a bent wall leaves), or −1.</summary>
        int FacedRoom(Vector3 at, Vector3 n)
        {
            for (float s = LevelMetrics.WallThickness / 2f + HousePlan.Res * 0.5f; s <= 1f; s += HousePlan.Res * 0.5f)
            {
                var c = HousePlan.CellOf(new Vector2(at.x + n.x * s, at.z + n.z * s));
                var k = Plan.KindAt(CurrentFloor, c.x, c.y);
                if (k == CellKind.Room) return Plan.IdAt(CurrentFloor, c.x, c.y);
                if (k != CellKind.Pocket) return -1; // (a void: no room on this storey)
            }
            return -1;
        }

        /// <summary>The faces of a post that no wall goes on from (<see cref="LevelShell.Posts"/>).</summary>
        void RecordPost(Vector3 key, Vector3 at, float height, Quaternion rot)
        {
            const float half = LevelMetrics.WallThickness / 2f;
            foreach (var axis in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
            {
                var n = rot * axis;
                if (GoesOn(key, new Vector2(n.x, n.z))) continue;
                var along = rot * new Vector3(axis.z, 0f, -axis.x);
                Shell.Posts.Add(new WallFace { A = at - along * half, B = at + along * half, Y0 = 0f, Y1 = height, Normal = n, Floor = CurrentFloor, RoomTag = FacedRoom(at, n) + 1 });
            }
        }

        /// <summary>A wall leaves this end point in that direction (the post's face is inside it).</summary>
        bool GoesOn(Vector3 key, Vector2 way)
        {
            if (!m_Ends.TryGetValue(key, out var walls)) return false;
            foreach (int i in walls)
            {
                var w = Plan.Walls[i];
                if (Vector2.Dot(EndKey(w.A) == key ? w.Dir : -w.Dir, way) < 0.99f) continue;
                bool open = false;
                foreach (var op in Plan.OpeningsOf(i)) open |= op.Kind == EdgeType.Open;
                if (!open) return true;
            }
            return false;
        }

        /// <summary>
        /// Past the post at this end of the wall another wall runs straight on (a T-junction seen from its flat side, a
        /// wall split where the room behind it changes): decoration of the two meets in the middle of the post.
        /// </summary>
        bool RunsOn(int index, Vector2 end)
        {
            if (!m_Ends.TryGetValue(EndKey(end), out var walls)) return false;
            var w = Plan.Walls[index];
            foreach (int i in walls)
            {
                if (i == index) continue;
                var o = Plan.Walls[i];
                if (o.Railing || Mathf.Abs(Vector2.Dot(o.Dir, w.Dir)) < 0.999f) continue;
                bool open = false;
                foreach (var op in Plan.OpeningsOf(i)) if (op.Kind == EdgeType.Open) open = true;
                if (!open) return true; // (an open passage is no wall: the post there is a free end)
            }
            return false;
        }

        void Post(Vector2 p, float height)
        {
            var key = new Vector3(Mathf.Round(p.x * 100f) / 100f, 0f, Mathf.Round(p.y * 100f) / 100f);
            m_Posts[key] = m_Posts.TryGetValue(key, out var was) ? (was.at, Mathf.Max(was.height, height)) : (new Vector3(p.x, 0f, p.y), height);
        }

        void Wall(int index)
        {
            var w = Plan.Walls[index];
            var openings = Plan.OpeningIndicesOf(index); // (the doorways' indices)
            foreach (int i in openings) if (Plan.Openings[i].Kind == EdgeType.Open) return; // an open passage: no wall at all
            float y = LevelLayout.FloorY(w.Floor);
            var dir = w.Dir;
            var a3 = new Vector3(w.A.x, y, w.A.y);
            var b3 = new Vector3(w.B.x, y, w.B.y);
            var d3 = new Vector3(dir.x, 0f, dir.y);
            if (w.Railing)
            {
                RailingPiece(a3, b3);
                return;
            }
            // an outer wall runs up to the next floor (the roof): the slab's edge between the floors is behind it, the facade is one plane
            float height = w.FullHeight || w.Exterior ? LevelMetrics.FloorHeight : LevelMetrics.WallHeight;
            Post(w.A, height);
            Post(w.B, height);
            const float t = LevelMetrics.WallThickness;
            float len = w.Length;
            if (height < LevelMetrics.FloorHeight)
                foreach (var (u0, u1) in LevelGeometry.StairBands(w, Layout.Stairs))
                {
                    // over the stairwell no slab fills the band up to the next floor: the wall does
                    WallPiece(Art.WallBlock, a3 + d3 * u0, a3 + d3 * u1, LevelMetrics.WallHeight, LevelMetrics.FloorHeight);
                    if (u0 <= t) Post(w.A, LevelMetrics.FloorHeight);
                    if (u1 >= len - t) Post(w.B, LevelMetrics.FloorHeight);
                }
            var inner = m_Faces.InnerNormals(w);
            float from = t / 2f;
            bool jointA = SmoothJoint(w.A, out _), jointB = SmoothJoint(w.B, out _);
            bool cornerA = !jointA;
            m_Faces.StraightA = RunsOn(index, w.A);
            m_Faces.StraightB = RunsOn(index, w.B);
            // the cuts along the wall in order: the plan's openings and the windows (a real hole with glass in it)
            var cuts = new List<(float at, int opening, float width)>();
            for (int k = 0; k < openings.Count; k++) cuts.Add((Plan.Openings[openings[k]].At, k, 0f));
            if (m_WindowCuts.TryGetValue(index, out var windows)) foreach (var (at, width) in windows) cuts.Add((at, -1, width));
            cuts.Sort((x, y) => x.at.CompareTo(y.at));
            foreach (var cut in cuts)
            {
                if (cut.opening < 0)
                {
                    // a window: wall up to the sill, the hole (the Window prefab's glass fills it), wall above
                    float w0 = cut.at - cut.width / 2f, w1 = cut.at + cut.width / 2f;
                    float sillY = LevelMetrics.WindowCenterY - LevelMetrics.WindowHeight / 2f, topY = sillY + LevelMetrics.WindowHeight;
                    WallPiece(Art.WallBlock, a3 + d3 * from, a3 + d3 * w0, 0f, height);
                    m_Faces.RecordFaces(a3 + d3 * from, a3 + d3 * w0, 0f, height, w.Exterior, inner, cornerA, false, jointA && cornerA == false && from <= t / 2f + 0.001f);
                    WallPiece(Art.WallBlock, a3 + d3 * w0, a3 + d3 * w1, 0f, sillY);
                    m_Faces.RecordFaces(a3 + d3 * w0, a3 + d3 * w1, 0f, sillY, w.Exterior, inner, false, false);
                    WallPiece(Art.WallBlock, a3 + d3 * w0, a3 + d3 * w1, topY, height);
                    m_Faces.RecordFaces(a3 + d3 * w0, a3 + d3 * w1, topY, height, w.Exterior, inner, false, false);
                    from = w1;
                    cornerA = false;
                    continue;
                }
                int doorway = openings[cut.opening];
                var o = Plan.Openings[doorway];
                if (o.Kind == EdgeType.Illusion)
                {
                    // the entrance of a hidden room: a wall to look at (with all its decor), nothing to bump into
                    float h0 = o.At - LevelMetrics.ClearWidth(o.Width) / 2f, h1 = o.At + LevelMetrics.ClearWidth(o.Width) / 2f;
                    WallPiece(Art.WallBlock, a3 + d3 * from, a3 + d3 * h0, 0f, height);
                    m_Faces.RecordFaces(a3 + d3 * from, a3 + d3 * h0, 0f, height, w.Exterior, inner, cornerA, false, jointA && cornerA == false && from <= t / 2f + 0.001f);
                    WallPiece(Art.IllusionBlock != null ? Art.IllusionBlock : Art.WallBlock, a3 + d3 * h0, a3 + d3 * h1, 0f, height);
                    m_Faces.RecordFaces(a3 + d3 * h0, a3 + d3 * h1, 0f, height, w.Exterior, inner, false, false);
                    from = h1;
                    cornerA = false;
                    continue;
                }
                bool vent = o.Kind == EdgeType.Vent, squeeze = o.Kind == EdgeType.Squeeze;
                bool breach = o.Kind == EdgeType.Breach, hole = o.Kind == EdgeType.Hole, window = o.Kind == EdgeType.InnerWindow;
                bool vault = m_Doors.IsVaultDoorway(doorway) || o.Kind == EdgeType.Lift, booth = doorway == Layout.BoothDoorway; // (the lift's portal, like the vault's ring: its own frame)
                bool lift = o.Kind == EdgeType.Lift;
                float clear = LevelMetrics.ClearWidth(lift ? LevelMetrics.LiftDoorWidth : vault ? LevelMetrics.VaultDoorWidth : booth ? LevelMetrics.VehicleDoorWidth
                    : o.Kind == EdgeType.Door && o.Width > 0.5f && o.Width < LevelMetrics.DoorWidth - 0.01f ? o.Width : LevelMetrics.OpeningWidth(o.Kind));
                float o0 = o.At - clear / 2f, o1 = o.At + clear / 2f;
                float sill = window ? LevelMetrics.InnerWindowSill : o.High ? LevelMetrics.HighVentSill : LevelMetrics.VentSill;
                float openH = vent ? sill + LevelMetrics.VentHeight
                    : window ? sill + LevelMetrics.InnerWindowHeight
                    : hole ? LevelMetrics.HoleHeight : LevelMetrics.DoorHeight;
                WallPiece(Art.WallBlock, a3 + d3 * from, a3 + d3 * o0, 0f, height);
                m_Faces.RecordFaces(a3 + d3 * from, a3 + d3 * o0, 0f, height, w.Exterior, inner, cornerA, false, jointA && cornerA == false && from <= t / 2f + 0.001f);
                if (vent || window)
                {
                    // the duct's floor: a sill of wall under the hole
                    WallPiece(Art.WallBlock, a3 + d3 * o0, a3 + d3 * o1, 0f, sill);
                    m_Faces.RecordFaces(a3 + d3 * o0, a3 + d3 * o1, 0f, sill, w.Exterior, inner, false, false);
                }
                // over a street door the facade runs on (the door's frame paints the inside): no trim-coloured lintel outside
                WallPiece(w.Exterior ? Art.WallBlock : Art.TrimBlock, a3 + d3 * o0, a3 + d3 * o1, openH, height);
                m_Faces.RecordFaces(a3 + d3 * o0, a3 + d3 * o1, openH, height, w.Exterior, inner, false, false);
                var mid = a3 + d3 * o.At;
                // a window between rooms has a sill like a vent and a frame of its own; breaches and holes are ruins, no door trim
                Shell.Openings.Add(new WallOpening { Center = mid, Along = d3, Width = clear, Height = openH, Vent = vent || window, Exterior = w.Exterior,
                    Squeeze = squeeze || breach || hole, Vault = vault, Floor = CurrentFloor, Doorway = doorway });
                // The vent frame and the exit sign are modelled along local X; turn them to the wall direction.
                var along = Quaternion.LookRotation(new Vector3(-d3.z, 0, d3.x));
                if (lift) m_Doors.PlaceLiftDoor(mid, d3, inner);
                else if (vent)
                {
                    // shut by its grille until someone works it loose (the grille knows its doorway)
                    var frame = Place(o.High && Art.HighVentFrame != null ? Art.HighVentFrame : Art.VentFrame, "VentFrame", mid, along);
                    if (frame.TryGetComponent<VentGrille>(out var grille)) grille.Configure(doorway);
                }
                else if (window) { if (Art.InnerWindowFrame != null) Place(Art.InnerWindowFrame, "InnerWindow", mid, along); }
                else if (breach || hole)
                {
                    // one of the ways it broke, by the house's seed; the plaster round it is wall (each room's own finish)
                    var prefab = breach ? Art.BreachFrame : Art.HoleFrame;
                    if (prefab != null && Place(prefab, breach ? "Breach" : "Hole", mid, along).TryGetComponent<RuinFrame>(out var ruin))
                        ruin.Show(LevelRandom.Mix(Layout.Seed, Salt.Ruins, Shell.Openings.Count), Shell.WallParts);
                }
                else if (w.Exterior)
                {
                    // the street door's +Z out of the house: its leaves swing outwards (the apartment block's: thick steel with an
                    // intercom, the shop's: steel, else glass leaves); a door-and-a-half's hinges on either jamb, by the house's seed
                    var outward = inner.Count > 0 ? -inner[0] : along * Vector3.forward;
                    var beyond = HousePlan.CellOf(new Vector2(mid.x + outward.x * 0.5f, mid.z + outward.z * 0.5f));
                    if (Plan.IsTerrace(CurrentFloor, beyond.x, beyond.y))
                    {
                        // a door out onto a roof terrace: the street door's kind, its leaves swinging out
                        m_Doors.OuterDoor(Place(Art.ExteriorDoor != null ? Art.ExteriorDoor : Art.AutoDoor, "TerraceDoor", mid, Quaternion.LookRotation(outward)));
                        from = o1;
                        cornerA = false;
                        continue;
                    }
                    if (CurrentFloor > Layout.Ground)
                    {
                        // a balcony's door (glazed leaves opening into the room) and the balcony outside
                        if (Art.WoodDoubleDoor != null) m_Doors.OuterDoor(Place(Art.WoodDoubleDoor, "BalconyDoor", mid, Quaternion.LookRotation(-outward)));
                        if (Art.Balcony != null) Place(Art.Balcony, "Balcony", mid + outward * (LevelMetrics.WallThickness / 2f), Quaternion.LookRotation(outward));
                        from = o1;
                        cornerA = false;
                        continue;
                    }
                    var street = DoorRules.StreetKind(Layout);
                    var prefab = street.HasValue ? Art.Door(street.Value, false) : Art.ExteriorDoor;
                    var go = Place(prefab != null ? prefab : Art.AutoDoor, "ExteriorDoor", mid, Quaternion.LookRotation(outward));
                    m_Doors.OuterDoor(go);
                    if (street.HasValue && go.TryGetComponent<AutoDoor>(out var exit) && (LevelRandom.Mix(Layout.Seed, Salt.StreetDoors, index * 31 + cut.opening) & 1) == 1)
                        exit.HingeRight();
                }
                else if (squeeze) { if (Art.SqueezeFrame != null) Place(Art.SqueezeFrame, "SqueezeFrame", mid, along); }
                else if (Art.ExitSign != null && !vault && CurrentFloor >= Layout.Ground && m_Doors.OnEscapeRoute(w)) Place(Art.ExitSign, "ExitSign", mid + d3 * (LampOver(doorway) ? 0.36f : 0f) + Vector3.up * (LevelMetrics.DoorHeight + 0.14f), along); // (beside the door's lock lamp; none in the basement)
                from = o1;
                cornerA = false;
            }
            WallPiece(Art.WallBlock, a3 + d3 * from, a3 + d3 * (len - t / 2f), 0f, height);
            m_Faces.RecordFaces(a3 + d3 * from, a3 + d3 * (len - t / 2f), 0f, height, w.Exterior, inner, cornerA, !jointB,
                jointA && from <= t / 2f + 0.001f, jointB);
        }

        /// <summary>The door in this doorway may have a lock lamp over it: it is locked, or opens to a key.</summary>
        bool LampOver(int doorway)
        {
            int door = Layout.AutoDoors.IndexOf(doorway);
            return door >= 0 && (Layout.LockedDoors.Contains(door) || Layout.KeyDoors.Exists(k => k.Door == door));
        }

        /// <summary>A wall block exactly from <paramref name="a"/> to <paramref name="b"/> (no overlap with neighbours), any direction.</summary>
        void WallPiece(GameObject prefab, Vector3 a, Vector3 b, float y0, float y1)
        {
            var len = (b - a).magnitude;
            if (len < 0.01f) return;
            const float t = LevelMetrics.WallThickness;
            var d = (b - a) / len;
            var centre = (a + b) / 2f + Vector3.up * ((y0 + y1) / 2f);
            if (Mathf.Abs(d.x) > 0.999f) Block(prefab, "Wall", centre, new Vector3(len, y1 - y0, t));
            else if (Mathf.Abs(d.z) > 0.999f) Block(prefab, "Wall", centre, new Vector3(t, y1 - y0, len));
            else Block(prefab, "Wall", centre, new Vector3(t, y1 - y0, len), Quaternion.LookRotation(d));
        }

        /// <summary>
        /// A railing on the edge of a gallery: an invisible waist-high collider the view and the light pass over, and bays of
        /// the house's railing look strung along it (posts and balusters, tubes, glass or a parapet — <see cref="StairLook"/>).
        /// </summary>
        void RailingPiece(Vector3 a, Vector3 b)
        {
            var len = (b - a).magnitude;
            if (len < 0.01f) return;
            var d = (b - a) / len;
            var centre = (a + b) / 2f + Vector3.up * (RailingHeight / 2f);
            var rot = Mathf.Abs(d.x) > 0.999f ? Quaternion.LookRotation(Vector3.right) : Mathf.Abs(d.z) > 0.999f ? Quaternion.identity : Quaternion.LookRotation(d);
            if (Art.RailingBay == null || Art.RailingBlock == null)
            {
                Block(Art.TrimBlock, "Railing", centre, new Vector3(RailingThickness, RailingHeight, len), rot);
                return;
            }
            Block(Art.RailingBlock, "Railing", centre, new Vector3(RailingThickness, RailingHeight, len), rot);
            int bays = Mathf.Max(1, Mathf.CeilToInt(len / 1.25f));
            var bayRot = Quaternion.LookRotation(Vector3.Cross(d, Vector3.up)); // local X along the railing
            int seed = LevelRandom.Mix(Layout.Seed, Salt.Railings, 7); // one look for every railing of the house
            for (int i = 0; i < bays; i++)
            {
                var go = Place(Art.RailingBay, "RailingBay", a + d * (len * (i + 0.5f) / bays), bayRot);
                go.transform.localScale = new Vector3(len / bays, 1f, 1f);
                if (go.TryGetComponent<StairLook>(out var look)) look.Configure(seed);
            }
        }

        const float RailingHeight = 1.05f, RailingThickness = 0.08f;

        /// <summary>
        /// Windows in the outer walls of every floor: the wall has a real hole there (<see cref="Wall"/>), the prefab
        /// frames it with glass you see the yard, the gas and the sky through (it blocks bodies, not sight), blinds inside.
        /// </summary>
        internal IEnumerable<bool> BuildFacade()
        {
            foreach (var (p, yaw, width) in LevelGeometry.WindowSpots(Layout))
            {
                Place(width < LevelMetrics.WindowWidth ? Art.WindowNarrow : Art.Window, "Window", p, Quaternion.Euler(0f, yaw, 0f));
                Shell.Windows.Add((p, yaw, width));
                if (FrameBudget.Over) yield return true;
            }
        }

        /// <summary>Where the windows cut every outer wall (before the walls are built).</summary>
        internal void CutWindows()
        {
            var l = Layout;
            m_WindowCuts.Clear();
            foreach (var cut in LevelGeometry.WindowCuts(l))
            {
                if (!m_WindowCuts.TryGetValue(cut.wall, out var cuts)) m_WindowCuts[cut.wall] = cuts = new List<(float, float)>();
                cuts.Add((cut.at, cut.width));
            }
        }
    }
}
