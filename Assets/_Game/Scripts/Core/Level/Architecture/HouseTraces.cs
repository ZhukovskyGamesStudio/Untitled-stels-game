using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using static Stealth.Level.DecorGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The marks years of use left on a lived-in house (pure, by its seed; user, 2026-12-30: dirt, cracks and signs of
    /// people), each where its cause is: trolleys scuff a corridor's walls at their bumpers' height, plaster cracks from the
    /// corner of a doorway, water comes through a ceiling under a wet room and runs down the wall to a dried puddle, hands
    /// grease the wall round a switch, sheets lie where papers were kept. How many — <see cref="StyleGeometry.Traces"/>, more in
    /// a poor hospital than in a kept one, and one room more than another. Every wall and every room rolls its own stream and
    /// asks nothing of the others: a wall broken in play moves no mark but its own, and the order the walls come in (it
    /// differs between peers after a breach) changes nothing. Pictures — <see cref="TraceAtlas"/>.
    /// </summary>
    public static class HouseTraces
    {
        /// <summary>
        /// How far the marks lie off the wall, the floor and the ceiling's face: over the finishes (6–8 mm) and a doorway's
        /// strip, under a switch's plate (12 mm) and the thinnest sign — the wall is dirty, not what hangs on it.
        /// </summary>
        internal const float WallLift = 0.0085f, FloorLift = 0.017f, CeilingLift = 0.004f;

        /// <summary>A kept hospital's marks and a poor one's, as a share of what the style asks.</summary>
        internal const float KeptShare = 0.6f, PoorShare = 1.25f;

        /// <summary>A hatch's frame and lid reach this far past its well.</summary>
        internal const float WellFrame = 0.2f;

        /// <summary>The skirting's top: nothing on a wall starts under it.</summary>
        const float Foot = 0.11f;

        /// <summary>Whether this hospital is one that looks after itself (as its signs say: <see cref="SignWear"/>).</summary>
        static bool Kept(LevelLayout l) => HospitalNames.StyleOf(l.Seed) == NameStyle.Plate;

        /// <summary>How much goes through a room: trolleys, beds, feet.</summary>
        internal static float Traffic(RoomType t) => t switch
        {
            RoomType.Corridor or RoomType.Lobby or RoomType.Hall => 1f,
            RoomType.Ward or RoomType.Operating or RoomType.Imaging or RoomType.IntensiveCare or RoomType.Infirmary or RoomType.NurseStation or RoomType.Morgue => 0.45f,
            RoomType.Storage or RoomType.CleanUtility or RoomType.DirtyUtility or RoomType.Kitchen or RoomType.Pharmacy or RoomType.Lab => 0.35f,
            _ => 0.15f,
        };

        /// <summary>Sheets of paper to be expected on a room's floor.</summary>
        static float Papers(PlanRoom r) => r.Type switch
        {
            RoomType.Archive => 5f,
            RoomType.NurseStation or RoomType.Lobby => 2.5f,
            RoomType.Office => 2f,
            RoomType.Corridor => r.Area * 0.02f,
            RoomType.Lab or RoomType.Infirmary or RoomType.Storage => 1f,
            RoomType.Ward => 0.6f,
            _ => 0f,
        };

        internal static IEnumerable<bool> Plan(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            if (g.Traces <= 0f || layout.Plan == null) return System.Array.Empty<bool>();
            return new Planner(list, shell, layout, g).Run();
        }

        /// <summary>A paint that cracks, chips and takes a stain; not tiles, panels or sheet.</summary>
        internal static bool Paint(Material m)
        {
            if (m == null) return false;
            string n = m.name;
            foreach (string hard in new[] { "Tile", "Subway", "Mosaic", "Theatre", "Panel", "Wood", "Guard", "Padding", "Block", "Steel" }) if (n.Contains(hard)) return false;
            return true;
        }

        /// <summary>One house being marked.</summary>
        sealed class Planner
        {
            readonly List<DecorPiece> m_List;
            readonly LevelShell m_Shell;
            readonly LevelLayout m_Layout;
            readonly StyleGeometry m_G;
            readonly float m_House;
            readonly bool m_Poor;
            /// <summary>What hangs on the walls or stands tall at them; what stands tall alone (a mark by the floor passes under a plate).</summary>
            readonly List<(int floor, Rect area)>[] m_Mounted, m_Tall;
            /// <summary>Pictures, signs and grilles on the walls.</summary>
            readonly List<DecorPiece>[] m_Things;
            /// <summary>The doorways people go through (<see cref="Doorway"/>). All of these a storey at a time: the decor is planned again in the middle of play, when a wall breaks.</summary>
            readonly List<WallOpening>[] m_Doorways;
            /// <summary>The wells in the floors (the hatches' shafts, the ladder's), with the frame round each.</summary>
            readonly List<(int floor, Rect area)> m_Wells = new();

            internal Planner(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
            {
                (m_List, m_Shell, m_Layout, m_G) = (list, shell, layout, g);
                m_Poor = !Kept(layout);
                m_House = g.Traces * (m_Poor ? PoorShare : KeptShare);
                (m_Mounted, m_Tall, m_Things, m_Doorways) = (Storeys<(int, Rect)>(), Storeys<(int, Rect)>(), Storeys<DecorPiece>(), Storeys<WallOpening>());
                foreach (var (floor, area) in WallThingDecor.Mounted(shell, layout)) On(m_Mounted, floor)?.Add((floor, area));
                foreach (var p in shell.Props) if (PropFootprints.Tall.Contains(p.Kind)) On(m_Tall, p.Floor)?.Add((p.Floor, p.Area));
                foreach (var s in layout.Stairs) On(m_Tall, s.Floor)?.Add((s.Floor, StairHoles.StairArea(s, 0.2f)));
                foreach (var p in list) if (p.Kind == DecorKind.WallThing) On(m_Things, LevelLayout.FloorOf(p.Position.y))?.Add(p);
                foreach (var o in shell.Openings) if (Doorway(o)) On(m_Doorways, o.Floor)?.Add(o);
                void Well(int floor, Rect r) => m_Wells.Add((floor, Rect.MinMaxRect(r.xMin - WellFrame, r.yMin - WellFrame, r.xMax + WellFrame, r.yMax + WellFrame)));
                foreach (var h in layout.ShaftHoles) Well(0, h);
                if (layout.SealedRoom >= 0) Well(layout.Plan.Rooms[layout.SealedRoom].Floor + 1, layout.SealedHole);
            }

            List<T>[] Storeys<T>()
            {
                var all = new List<T>[m_Layout.Floors];
                for (int f = 0; f < all.Length; f++) all[f] = new List<T>();
                return all;
            }

            static List<T> On<T>(List<T>[] storeys, int floor) => floor >= 0 && floor < storeys.Length ? storeys[floor] : null;

            internal IEnumerable<bool> Run()
            {
                yield return true;
                foreach (var f in m_Shell.Walls.ToArray())
                {
                    yield return true;
                    // (whole walls only: a lintel, the wall under a crawl way; the vault is clean steel)
                    if (f.Floor < 0 || f.Floor >= m_Layout.Floors || f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f || f.Length < 0.6f || WallFaceDecor.InVault(f, m_Layout)) continue;
                    var room = DecorLooks.RoomOf(f, m_Layout);
                    if (!Marked(room)) continue;
                    OnFace(f, room);
                    Leak(f, room);
                }
                var faces = Storeys<WallFace>();
                foreach (var f in m_Shell.Walls) if (f.Y0 <= 0.001f) On(faces, f.Floor)?.Add(f);
                yield return true;
                foreach (var s in UtilityPlan.SwitchSpots(m_Layout, m_Shell)) OnSwitch(s, On(faces, LevelLayout.FloorOf(s.Position.y)));
                foreach (var room in m_Layout.Plan.Rooms)
                {
                    yield return true;
                    if (Marked(room)) InRoom(room);
                }
                foreach (var o in m_Shell.Openings.ToArray())
                {
                    yield return true;
                    AtDoor(o);
                }
            }

            /// <summary>A dead room has its ruin (<see cref="RuinDecor.PlanDead"/>), the vault is kept clean, the plant floors are bare as they are.</summary>
            bool Marked(PlanRoom r) => r != null && r.Id != m_Layout.VaultRoom && !m_Layout.InBasement(r) && (m_Layout.Zones == null || m_Layout.ZoneOf(r.Id) != DangerZone.Dead);

            System.Random Stream(int kind, Vector3 at) => Stream(kind, LevelRandom.Mix(Mathf.RoundToInt(at.x * 20f), Mathf.RoundToInt(at.y * 20f), Mathf.RoundToInt(at.z * 20f)));

            System.Random Stream(int kind, int which) => new(LevelRandom.Mix(m_Layout.Seed, Salt.Traces + kind, which));

            /// <summary>One room is in a worse state than the next: half to one and a half of the house's.</summary>
            float Share(PlanRoom r) => m_House * Stream(0, r.Id).Range(0.5f, 1.5f);

            /// <summary>The room look's band and paint: from where up the wall is paint, or −1 where none of it is.</summary>
            float PaintFrom(PlanRoom room)
            {
                int k = m_G.RoomLooks == null ? -1 : m_G.RoomLookOf(DecorLooks.LookType(room, m_Layout), DecorLooks.LookPick(room, m_Layout));
                var upper = k >= 0 && m_G.RoomLooks[k].Wall != null ? m_G.RoomLooks[k].Wall : m_G.Wall;
                if (!Paint(upper)) return -1f;
                if (k < 0 || m_G.RoomLooks[k].Lower == null || Paint(m_G.RoomLooks[k].Lower)) return Foot;
                return m_G.RoomLooks[k].LowerHeight + (room.Type == RoomType.Corridor ? StripeTo : 0.05f);
            }

            // ------------------------------------------------------------ walls

            /// <summary>A mark made to fit a wall exactly is not refused for the last digit.</summary>
            const float Slack = 0.001f;

            /// <summary>
            /// A mark on a face with its middle at <paramref name="u"/> along it, <paramref name="yc"/> over the floor; false:
            /// it does not fit there — past the wall's end, over a window, under what hangs there.
            /// </summary>
            bool OnWall(WallFace f, TraceMark mark, int roll, float u, float yc, float scale, bool mirrored = false, bool overThings = false)
            {
                var size = TraceAtlas.Size(mark) * scale;
                float half = size.x / 2f;
                if (u - half < -Slack || u + half > f.Length + Slack || yc - size.y / 2f < 0f || yc + size.y / 2f > LevelMetrics.WallHeight) return false;
                if (f.Exterior && yc + size.y / 2f > WindowBottom && Inside(HolesOf(f), u, half)) return false;
                var rot = Quaternion.LookRotation(-f.Normal);
                var piece = new DecorPiece
                {
                    Kind = DecorKind.Trace, Variant = TraceAtlas.CellOf(mark, roll), Mirrored = mirrored, Rotation = rot,
                    Position = f.At(u) + f.Normal * WallLift + Vector3.up * yc, Scale = new Vector3(size.x, size.y, 1f),
                };
                if (!overThings && (WallThingDecor.CoversMounted(piece, f, (yc + size.y / 2f < LowTop ? m_Tall : m_Mounted)[f.Floor]) || OverThing(f, u, half, yc, size.y / 2f))) return false;
                m_List.Add(piece);
                return true;
            }

            /// <summary>The windows and doorways of the outer wall being marked, worked out once.</summary>
            List<(float, float)> HolesOf(WallFace f)
            {
                if (m_Holes == null || f.A != m_HolesOf.A || f.B != m_HolesOf.B || f.Normal != m_HolesOf.Normal) (m_Holes, m_HolesOf) = (WindowHoles(f, m_Shell), f);
                return m_Holes;
            }
            List<(float, float)> m_Holes;
            WallFace m_HolesOf;

            /// <summary>Under this height only what stands on the floor is in a mark's way: switches, plates and boxes hang over it.</summary>
            const float LowTop = 0.92f;

            bool OverThing(WallFace f, float u, float half, float yc, float high)
            {
                foreach (var p in m_Things[f.Floor])
                {
                    if (Vector3.Dot(p.Rotation * Vector3.forward, f.Normal) < 0.99f) continue;
                    var d = p.Position - f.A;
                    if (Mathf.Abs(Vector3.Dot(new Vector3(d.x, 0f, d.z), f.Normal) - T / 2f) > 0.05f) continue;
                    var size = WallThings.Size((WallThing)p.Variant);
                    if (Mathf.Abs(Vector3.Dot(d, f.Along) - u) < half + size.x / 2f + 0.03f && Mathf.Abs(d.y - yc) < high + size.y / 2f + 0.03f) return true;
                }
                return false;
            }

            /// <summary>Whether the picture's right is the way the face runs.</summary>
            static bool RunsRight(WallFace f) => Vector3.Dot(Quaternion.LookRotation(-f.Normal) * Vector3.right, f.Along) > 0f;

            void OnFace(WallFace f, PlanRoom room)
            {
                var rng = Stream(1, (f.A + f.B) / 2f + f.Normal * 0.2f);
                float share = Share(room), traffic = Traffic(room.Type), length = f.Length, paint = PaintFrom(room);
                bool passage = traffic >= 1f;
                float At() => rng.Range(0f, length);
                bool Half() => rng.Next(2) == 0;

                // the bumpers of trolleys, beds, wheelchairs
                for (int i = Count(rng, length * 0.45f * traffic * share); i > 0; i--)
                    OnWall(f, TraceMark.Scuff, rng.Next(64), At(), 0.24f + 0.18f * rng.Next(4) + rng.Range(-0.03f, 0.03f), rng.Range(0.65f, 1.1f), Half());
                for (int i = Count(rng, length * 0.28f * traffic * share); i > 0; i--)
                    OnWall(f, TraceMark.Heel, rng.Next(64), At(), Foot + rng.Range(0.1f, 0.16f), rng.Range(0.8f, 1.1f), Half());

                var jambs = Jambs(f);
                Cracks(f, jambs, rng, share, paint);
                if (paint >= 0f)
                {
                    float low = Mathf.Max(paint, 0.35f);
                    // a pole or a trolley's corner took the paint off, mostly by a doorway
                    for (int i = Count(rng, length * (jambs.Count > 0 ? 0.08f : 0.024f) * Mathf.Max(0.3f, traffic) * share); i > 0; i--)
                    {
                        // (only by a true doorway: chips at the end of a wall that runs on would show a hidden room's false wall)
                        bool end = rng.Value() < 0.7f && jambs.Count > 0;
                        float u = At(), by = rng.Range(0.25f, 0.5f);
                        if (end)
                        {
                            var (edge, _, ahead) = jambs[rng.Next(jambs.Count)];
                            u = ahead ? edge + by : edge - by;
                        }
                        OnWall(f, TraceMark.Chip, rng.Next(64), u, low + rng.Range(0.14f, 0.4f), rng.Range(0.5f, 1f), Half());
                    }
                    // the ground's damp climbs an outer wall nobody lined
                    if (f.Exterior && m_Poor && room.Floor == m_Layout.Ground && paint <= Foot)
                        for (int i = Count(rng, length * 0.15f * share); i > 0; i--) OnWall(f, TraceMark.Damp, rng.Next(64), At(), Foot + 0.45f, 1f, Half());
                }

                var taken = new List<(float a, float b)>();
                float eye = Mathf.Max(1.5f, (paint >= 0f ? paint : 0f) + 0.24f);
                void Hung(TraceMark mark, float expected, float y, float scale)
                {
                    for (int i = Count(rng, expected); i > 0; i--)
                    {
                        float u = At(), at = y + rng.Range(-0.05f, 0.08f);
                        float half = TraceAtlas.Size(mark).x * scale / 2f;
                        int roll = rng.Next(64);
                        if (!Inside(taken, u, half + 0.06f) && OnWall(f, mark, roll, u, at, scale)) taken.Add((u - half, u + half));
                    }
                }
                // where a notice hung
                if (passage || room.Type is RoomType.Office or RoomType.Infirmary or RoomType.NurseStation or RoomType.Lounge) Hung(TraceMark.Ghost, length * 0.05f * share, eye, 1f);
                if (room.Post == RoomPost.Paediatrician) Hung(TraceMark.Drawing, length * 0.2f, Mathf.Max(1.35f, eye - 0.1f), 1f);
                else if (room.Type == RoomType.Ward) Hung(TraceMark.Drawing, length * 0.015f, Mathf.Max(1.35f, eye - 0.1f), 1f);
                if (m_Poor && paint >= 0f && room.Type == RoomType.Ward) Hung(TraceMark.Tally, length * 0.006f * share, Mathf.Max(1.3f, paint + 0.24f), 1f);
                if (m_Poor && passage) Hung(TraceMark.Hand, length * 0.004f * share, 1.32f, 1f);

                // floors along the wall: wheels in the passages, dust where nobody comes
                if (traffic >= 0.45f)
                    for (int i = Count(rng, length * 0.2f * traffic * share); i > 0; i--)
                        OnFloor(room, TraceMark.Wheels, rng.Next(64), Flat(f.At(At()) + f.Normal * rng.Range(0.6f, 1.1f)), f.Along, rng.Range(0.8f, 1f), Half());
                else
                    for (int i = Count(rng, length * 0.25f * share); i > 0; i--)
                    {
                        float half = TraceAtlas.Size(TraceMark.Dust).x / 2f, u = At();
                        if (u - half < 0f || u + half > length) continue;
                        var right = Vector3.Cross(-f.Normal, Vector3.down); // (the picture's top to the wall)
                        OnFloor(room, TraceMark.Dust, rng.Next(64), Flat(f.At(u) + f.Normal * (TraceAtlas.Size(TraceMark.Dust).y / 2f + 0.02f)), right, 1f, Half());
                    }
            }

            static Vector2 Flat(Vector3 p) => new(p.x, p.z);

            /// <summary>Where this face ends at a doorway: the edge of its trim along the face, its top, and which way the wall runs from it.</summary>
            List<(float edge, float top, bool ahead)> Jambs(WallFace f)
            {
                var list = new List<(float, float, bool)>();
                foreach (var o in m_Doorways[f.Floor])
                {
                    if (Mathf.Abs(Vector3.Dot(o.Along, f.Along)) < 0.99f) continue;
                    var d = new Vector3(o.Center.x - f.A.x, 0f, o.Center.z - f.A.z);
                    if (Mathf.Abs(Vector3.Dot(d, f.Normal)) > 0.05f) continue;
                    float u = Vector3.Dot(d, f.Along), reach = ReachOf(o, m_G);
                    if (Mathf.Abs(u + o.Width / 2f) < 0.3f) list.Add((Mathf.Max(0f, u + o.Width / 2f + reach), o.Height + reach, true));
                    if (Mathf.Abs(u - o.Width / 2f - f.Length) < 0.3f) list.Add((Mathf.Min(f.Length, u - o.Width / 2f - reach), o.Height + reach, false));
                }
                return list;
            }

            /// <summary>Plaster cracks from the corner of an opening up and away from it, and now and then down a wall from the ceiling.</summary>
            void Cracks(WallFace f, List<(float edge, float top, bool ahead)> jambs, System.Random rng, float share, float paint)
            {
                if (paint < 0f) return;
                void From(float u, float y, bool ahead)
                {
                    if (rng.Value() >= 0.07f * share) return;
                    int roll = rng.Next(64);
                    var full = TraceAtlas.Size(TraceMark.CrackCorner);
                    float side = Mathf.Min(Mathf.Min(full.y, LevelMetrics.WallHeight - 0.02f - y), ahead ? f.Length - u : u);
                    if (side < 0.28f) return;
                    OnWall(f, TraceMark.CrackCorner, roll, ahead ? u + side / 2f : u - side / 2f, y + side / 2f, side / full.x, ahead != RunsRight(f), overThings: true);
                }
                foreach (var (edge, top, ahead) in jambs) From(edge, top, ahead);
                if (f.Exterior)
                    foreach (var (pos, _, width) in m_Shell.Windows)
                    {
                        var d = new Vector3(pos.x - f.A.x, 0f, pos.z - f.A.z);
                        if (LevelLayout.FloorOf(pos.y - LevelMetrics.WindowCenterY) != f.Floor || Mathf.Abs(Vector3.Dot(d, f.Normal)) > 0.2f) continue;
                        float u = Vector3.Dot(d, f.Along), half = width / 2f + WindowMargin;
                        if (u < 0f || u > f.Length) continue;
                        From(u + half, WindowTop, true);
                        From(u - half, WindowTop, false);
                    }
                if (rng.Value() < f.Length * 0.005f * share)
                {
                    var full = TraceAtlas.Size(TraceMark.CrackRun);
                    float top = LevelMetrics.WallHeight - 0.02f, h = Mathf.Min(full.y, top - paint);
                    OnWall(f, TraceMark.CrackRun, rng.Next(64), rng.Range(0f, f.Length), top - h / 2f, h / full.y, rng.Next(2) == 0, overThings: true);
                }
            }

            /// <summary>
            /// A doorway people go through. Not the entrance of a hidden room (<see cref="EdgeType.Illusion"/>): a crack from the
            /// corner of a wall that is whole would give it away.
            /// </summary>
            bool Doorway(WallOpening o) =>
                !o.Vent && !o.Squeeze && !o.Vault && o.Doorway >= 0 && o.Doorway < m_Layout.Doorways.Count && m_Layout.Doorways[o.Doorway].Kind is EdgeType.Door or EdgeType.Open;

            /// <summary>Years of hands round a light switch.</summary>
            void OnSwitch(SwitchSpot s, List<WallFace> faces)
            {
                if (faces == null || s.Room < 0 || s.Room >= m_Layout.Plan.Rooms.Count || !Marked(m_Layout.Plan.Rooms[s.Room])) return;
                var rng = Stream(2, s.Position);
                if (rng.Value() >= 0.75f * Share(m_Layout.Plan.Rooms[s.Room])) return;
                foreach (var f in faces)
                {
                    if (Vector3.Dot(s.Facing, f.Normal) < 0.99f || Mathf.Abs(s.Position.y - f.A.y - 1f) > 1f) continue;
                    var d = new Vector3(s.Position.x - f.A.x, 0f, s.Position.z - f.A.z);
                    float u = Vector3.Dot(d, f.Along);
                    if (Mathf.Abs(Vector3.Dot(d, f.Normal) - T / 2f) > 0.05f || u < 0f || u > f.Length) continue;
                    float half = TraceAtlas.Size(TraceMark.Grime).x / 2f;
                    if (f.Length < 2f * half) return;
                    OnWall(f, TraceMark.Grime, rng.Next(64), Mathf.Clamp(u, half, f.Length - half), s.Position.y - f.A.y, 1f, rng.Next(2) == 0, overThings: true);
                    return;
                }
            }

            // ------------------------------------------------------------ ceilings and floors

            void InRoom(PlanRoom room)
            {
                var rng = Stream(3, room.Id);
                float share = Share(room);
                if (room.Levels == 1)
                    for (int i = Count(rng, room.Area * 0.014f * share); i > 0; i--) OnCeiling(room, rng, Spot(room, rng));
                if (RoomTraits.Wet(room.Type))
                    for (int i = Count(rng, 1f * share); i > 0; i--) Puddle(room, rng, Spot(room, rng), 0.35f);
                if (Traffic(room.Type) >= 0.35f)
                    for (int i = Count(rng, room.Area * 0.015f * share); i > 0; i--)
                        OnFloor(room, TraceMark.Drips, rng.Next(64), Spot(room, rng), Way(rng), rng.Range(0.6f, 1f), rng.Next(2) == 0);
                // sheets fall together
                for (int i = Count(rng, Papers(room) * share / 1.7f); i > 0; i--)
                {
                    var at = Spot(room, rng);
                    for (int n = rng.Next(1, 5); n > 0; n--)
                        OnFloor(room, TraceMark.Paper, rng.Next(64), at + new Vector2(rng.Range(-0.5f, 0.5f), rng.Range(-0.5f, 0.5f)), Way(rng), 1f, false, bare: true);
                }
            }

            static Vector3 Way(System.Random rng) => Quaternion.AngleAxis(rng.Range(0f, 360f), Vector3.up) * Vector3.right;

            /// <summary>A spot of the room's floor, any as likely as another.</summary>
            static Vector2 Spot(PlanRoom room, System.Random rng)
            {
                int cells = 0;
                foreach (var r in room.Rects) cells += r.width * r.height;
                int k = rng.Next(Mathf.Max(1, cells));
                float a = rng.Value(), b = rng.Value();
                foreach (var r in room.Rects)
                {
                    int n = r.width * r.height;
                    if (k < n) return new Vector2(r.x + k % r.width + a, r.y + k / r.width + b) * HousePlan.Res;
                    k -= n;
                }
                return new Vector2(room.Center.x, room.Center.z);
            }

            /// <summary>
            /// Water from above: likeliest under a wet room, then under the roof. Rings on the ceiling by the wall, runs down
            /// it, and often a dried puddle at its foot somebody walked out of.
            /// </summary>
            void Leak(WallFace f, PlanRoom room)
            {
                if (room.Levels > 1 || f.Length < 1.1f) return;
                var rng = Stream(5, (f.A + f.B) / 2f + f.Normal * 0.2f);
                float chance = rng.Value(), s = rng.Range(0.75f, 1.05f), at = rng.Value(), puddle = rng.Value();
                var size = TraceAtlas.Size(TraceMark.Leak) * s;
                at = Mathf.Lerp(size.x / 2f, f.Length - size.x / 2f, at);
                var above = m_Layout.Plan.RoomAt(f.At(at) + f.Normal * 0.5f + Vector3.up * (LevelMetrics.FloorHeight + 0.3f));
                // (a room's chance, shared out along its walls)
                float ofRoom = above != null && RoomTraits.Wet(above.Type) ? 1f : room.Floor == m_Layout.Floors - 1 ? 0.35f : 0.08f;
                if (chance >= ofRoom * Share(room) * f.Length / (4f * Mathf.Sqrt(Mathf.Max(4f, room.Area)))) return;
                if (!OnWall(f, TraceMark.Leak, rng.Next(64), at, LevelMetrics.WallHeight - 0.005f - size.y / 2f, s, rng.Next(2) == 0, overThings: true)) return;
                var foot = Flat(f.At(at) + f.Normal * 0.6f);
                OnCeiling(room, rng, foot);
                if (puddle < 0.6f) Puddle(room, rng, foot, 0.5f);
            }

            /// <summary>A stain on a ceiling of tiles or plaster (a metal one is wiped, and hides it), clear of the lamps and the grates.</summary>
            void OnCeiling(PlanRoom room, System.Random rng, Vector2 at)
            {
                int k = DecorLooks.CeilingLookOf(room, m_G, m_Layout), roll = rng.Next(64);
                var finish = k >= 0 ? m_G.RoomLooks[k].Ceiling : m_G.CeilingFinish;
                float s = rng.Range(0.6f, 1f), half = TraceAtlas.Size(TraceMark.Ring).x * s / 2f;
                var way = Way(rng);
                if (finish == null || finish.name.Contains("Metal")) return;
                float y = LevelLayout.FloorY(room.Floor);
                if (!Within(room, at, half, half, Vector3.right, y)) return;
                var area = new Rect(at.x - half, at.y - half, 2f * half, 2f * half);
                foreach (var p in LevelGeometry.LightSpots(m_Layout, room)) if ((p - at).magnitude < half + 0.4f) return;
                foreach (var hole in m_Shell.HolesOver(room.Floor)) if (hole.Overlaps(area)) return;
                foreach (var (hole, floor) in m_Shell.FloorHoles) if (floor == room.Floor + 1 && hole.Overlaps(area)) return;
                foreach (var stair in m_Layout.Stairs) if (stair.Floor == room.Floor && StairHoles.StairArea(stair, 0.1f).Overlaps(area)) return;
                // (turned by quarters: its corners stay where the room was looked at)
                way = Mathf.Abs(way.x) > Mathf.Abs(way.z) ? Vector3.right * Mathf.Sign(way.x) : Vector3.forward * Mathf.Sign(way.z);
                m_List.Add(new DecorPiece
                {
                    Kind = DecorKind.Trace, Variant = TraceAtlas.CellOf(TraceMark.Ring, roll), Rotation = Quaternion.LookRotation(Vector3.up, Vector3.Cross(Vector3.up, way)),
                    Position = new Vector3(at.x, y + LevelMetrics.WallHeight - (k >= 0 ? CeilingGrid.TileDrop : 0.008f) - CeilingLift, at.y), Scale = new Vector3(2f * half, 2f * half, 1f),
                });
            }

            void Puddle(PlanRoom room, System.Random rng, Vector2 at, float walked)
            {
                float s = rng.Range(0.65f, 1.05f);
                var way = Way(rng);
                int roll = rng.Next(64);
                bool mirrored = rng.Next(2) == 0, walks = rng.Value() < walked;
                var steps = new System.Random(rng.Next()); // (however many ways are tried, the next puddle rolls the same)
                if (!OnFloor(room, TraceMark.Puddle, roll, at, way, s, mirrored) || !walks) return;
                for (int i = 0; i < 6; i++)
                {
                    var on = Way(steps);
                    if (OnFloor(room, TraceMark.Footprints, steps.Next(64), at + Flat(on) * (0.35f * s + 0.75f), on, 1f, false)) return;
                }
            }

            /// <summary>Beds swung through a doorway leave arcs round its jamb.</summary>
            void AtDoor(WallOpening o)
            {
                if (o.Exterior || !Doorway(o) || o.Width < 1.5f) return;
                foreach (float side in new[] { 1f, -1f })
                {
                    var n = Vector3.Cross(Vector3.up, o.Along) * side;
                    var room = m_Layout.Plan.RoomAt(o.Center + n * 0.7f + Vector3.up * 0.5f);
                    if (!Marked(room) || Traffic(room.Type) < 0.45f) continue;
                    var rng = Stream(4, o.Center + n * 0.7f);
                    if (rng.Value() >= 0.6f * Share(room)) continue;
                    var into = o.Along * (rng.Next(2) == 0 ? 1f : -1f);
                    float half = TraceAtlas.Size(TraceMark.Turn).x / 2f;
                    var at = o.Center - into * (o.Width / 2f - 0.12f) + into * half + n * (T / 2f + 0.03f + half);
                    // (the picture's arcs turn about its lower left corner: that corner to the jamb, its top into the room)
                    var right = Vector3.Cross(n, Vector3.down);
                    OnFloor(room, TraceMark.Turn, rng.Next(64), Flat(at), right, 1f, Vector3.Dot(right, into) < 0f);
                }
            }

            /// <summary>The whole rectangle is on this room's floor.</summary>
            bool Within(PlanRoom room, Vector2 at, float halfX, float halfY, Vector3 right, float y)
            {
                var r = Flat(right);
                var u = new Vector2(-r.y, r.x);
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        var p = at + r * (halfX * i) + u * (halfY * j);
                        if (m_Layout.Plan.RoomAt(new Vector3(p.x, y + 0.3f, p.y)) != room) return false;
                    }
                return true;
            }

            /// <summary>
            /// A mark on a room's floor, the picture's right along <paramref name="right"/>; false: it would run into a wall,
            /// over a stair or a hole — or, where it must be seen whole (<paramref name="bare"/>), under a piece of furniture.
            /// </summary>
            bool OnFloor(PlanRoom room, TraceMark mark, int roll, Vector2 at, Vector3 right, float scale, bool mirrored, bool bare = false)
            {
                var size = TraceAtlas.Size(mark) * scale;
                float y = LevelLayout.FloorY(room.Floor);
                // (the walls stand on the cells' borders, half in the room)
                if (!Within(room, at, size.x / 2f, size.y / 2f, right, y)) return false;
                float round = (Mathf.Abs(right.x) * size.x + Mathf.Abs(right.z) * size.y) / 2f, deep = (Mathf.Abs(right.z) * size.x + Mathf.Abs(right.x) * size.y) / 2f;
                var area = new Rect(at.x - round, at.y - deep, 2f * round, 2f * deep);
                foreach (var stair in m_Layout.Stairs)
                    if ((stair.Floor == room.Floor || stair.Floor == room.Floor - 1) && StairHoles.StairArea(stair, 0.1f).Overlaps(area)) return false;
                foreach (var (hole, floor) in m_Shell.FloorHoles) if (floor == room.Floor && hole.Overlaps(area)) return false;
                foreach (var (floor, well) in m_Wells) if (floor == room.Floor && well.Overlaps(area)) return false;
                if (bare) foreach (var p in m_Shell.Props) if (p.Floor == room.Floor && p.Area.Overlaps(area)) return false;
                m_List.Add(new DecorPiece
                {
                    Kind = DecorKind.Trace, Variant = TraceAtlas.CellOf(mark, roll), Mirrored = mirrored,
                    Rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.down, right)),
                    Position = new Vector3(at.x, y + FloorLift, at.y), Scale = new Vector3(size.x, size.y, 1f),
                });
                return true;
            }
        }
    }
}
