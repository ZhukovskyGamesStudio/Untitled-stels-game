using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A report on how full the rooms of a type are, with the game's own settings (Data/Config/Level), to compare a
    /// furnishing change before and after: each room's pieces, the share of its floor under furniture, the share of its
    /// walls with something standing at them and with something tall or hung there, and what stands in its middle.
    /// AUDIT "seed:house,…" names the houses (default: the picture test's hospital and fourteen more; the first one's rooms are drawn too), AUDITKINDS the room
    /// types (default Lab). Writes Logs/room_dress_audit.txt.
    /// </summary>
    [Explicit("writes a report: Logs/room_dress_audit.txt"), Category("Report")]
    public class RoomDressAudit
    {
        /// <summary>How near a wall a piece stands to count as that wall's (m, from the room's bounds).</summary>
        const float AtWall = 0.9f;

        [Test, Timeout(900000)]
        public void WriteReport()
        {
            var config = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/_Game/Data/Config/Level.asset");
            var keys = new List<(int seed, int house)>();
            var asTests = new HashSet<int>(); // ("seed:level:d": that house with the settings the tests' shared houses are made with)
            var wanted = System.Environment.GetEnvironmentVariable("AUDIT");
            if (!string.IsNullOrEmpty(wanted))
                foreach (var s in wanted.Split(',')) { var p = s.Split(':'); keys.Add((int.Parse(p[0]), p.Length > 1 ? int.Parse(p[1]) : 0)); if (p.Length > 2) asTests.Add(int.Parse(p[0])); }
            else
            {
                keys.Add((639116056, 0)); // (the picture test's hospital: scenario "roomexport", SEED=8)
                for (int k = 0; k < 14; k++) keys.Add((HouseKinds.SeedOf(HouseKind.Hospital, k % 3, 1000 + 37 * k), k % 3));
            }
            var kinds = (System.Environment.GetEnvironmentVariable("AUDITKINDS") ?? "Lab").Split(',');
            var sb = new StringBuilder();
            var floors = new SortedDictionary<string, List<float>>();
            var walls = new SortedDictionary<string, List<float>>();
            var highs = new SortedDictionary<string, List<float>>();
            foreach (var (seed, house) in keys)
            {
                // (why a room's own group stood nowhere: WalkReport.Refused, a line an anchor)
                WalkReport.TraceRefusals = true;
                WalkReport.Refused.Clear();
                LevelLayout l;
                // (AUDITDEFAULTS=1: the settings the tests' shared houses are made with — the code's defaults, not the game's config)
                bool defaults = asTests.Contains(seed) || !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AUDITDEFAULTS"));
                try { l = defaults ? new TestHouses.Spec(seed, house).Generate() : LevelGenerator.Generate(seed, house, config.Building, config.Security, 1, config.Features); }
                finally { WalkReport.TraceRefusals = false; }
                var refused = WalkReport.Refused.ToList();
                sb.AppendLine($"=== house seed {seed} level {house}: {l.PlanKind}, {l.Rooms.Count} rooms, {l.Props.Count} props, specialty {ClinicRooms.SpecialtyOf(seed)}");
                foreach (var room in l.Rooms)
                {
                    string type = room.Type.ToString();
                    if (!kinds.Contains(type)) continue;
                    var mine = l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == room).ToList();
                    var b = room.Bounds;
                    float covered = 0f;
                    var spans = new List<(float from, float to)>[4];
                    var high = new List<(float from, float to)>[4];
                    for (int w = 0; w < 4; w++) { spans[w] = new List<(float, float)>(); high[w] = new List<(float, float)>(); }
                    var middle = new List<PropKind>();
                    foreach (var p in mine)
                    {
                        var f = PropFootprints.FootAt(p.Kind, p.Position, p.RotationY);
                        bool hung = PropFootprints.OnWall.Contains(p.Kind);
                        bool tall = hung || PropFootprints.Tall.Contains(p.Kind);
                        if (!hung) covered += Mathf.Max(0f, Mathf.Min(f.xMax, b.xMax) - Mathf.Max(f.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(f.yMax, b.yMax) - Mathf.Max(f.yMin, b.yMin));
                        // the walls of the room's bounds: 0 = low z, 1 = high z (spans along x), 2 = low x, 3 = high x (along z)
                        bool any = false;
                        void At(int wall, bool near, float from, float to)
                        {
                            if (!near || to <= from) return;
                            spans[wall].Add((from, to));
                            if (tall) high[wall].Add((from, to));
                            any = true;
                        }
                        At(0, f.yMin - b.yMin < AtWall, Mathf.Max(f.xMin, b.xMin), Mathf.Min(f.xMax, b.xMax));
                        At(1, b.yMax - f.yMax < AtWall, Mathf.Max(f.xMin, b.xMin), Mathf.Min(f.xMax, b.xMax));
                        At(2, f.xMin - b.xMin < AtWall, Mathf.Max(f.yMin, b.yMin), Mathf.Min(f.yMax, b.yMax));
                        At(3, b.xMax - f.xMax < AtWall, Mathf.Max(f.yMin, b.yMin), Mathf.Min(f.yMax, b.yMax));
                        if (!any) middle.Add(p.Kind);
                    }
                    float perimeter = 2f * (b.width + b.height);
                    float wallShare = spans.Sum(Union) / perimeter, highShare = high.Sum(Union) / perimeter;
                    float floorShare = covered / Mathf.Max(1f, room.Area);
                    Note(floors, type, floorShare); Note(walls, type, wallShare); Note(highs, type, highShare);
                    string extra = l.PlanKind != HouseKind.Hospital ? "" : room.Type switch
                    {
                        RoomType.Lab => $", {ClinicRooms.LabLayoutOf(seed, room.Id)}",
                        RoomType.Infirmary => $", {ClinicRooms.TreatmentKindOf(seed, room)}",
                        RoomType.Lounge => $", {ClinicRooms.LoungeOf(seed, room)}",
                        _ => "",
                    };
                    sb.AppendLine($"  {type} #{room.Id} floor {room.Floor} {room.Area:0} m² ({b.width:0.0}×{b.height:0.0}, {room.Shape}{extra}): {mine.Count} pieces, floor {floorShare:P0}, walls {wallShare:P0} (tall or hung {highShare:P0}), middle {middle.Count}");
                    sb.AppendLine("      " + string.Join(", ", mine.GroupBy(p => p.Kind).OrderByDescending(g => g.Count()).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}" : g.Key.ToString())));
                    if (middle.Count > 0) sb.AppendLine("      in the middle: " + string.Join(", ", middle));
                    foreach (var line in refused.Where(r => r.StartsWith($"#{room.Id} "))) sb.AppendLine("      refused " + line);
                    if (seed == keys[0].seed && house == keys[0].house) Draw(sb, l, room, mine);
                }
            }
            sb.AppendLine("=== totals (lowest / middle / highest)");
            foreach (var type in floors.Keys)
                sb.AppendLine($"  {type,-14} {floors[type].Count,3} rooms: floor {Three(floors[type])}, walls {Three(walls[type])}, tall or hung {Three(highs[type])}");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/room_dress_audit.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }

        /// <summary>The room from above, a letter a piece on a 0.25 m grid (x right, z up), with the letters' key.</summary>
        static void Draw(StringBuilder sb, LevelLayout l, PlanRoom room, List<PropPlacement> mine)
        {
            const float step = 0.25f;
            var b = room.Bounds;
            int w = Mathf.CeilToInt(b.width / step), h = Mathf.CeilToInt(b.height / step);
            var grid = new char[w, h];
            for (int x = 0; x < w; x++) for (int z = 0; z < h; z++) grid[x, z] = '.';
            var key = new List<string>();
            for (int i = 0; i < mine.Count; i++)
            {
                char c = (char)(i < 26 ? 'A' + i : 'a' + (i - 26) % 26);
                var p = mine[i];
                var f = PropFootprints.FootAt(p.Kind, p.Position, p.RotationY);
                key.Add($"{c} {p.Kind} ({p.Position.x:0.0}, {p.Position.z:0.0}) {p.RotationY:0}°");
                for (int x = 0; x < w; x++)
                    for (int z = 0; z < h; z++)
                        if (f.Contains(new Vector2(b.xMin + (x + 0.5f) * step, b.yMin + (z + 0.5f) * step))) grid[x, z] = c;
            }
            // the floor kept clear at its doorways (':', FurnishSite.KeepDoorway) and at the robots' stops ('+')
            void Mark(Rect r, char c)
            {
                for (int x = 0; x < w; x++)
                    for (int z = 0; z < h; z++)
                        if (grid[x, z] == '.' && r.Contains(new Vector2(b.xMin + (x + 0.5f) * step, b.yMin + (z + 0.5f) * step))) grid[x, z] = c;
            }
            foreach (var d in l.Doorways)
            {
                if (d.Floor != room.Floor || (d.RoomA != room.Id && d.RoomB != room.Id)) continue;
                Vector3 along = d.Rotation * Vector3.right, across = d.Rotation * Vector3.forward;
                float half = d.Width / 2f + 0.35f, depth = d.Kind == EdgeType.Open ? 1.0f : 1.35f;
                Vector3 p0 = d.Position - along * half - across * depth, p1 = d.Position + along * half + across * depth;
                Mark(Rect.MinMaxRect(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.z, p1.z), Mathf.Max(p0.x, p1.x), Mathf.Max(p0.z, p1.z)), ':');
                key.Add($": {d.Kind} ({d.Position.x:0.0}, {d.Position.z:0.0}) {d.Width:0.0} m");
            }
            foreach (var q in l.PatrolPoints)
                if (l.Plan.RoomAt(q + Vector3.up * 0.3f) == room) { Mark(new Rect(q.x - 0.5f, q.z - 0.5f, 1f, 1f), '+'); key.Add($"+ stop ({q.x:0.0}, {q.z:0.0})"); }
            foreach (var c in LevelGeometry.WindowCuts(l))
                if (l.Plan.RoomAt(c.pos + Quaternion.Euler(0f, c.yaw, 0f) * Vector3.forward * 0.6f + Vector3.up * (0.3f - c.pos.y + LevelLayout.FloorY(room.Floor))) == room) key.Add($"window ({c.pos.x:0.0}, {c.pos.z:0.0}) {c.width:0.0} m");
            for (int z = h - 1; z >= 0; z--)
            {
                var line = new StringBuilder("      ");
                for (int x = 0; x < w; x++) line.Append(grid[x, z]);
                sb.AppendLine(line.ToString());
            }
            sb.AppendLine("      " + string.Join("; ", key));
        }

        static void Note(SortedDictionary<string, List<float>> into, string key, float value)
        {
            if (!into.TryGetValue(key, out var list)) into[key] = list = new List<float>();
            list.Add(value);
        }

        static string Three(List<float> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return $"{sorted[0]:P0} / {sorted[sorted.Count / 2]:P0} / {sorted[^1]:P0}";
        }

        /// <summary>The length a set of spans covers together.</summary>
        static float Union(List<(float from, float to)> spans)
        {
            float sum = 0f, end = float.NegativeInfinity;
            foreach (var (from, to) in spans.OrderBy(s => s.from))
            {
                if (to <= end) continue;
                sum += to - Mathf.Max(from, end);
                end = to;
            }
            return sum;
        }
    }
}
