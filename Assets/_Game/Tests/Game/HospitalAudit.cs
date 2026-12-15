using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A report on how the hospitals read as hospitals, to compare the plan rules before and after a change: the share of
    /// each floor that is corridor and how much of it serves no door, the rooms whose way in is not off a corridor, how
    /// the patient rooms of a floor hold together round their nurse station, the theatres, the room types of each floor.
    /// Writes Logs/hospital_audit.txt; AUDITCOUNT how many hospitals (12).
    /// </summary>
    [Explicit("writes a report: Logs/hospital_audit.txt"), Category("Report")]
    public class HospitalAudit
    {
        static bool Circulation(RoomType t) => t is RoomType.Corridor or RoomType.Hall or RoomType.Lobby;

        [Test]
        public void WriteReport()
        {
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("AUDITCOUNT"), out int count)) count = 12;
            var houses = TestHouses.First(HouseKind.Hospital, count, seed => 1 + seed % 4);
            var sb = new StringBuilder();
            var totals = new SortedDictionary<string, float>();
            void Add(string key, float n = 1f) { totals.TryGetValue(key, out float v); totals[key] = v + n; }
            foreach (var l in houses)
            {
                sb.AppendLine($"=== hospital {l.Seed}/{l.LevelIndex}: {l.Floors} floors, mass {l.Mass}, {l.Rooms.Count} rooms");
                var plan = l.Plan;
                for (int f = 0; f < l.Floors; f++)
                {
                    var rooms = l.Rooms.Where(r => r.Floor == f).ToList();
                    float all = rooms.Sum(r => r.Area), corr = rooms.Where(r => r.Type == RoomType.Corridor).Sum(r => r.Area);
                    // corridor cells farther than 5 m from any way off the corridor (a door, a passage, the stairs): stubs and halls nobody needs
                    var serve = l.Doorways.Where(d => d.Floor == f && !d.Exterior && d.Kind is EdgeType.Door or EdgeType.Open or EdgeType.Lift)
                        .Select(d => new Vector2(d.Position.x, d.Position.z)).ToList();
                    foreach (var s in l.Stairs) if (s.Floor == f || s.Floor + 1 == f) serve.Add(s.Origin);
                    int cells = 0, idle = 0;
                    for (int x = 0; x < plan.NX; x++)
                        for (int z = 0; z < plan.NZ; z++)
                        {
                            int id = plan.IdAt(f, x, z);
                            if (id < 0 || plan.Rooms[id].Type != RoomType.Corridor) continue;
                            cells++;
                            var p = HousePlan.CellCenter(x, z);
                            if (!serve.Any(s => (s - p).sqrMagnitude < 25f)) idle++;
                        }
                    float share = all > 0f ? corr / all : 0f, idleShare = cells > 0 ? idle / (float)cells : 0f;
                    Add($"corridor share f{(f == 0 ? "0" : "up")}", share); Add($"floors f{(f == 0 ? "0" : "up")}");
                    Add("corridor idle share", idleShare); Add("floors");
                    // the ways into each room: is one of them a door or a passage off a circulation space?
                    var offCorridor = new List<string>();
                    foreach (var r in rooms)
                    {
                        if (Circulation(r.Type) || r.Type is RoomType.Utility) continue;
                        var ways = l.Doorways.Where(d => !d.Exterior && (d.RoomA == r.Id || d.RoomB == r.Id)).ToList();
                        bool fromCorridor = ways.Any(d => d.Kind is EdgeType.Door or EdgeType.Open && Circulation(plan.Rooms[d.RoomA == r.Id ? d.RoomB : d.RoomA].Type));
                        if (fromCorridor) continue;
                        bool walk = ways.Any(d => d.Kind is EdgeType.Door or EdgeType.Open);
                        offCorridor.Add($"{r.Type}{(walk ? "" : "(no door)")}");
                        Add($"rooms off corridor: {r.Type}");
                        Add(walk ? "rooms off corridor (through a room)" : "rooms off corridor (only holes)");
                    }
                    Add("rooms", rooms.Count(r => !Circulation(r.Type)));
                    // the patient rooms: how many groups (rooms 7 m apart or less hold together) and how far from the station
                    var wards = rooms.Where(r => r.Type == RoomType.Ward).ToList();
                    var station = rooms.FirstOrDefault(r => r.Type == RoomType.NurseStation);
                    int groups = 0;
                    var left = new List<PlanRoom>(wards);
                    while (left.Count > 0)
                    {
                        groups++;
                        var q = new Queue<PlanRoom>();
                        q.Enqueue(left[0]); left.RemoveAt(0);
                        while (q.Count > 0)
                        {
                            var w = q.Dequeue();
                            foreach (var o in left.Where(o => Gap(w, o) <= 3f).ToList()) { left.Remove(o); q.Enqueue(o); }
                        }
                    }
                    float far = 0f;
                    if (station != null && wards.Count > 0)
                    {
                        var dists = wards.Select(w => (w.Center - station.Center).magnitude).OrderBy(d => d).ToList();
                        far = dists[dists.Count / 2];
                        Add("ward floors with a station"); Add("ward median distance to station m", far);
                    }
                    if (wards.Count > 0) { Add("ward floors"); Add("ward groups", groups); Add("wards", wards.Count); }
                    var types = rooms.GroupBy(r => r.Type).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
                    sb.AppendLine($"  floor {f}: area {all:0} m², corridor {share:P0} (idle {idleShare:P0}), wards {wards.Count} in {groups} groups, station {(station != null ? $"median {far:0.0} m" : "none")}");
                    sb.AppendLine($"    types: {string.Join(", ", types)}");
                    if (offCorridor.Count > 0) sb.AppendLine($"    not off a corridor: {string.Join(", ", offCorridor)}");
                }
                var theatres = l.Rooms.Where(r => r.Type == RoomType.Operating).ToList();
                Add("theatres", theatres.Count);
                if (theatres.Count >= 2)
                {
                    float d = Gap(theatres[0], theatres[1]);
                    Add("theatre pairs"); Add("theatre pair gap m", d);
                    sb.AppendLine($"  theatres: {theatres.Count}, gap between the first two {d:0.0} m");
                }
                // the rooms whose furniture wants a room of its own shape: what they got and what stands in them
                foreach (var r in l.Rooms.Where(r => r.Type is RoomType.NurseStation or RoomType.Imaging or RoomType.Archive))
                {
                    var kinds = l.Props.Where(p => plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).GroupBy(p => p.Kind).Select(g => $"{g.Key} x{g.Count()}");
                    var ways = l.Doorways.Where(d => !d.Exterior && (d.RoomA == r.Id || d.RoomB == r.Id))
                        .Select(d => $"{d.Kind} to {plan.Rooms[d.RoomA == r.Id ? d.RoomB : d.RoomA].Type}");
                    sb.AppendLine($"  {r.Type} f{r.Floor}: {r.Area:0} m², {r.Bounds.width:0.0} x {r.Bounds.height:0.0} m, cluster {r.Cluster}, ways [{string.Join(", ", ways)}]: {string.Join(", ", kinds)}");
                }
            }
            sb.AppendLine();
            sb.AppendLine("=== totals");
            float Get(string k) => totals.TryGetValue(k, out float v) ? v : 0f;
            sb.AppendLine($"corridor share: ground {Get("corridor share f0") / Mathf.Max(1f, Get("floors f0")):P1}, upper {Get("corridor share fup") / Mathf.Max(1f, Get("floors fup")):P1}");
            sb.AppendLine($"corridor idle (>5 m from any door): {Get("corridor idle share") / Mathf.Max(1f, Get("floors")):P1}");
            sb.AppendLine($"rooms not off a corridor: {Get("rooms off corridor (through a room)") + Get("rooms off corridor (only holes)")} of {Get("rooms")} (through a room {Get("rooms off corridor (through a room)")}, only holes {Get("rooms off corridor (only holes)")})");
            sb.AppendLine($"ward groups per ward floor: {Get("ward groups") / Mathf.Max(1f, Get("ward floors")):0.00} ({Get("wards")} wards on {Get("ward floors")} floors); median ward-station {Get("ward median distance to station m") / Mathf.Max(1f, Get("ward floors with a station")):0.0} m");
            sb.AppendLine($"theatres per hospital: {Get("theatres") / houses.Count:0.00}; gap between a pair {Get("theatre pair gap m") / Mathf.Max(1f, Get("theatre pairs")):0.0} m");
            foreach (var kv in totals.Where(k => k.Key.StartsWith("rooms off corridor: ")).OrderByDescending(k => k.Value))
                sb.AppendLine($"  {kv.Key.Substring(20)}: {kv.Value}");
            string path = Path.Combine(Application.dataPath, "..", "Logs", "hospital_audit.txt");
            File.WriteAllText(path, sb.ToString());
            Debug.Log($"[HospitalAudit] written {path}");
        }

        /// <summary>The gap between two rooms' bounds, metres (0 when they touch).</summary>
        static float Gap(PlanRoom a, PlanRoom b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.Bounds.xMin - b.Bounds.xMax, b.Bounds.xMin - a.Bounds.xMax));
            float dz = Mathf.Max(0f, Mathf.Max(a.Bounds.yMin - b.Bounds.yMax, b.Bounds.yMin - a.Bounds.yMax));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
