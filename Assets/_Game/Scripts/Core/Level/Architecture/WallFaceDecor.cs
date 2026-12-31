using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using static Stealth.Level.DecorGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// Along every wall face: baseboards, crowns, rails, panels, pipes and light strips, the wall finish quads with the
    /// windows cut out, the posts, and the bank vault's steel cladding.
    /// </summary>
    public static class WallFaceDecor
    {
        /// <summary>
        /// The walls' posts where no wall's finish covers them: the room's finish, its tiles, the skirting on the rest of each
        /// face (a pale bare strip stood at both ends of every angled wall).
        /// </summary>
        internal static IEnumerable<bool> PlanPosts(List<DecorPiece> list, LevelShell shell, StyleGeometry g, LevelLayout layout)
        {
            if (layout == null || layout.Plan == null) yield break;
            var none = new List<(float, float)>();
            foreach (var post in shell.Posts.ToArray())
            {
                yield return true;
                var room = DecorLooks.RoomOf(post, layout);
                if (room == null) continue;
                bool vault = room.Id == layout.VaultRoom;
                int k = vault ? -1 : g.RoomLooks != null && g.RoomLooks.Length > 0 ? g.RoomLookOf(DecorLooks.LookType(room, layout), DecorLooks.LookPick(room, layout)) : -1;
                foreach (var (a, b) in Around(0f, post.Length, Covered(post, shell)))
                {
                    if (vault) { PlanWallFinish(list, post, a, b, none, true); continue; }
                    var look = k >= 0 ? g.RoomLooks[k] : default;
                    bool tiled = k >= 0 && look.Lower != null;
                    if (g.Baseboard && !layout.InBasement(room) && !(tiled && FloorDecor.TilesToTheFloor(look.Lower)))
                        list.Add(new DecorPiece { Kind = g.Cove != null ? DecorKind.CoveBase : DecorKind.Baseboard, Position = post.At((a + b) / 2f), Rotation = Quaternion.LookRotation(post.Normal), Scale = new Vector3(b - a, 1f, 1f), Variant = CoveOf(room, layout, g) });
                    if (!g.Crown && post.Y1 >= LevelMetrics.WallHeight - 0.05f && FloorDecor.HangsInAGrid(DecorLooks.CeilingOver(post, layout, g)))
                        list.Add(new DecorPiece { Kind = DecorKind.CeilingEdge, Position = post.At((a + b) / 2f) + Vector3.up * LevelMetrics.WallHeight, Rotation = Quaternion.LookRotation(post.Normal), Scale = new Vector3(b - a, 1f, 1f) });
                    int upper = k >= 0 && look.Wall != null ? 1 + 2 * k : g.Wall != null ? 0 : -1;
                    float split = tiled ? look.LowerHeight : 0f;
                    if (tiled) PlanWallFinish(list, post, a, b, none, false, 0f, Mathf.Min(post.Y1, split), 2 + 2 * k);
                    if (upper >= 0 && post.Y1 > split) PlanWallFinish(list, post, a, b, none, false, split, post.Y1, upper);
                }
            }
        }

        /// <summary>The stretches of a post's face that the walls in the same plane dress already (metres from its A).</summary>
        internal static List<(float, float)> Covered(WallFace post, LevelShell shell)
        {
            var spans = new List<(float, float)>();
            var dir = post.Along;
            foreach (var f in shell.Walls)
            {
                if (f.Floor != post.Floor || f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f) continue;
                if (Vector3.Dot(f.Normal, post.Normal) < 0.999f) continue;
                var d = new Vector3(f.A.x - post.A.x, 0f, f.A.z - post.A.z);
                if (Mathf.Abs(Vector3.Dot(d, post.Normal)) > 0.02f) continue; // another plane
                var (u0, u1) = Reach(f);
                var a = f.A + f.Along * u0 - post.A;
                var b = f.A + f.Along * u1 - post.A;
                float p = Vector3.Dot(a, dir), q = Vector3.Dot(b, dir);
                if (p > q) (p, q) = (q, p);
                if (q > -0.01f && p < post.Length + 0.01f) spans.Add((p, q));
            }
            return spans;
        }

        /// <summary>The face looks into the bank vault (<see cref="LevelLayout.VaultRoom"/>).</summary>
        internal static bool InVault(WallFace f, LevelLayout layout)
        {
            if (layout == null || layout.VaultRoom < 0 || layout.Plan == null) return false;
            return DecorLooks.RoomOf(f, layout)?.Id == layout.VaultRoom;
        }

        /// <summary>
        /// A wall of the bank vault: steel cladding from floor to ceiling instead of the style's panels, trims and finish
        /// (real vaults are steel-lined boxes; the deposit boxes stand along them). No windows there.
        /// </summary>
        internal static void PlanVaultFace(List<DecorPiece> list, WallFace f)
        {
            float u0 = f.CornerA ? (f.StraightA ? -T / 2f : -T) : f.JointA ? -T / 2f : 0f;
            float u1 = f.Length + (f.CornerB ? (f.StraightB ? T / 2f : T) : f.JointB ? T / 2f : 0f);
            if (u1 - u0 < 0.05f) return;
            PlanWallFinish(list, f, u0, u1, new List<(float a, float b)>(), true);
        }

        /// <summary>
        /// Which floor a room's coved skirting is of (<see cref="DecorPiece.Variant"/> of a <see cref="DecorKind.CoveBase"/>):
        /// k + 1 the room's own floor (<see cref="StyleGeometry.RoomFloors"/>[k]), 0 the house's cove (pure).
        /// </summary>
        public static int CoveOf(PlanRoom room, LevelLayout layout, StyleGeometry g)
        {
            if (room == null || layout == null || g.Cove == null) return 0;
            int k = FloorDecor.FloorKindOf(room, layout, g);
            return k > 0 ? k : 0;
        }

        internal static void PlanFace(List<DecorPiece> list, WallFace f, LevelShell shell, StyleGeometry g, int lookIndex = -1, List<SwitchSpot> switches = null, Material ceiling = null, int cove = 0, bool bare = false,
            System.Func<float, HospitalUnit> stripe = null, List<(int floor, Rect area)> hung = null, List<RailRun> rails = null, LevelLayout layout = null)
        {
            var look = lookIndex >= 0 ? g.RoomLooks[lookIndex] : default;
            bool plain = lookIndex >= 0 && look.Plain, tiled = lookIndex >= 0 && look.Lower != null;
            var (u0, u1) = Reach(f);
            float len = u1 - u0;
            if (len < 0.05f) return;
            var rot = Quaternion.LookRotation(f.Normal);
            Vector3 At(float u, float y) => f.At(u) + Vector3.up * y;
            bool fullHeight = f.Y0 <= 0.001f;
            // the piece under a vent is only knee-high: what does not fit under the hole stays off it
            bool toTop = f.Y1 >= LevelMetrics.WallHeight - 0.05f;
            var holes = fullHeight ? WindowHoles(f, shell) : new List<(float, float)>();
            // the low runs (baseboard, panels, chair rail) stop where a doorway's trim starts instead of poking through it
            var low = Around(u0, u1, TrimSpans(f, shell, g));

            void Run(DecorKind kind, float y, float a, float b)
            {
                list.Add(new DecorPiece { Kind = kind, Position = At((a + b) / 2f, y), Rotation = rot, Scale = new Vector3(b - a, 1f, 1f) });
            }

            // a rail stops short of a light switch whose plate sits at its height (and leaves no stub between it and the door)
            void Rail(float y)
            {
                var across = SwitchSpans(f, switches, y);
                foreach (var (a, b) in low)
                {
                    if (across.Count == 0) { Run(DecorKind.Rail, y, a, b); continue; }
                    foreach (var (c, d) in Around(a, b, across))
                        if (d - c >= RailStub || (c <= a + 0.001f && d >= b - 0.001f)) Run(DecorKind.Rail, y, c, d);
                }
            }

            // under a vent the panels must clear its bottom flange too
            bool wainscot = !plain && fullHeight && g.WainscotHeight > 0f && f.Y1 >= g.WainscotHeight + (toTop ? 0.02f : FrameReach);
            if (fullHeight && g.Baseboard && !bare && !wainscot && !(tiled && FloorDecor.TilesToTheFloor(look.Lower)) && f.Y1 >= 0.2f)
                foreach (var (a, b) in low)
                    if (g.Cove != null) list.Add(new DecorPiece { Kind = DecorKind.CoveBase, Position = At((a + b) / 2f, 0f), Rotation = rot, Scale = new Vector3(b - a, 1f, 1f), Variant = cove });
                    else Run(DecorKind.Baseboard, 0f, a, b);
            if (g.Crown && toTop) Run(DecorKind.Crown, LevelMetrics.WallHeight, u0, u1);
            else if (toTop && FloorDecor.HangsInAGrid(ceiling)) Run(DecorKind.CeilingEdge, LevelMetrics.WallHeight, u0, u1);
            if (!plain && fullHeight && g.RailHeight > 0f && f.Y1 >= g.RailHeight + 0.1f) Rail(g.RailHeight);
            // tiles (padding) up to some height: a cap rail along their top edge
            if (tiled && fullHeight && f.Y1 >= look.LowerHeight + 0.1f)
            {
                if (rails != null) HandrailRuns(rails, f, u0, u1, low, look.LowerHeight, hung, layout); // (hung when the whole wall is known: PlanHandrails)
                else Rail(look.LowerHeight);
            }
            if (wainscot)
                foreach (var (a, b) in low)
                {
                    int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 1.1f));
                    float w = (b - a) / n;
                    for (int i = 0; i < n; i++)
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.Wainscot, Position = At(a + w * (i + 0.5f), 0f), Rotation = rot,
                            Scale = new Vector3(w, g.WainscotHeight, 1f),
                        });
                }
            if (g.Pipes && f.Y0 < 2.5f && toTop)
            {
                // before a lamp or a panel over a doorway they turn up into the ceiling, and come down past it
                foreach (var (a, b) in Around(u0, u1, SignSpans(f, shell)))
                {
                    bool bendA = a > u0 + 0.01f, bendB = b < u1 - 0.01f;
                    Run(DecorKind.Pipes, 0f, a, b);
                    for (float u = a + (bendA ? 0.3f : 0.6f); u < b - 0.2f; u += 1.5f)
                        list.Add(new DecorPiece { Kind = DecorKind.PipeClamp, Position = At(u, 0f), Rotation = rot, Scale = Vector3.one });
                    // (the kit's bend ends a run towards +X; turned to the other end it is mirrored. The face's own +X may run against A → B.)
                    float way = Vector3.Dot(rot * Vector3.right, f.Along) > 0f ? 1f : -1f;
                    if (bendB) list.Add(new DecorPiece { Kind = DecorKind.PipeBend, Position = At(b, 0f), Rotation = rot, Scale = new Vector3(way, 1f, 1f) });
                    if (bendA) list.Add(new DecorPiece { Kind = DecorKind.PipeBend, Position = At(a, 0f), Rotation = rot, Scale = new Vector3(-way, 1f, 1f) });
                }
            }
            if (fullHeight && toTop && g.StripSpacing > 0f)
            {
                int n = Mathf.FloorToInt((len - 0.8f) / g.StripSpacing);
                for (int i = 0; i <= n; i++)
                {
                    float u = (u0 + u1) / 2f + (i - n / 2f) * g.StripSpacing;
                    // clear of the face ends; an end at a doorway keeps the strip (half a metre each way) off the opening
                    if (u < u0 + (f.CornerA ? 0.4f : 0.6f) || u > u1 - (f.CornerB ? 0.4f : 0.6f) || Inside(holes, u, 0.1f)) continue;
                    list.Add(new DecorPiece
                    {
                        Kind = DecorKind.Strip, Position = At(u, 0.1f), Rotation = rot,
                        Scale = new Vector3(1f, LevelMetrics.WallHeight - 0.2f, 1f),
                    });
                }
            }
            if (lookIndex < 0)
            {
                if (g.Wall != null) PlanWallFinish(list, f, u0, u1, holes);
                return;
            }
            // the room's own walls: the lower band, then the wall above it (the room's finish, or the style's)
            int upper = look.Wall != null ? 1 + 2 * lookIndex : g.Wall != null ? 0 : -1;
            float split = tiled ? look.LowerHeight : f.Y0;
            if (tiled && f.Y0 < split) PlanWallFinish(list, f, u0, u1, holes, false, f.Y0, Mathf.Min(f.Y1, split), 2 + 2 * lookIndex);
            if (upper < 0 || f.Y1 <= split) return;
            float from = split + StripeFrom, to = split + StripeTo;
            if (stripe == null || !tiled || f.Y0 > split || f.Y1 < to)
            {
                PlanWallFinish(list, f, u0, u1, holes, false, Mathf.Max(f.Y0, split), f.Y1, upper);
                return;
            }
            // a hospital corridor: a stripe over its handrail, stretch by stretch the colour of the department its rooms
            // belong to (Wayfinding); the walls themselves are the house's (they were painted by the department to the rail,
            // and a corridor went green, violet and orange: user, 2026-12-29)
            PlanWallFinish(list, f, u0, u1, holes, false, split, from, upper);
            foreach (var (a, b, unit) in Wayfinding.Runs(stripe, u0, u1)) PlanWallFinish(list, f, a, b, holes, false, from, to, upper, unit);
            PlanWallFinish(list, f, u0, u1, holes, false, to, f.Y1, upper);
        }

        /// <summary>A stretch of a corridor's wall a handrail can hang on: along the way it is modelled (its +X), from A to B; how far its rail keeps off each end (0: it runs on there).</summary>
        internal struct RailRun
        {
            public int Floor { get; init; }
            public Vector3 Normal { get; init; }
            /// <summary>A point of the wall's face at the rail's height, and the wall's plane.</summary>
            public Vector3 On { get; init; }
            public float A, B, OffA, OffB;
        }

        /// <summary>Where a handrail can hang on a face: between its doorways and whatever hangs on it, and not inside a wall that meets it.</summary>
        static void HandrailRuns(List<RailRun> runs, WallFace f, float u0, float u1, List<(float a, float b)> low, float y, List<(int floor, Rect area)> hung, LevelLayout layout)
        {
            var right = Quaternion.LookRotation(f.Normal) * Vector3.right;
            // at an inner corner the other wall's face stands at the end of this one (the post of either is behind it):
            // the room does not go on past the post there
            float lo = f.CornerA && !GoesOn(f, -T / 2f - 0.1f, layout) ? 0f : u0, hi = f.CornerB && !GoesOn(f, f.Length + T / 2f + 0.1f, layout) ? f.Length : u1;
            float OffFace(bool joint, bool corner) => joint ? 0f : corner ? HandrailOffCorner : HandrailOffDoor;
            var things = HungSpans(f, hung);
            foreach (var (s, e) in low)
                foreach (var (from, to) in Around(s, e, things))
                {
                    float a = Mathf.Max(from, lo), b = Mathf.Min(to, hi);
                    if (b - a < 0.02f) continue;
                    float offA = from <= u0 + 0.001f || a > from ? OffFace(f.JointA, f.CornerA) : HandrailOff;
                    float offB = to >= u1 - 0.001f || b < to ? OffFace(f.JointB, f.CornerB) : HandrailOff;
                    float ra = Vector3.Dot(f.At(a), right), rb = Vector3.Dot(f.At(b), right);
                    if (ra > rb) (ra, rb, offA, offB) = (rb, ra, offB, offA);
                    runs.Add(new RailRun { Floor = f.Floor, Normal = f.Normal, On = f.At(a) + Vector3.up * y, A = ra, B = rb, OffA = offA, OffB = offB });
                }
        }

        /// <summary>The room a face looks into is still before its plane at <paramref name="u"/>, past the face's end (at an inner corner another wall stands there).</summary>
        static bool GoesOn(WallFace f, float u, LevelLayout layout)
        {
            if (layout == null || layout.Plan == null) return true;
            var p = f.At(u) + f.Normal * 0.4f;
            return layout.Plan.SpaceAt(f.Floor, new Vector2(p.x, p.z)) == f.Room;
        }

        /// <summary>
        /// The guards over the outside corners of a hospital's passages, where every trolley and bed turns: rigid vinyl or steel
        /// in the house's rail's finish, from the coved skirting up past the stripe. One a corner, whichever of its faces is
        /// met first; not beside a doorway (its frame guards that edge) and not on a bent wall's shallow joints.
        /// </summary>
        internal static IEnumerable<bool> PlanCornerGuards(List<DecorPiece> list, LevelShell shell, LevelLayout layout)
        {
            var done = new HashSet<(int, int, int)>();
            foreach (var f in shell.Walls.ToArray())
            {
                yield return true;
                bool Filled(Vector3 at)
                {
                    foreach (var w in shell.Walls)
                    {
                        if (w.Floor != f.Floor) continue;
                        var d = at - w.A;
                        float along = Vector3.Dot(d, w.Along);
                        if (along > -T / 2f && along < w.Length + T / 2f && Mathf.Abs(Vector3.Dot(d, w.Normal)) < T / 2f) return true;
                    }
                    return false;
                }

                if (f.Y0 > 0.001f || f.Y1 < GuardTop || layout.Plan == null) continue;
                if (DecorLooks.RoomOf(f, layout)?.Type is not (RoomType.Corridor or RoomType.Lobby or RoomType.NurseStation)) continue;
                var (u0, u1) = Reach(f);
                if (f.CornerA && !f.StraightA) At(u0, 1f);
                if (f.CornerB && !f.StraightB) At(u1, -1f);

                void At(float u, float into)
                {
                    var corner = f.At(u);
                    // an outside corner: of the four quarters round it only the wall's own is filled — no other wall, nor the
                    // lintel of a doorway beside it (a corner need not have the same room past it: a corridor opens into a lounge)
                    Vector3 past = f.Along * (-into * 0.12f), front = f.Normal * 0.12f;
                    if (Filled(corner + front - past) || Filled(corner + front + past) || Filled(corner - front + past)) return;
                    if (!done.Add((f.Floor, Mathf.RoundToInt(corner.x * 20f), Mathf.RoundToInt(corner.z * 20f)))) return;
                    var rot = Quaternion.LookRotation(f.Normal);
                    list.Add(new DecorPiece
                    {
                        Kind = DecorKind.CornerGuard, Position = corner + Vector3.up * GuardFoot, Rotation = rot,
                        Scale = new Vector3(Mathf.Sign(Vector3.Dot(f.Along * into, rot * Vector3.right)), 1f, 1f),
                    });
                }
            }
        }

        /// <summary>
        /// The corridors' handrails: the runs of one wall joined where it goes on (its pieces at a window or at another wall's
        /// post behind it, and at the entrance of a hidden room: a break in the rail there gave the false wall away), each end
        /// turned back to the wall.
        /// </summary>
        internal static void PlanHandrails(List<DecorPiece> list, List<RailRun> runs)
        {
            runs.Sort((x, y) => x.A.CompareTo(y.A));
            var done = new bool[runs.Count];
            for (int i = 0; i < runs.Count; i++)
            {
                if (done[i]) continue;
                var run = runs[i];
                for (int k = i + 1; k < runs.Count; k++)
                {
                    var next = runs[k];
                    if (next.A > run.B + 0.02f) break;
                    if (done[k] || next.Floor != run.Floor || Vector3.Dot(next.Normal, run.Normal) < 0.9999f || Mathf.Abs(Vector3.Dot(next.On - run.On, run.Normal)) > 0.01f
                        || Mathf.Abs(next.On.y - run.On.y) > 0.01f) continue;
                    done[k] = true;
                    if (next.B > run.B) (run.B, run.OffB) = (next.B, next.OffB);
                }
                var rot = Quaternion.LookRotation(run.Normal);
                var right = rot * Vector3.right;
                float from = run.A + (run.OffA > 0f ? run.OffA + HandrailTurn : 0f), to = run.B - (run.OffB > 0f ? run.OffB + HandrailTurn : 0f);
                if (to - from < (run.OffA > 0f && run.OffB > 0f ? HandrailLeast : 0.02f)) continue;
                Vector3 At(float s) => run.On + right * (s - Vector3.Dot(run.On, right));
                list.Add(new DecorPiece { Kind = DecorKind.Handrail, Position = At((from + to) / 2f), Rotation = rot, Scale = new Vector3(to - from, 1f, 1f) });
                // (the kit's end finishes a run towards its +X; mirrored for the other)
                if (run.OffA > 0f) list.Add(new DecorPiece { Kind = DecorKind.HandrailEnd, Position = At(from), Rotation = rot, Scale = new Vector3(-1f, 1f, 1f) });
                if (run.OffB > 0f) list.Add(new DecorPiece { Kind = DecorKind.HandrailEnd, Position = At(to), Rotation = rot, Scale = Vector3.one });
            }
        }

        /// <summary>
        /// What hangs on the walls low enough for a corridor's handrail to run into: cabinets and boards (a hand gel dispenser
        /// hangs over it), the electric panels, the vault's consoles, the live floor's boxes.
        /// </summary>
        internal static List<(int floor, Rect area)> HandrailBreaks(LevelShell shell, LevelLayout layout)
        {
            var list = new List<(int, Rect)>();
            foreach (var p in shell.Props)
                if (PropFootprints.OnWall.Contains(p.Kind) && p.Kind != PropKind.HandSanitizer) list.Add((p.Floor, p.Area));
            if (layout == null) return list;
            void Spot(Vector3 at, float half) => list.Add((LevelLayout.FloorOf(at.y), new Rect(at.x - half, at.z - half, 2f * half, 2f * half)));
            foreach (var (at, _) in UtilityPlan.PanelSpots(layout, shell)) Spot(at, 0.36f);
            foreach (var c in layout.VaultConsoles) Spot(c.position, 0.6f);
            foreach (var spawn in layout.RobotSpawns) if (spawn.Kind == RobotKind.LiveFloor) Spot(spawn.Position, LiveFloorPlan.BoxHalf + 0.06f);
            return list;
        }

        internal static void PlanWallFinish(List<DecorPiece> list, WallFace f, float u0, float u1, List<(float a, float b)> holes, bool vault = false,
            float yLo = float.NaN, float yHi = float.NaN, int variant = 0, HospitalUnit unit = HospitalUnit.None)
        {
            if (float.IsNaN(yLo)) yLo = f.Y0;
            if (float.IsNaN(yHi)) yHi = f.Y1;
            void Rect(float a, float b, float y0, float y1)
            {
                if (b - a < 0.02f || y1 - y0 < 0.02f) return;
                // at the face's ends the quad runs on by its lift: at an outer corner (a pillar, a doorway's edge) the two
                // finishes, each 6 mm off its face, left the block's bare edge between them — a thin white line down a pillar
                // (2026-12-04 play); at an inner corner the extra goes into the other finish, unseen
                if (a <= 0.001f) a -= FinishLift;
                if (b >= f.Length - 0.001f) b += FinishLift;
                var c = f.At((a + b) / 2f) + f.Normal * FinishLift + Vector3.up * ((y0 + y1) / 2f);
                // the texture follows the world along the quad's own x axis, so neighbouring pieces line up
                var right = Vector3.Cross(Vector3.up, -f.Normal);
                float worldU = Vector3.Dot(c, right) - (b - a) / 2f;
                list.Add(new DecorPiece
                {
                    Kind = DecorKind.WallFinish, Position = c, Rotation = Quaternion.LookRotation(-f.Normal), Vault = vault, Variant = variant, Unit = unit,
                    Scale = new Vector3(b - a, y1 - y0, 1f), Surface = new Vector4(b - a, y1 - y0, worldU, y0),
                });
            }
            float cur = u0;
            foreach (var (a, b) in holes)
            {
                float ha = Mathf.Max(a, u0), hb = Mathf.Min(b, u1);
                if (hb <= ha) continue;
                Rect(cur, ha, yLo, yHi);
                Rect(ha, hb, yLo, Mathf.Min(yHi, WindowBottom));
                Rect(ha, hb, Mathf.Max(yLo, WindowTop), yHi);
                cur = hb;
            }
            Rect(cur, u1, yLo, yHi);
        }

        /// <summary>
        /// The wall finish of the room on one side of a doorway (probed <paramref name="into"/> it): the variant of its wall
        /// (<see cref="DecorPiece.Variant"/>: 0 the style's, 1 + 2k a room look's, −1 none), of its lower band (−1 none) and
        /// the band's top.
        /// </summary>
        internal static (int upper, int lower, float split) SideFinish(WallOpening o, Vector3 into, StyleGeometry g, LevelLayout layout) =>
            FinishInto(o.Center, into, g, layout);

        /// <summary>The same for any spot of a wall (on the floor, in the wall's middle).</summary>
        public static (int upper, int lower, float split) FinishInto(Vector3 at, Vector3 into, StyleGeometry g, LevelLayout layout)
        {
            int k = -1;
            if (layout != null && layout.Plan != null && g.RoomLooks != null && g.RoomLooks.Length > 0)
            {
                var room = layout.Plan.RoomAt(at + into * 0.5f + Vector3.up * 0.5f);
                if (room != null) k = g.RoomLookOf(DecorLooks.LookType(room, layout), DecorLooks.LookPick(room, layout));
            }
            if (k < 0) return (g.Wall != null ? 0 : -1, -1, 0f);
            var look = g.RoomLooks[k];
            int upper = look.Wall != null ? 1 + 2 * k : g.Wall != null ? 0 : -1;
            return look.Lower != null ? (upper, 2 + 2 * k, look.LowerHeight) : (upper, -1, 0f);
        }
    }
}
