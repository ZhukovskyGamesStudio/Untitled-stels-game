using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The mass of a building of blocks by its scheme (streets, hub, racetrack, court, grid, sheds, axis): offices, hospitals, stations.
    /// </summary>
    internal static class BlockMassPlanner
    {
        /// <summary>The masses a building of blocks may have (metres, x and z from 0), by name.</summary>
        static List<RectInt> BlockShape(string kind, System.Random r, float s)
        {
            int S(float v) => Mathf.Max(8, Mathf.RoundToInt(v * s));
            var l = new List<RectInt>();
            switch (kind)
            {
                case "figure8":
                {
                    int w = S(64), d = S(46), k = r.Next(15, 19);
                    int mid = Mathf.RoundToInt(w * r.Range(0.42f, 0.58f)) - k / 2;
                    l.Add(new RectInt(0, 0, w, k)); l.Add(new RectInt(0, d - k, w, k)); l.Add(new RectInt(0, 0, k, d)); l.Add(new RectInt(w - k, 0, k, d));
                    l.Add(new RectInt(mid, 0, k - 2, d));
                    break;
                }
                case "comb":
                {
                    int L = S(64), k = r.Next(19, 25);
                    l.Add(new RectInt(0, 0, L, k));
                    int x = r.Next(0, 6), n = r.Next(2, 4);
                    for (int i = 0; i < n && x + 15 <= L; i++)
                    {
                        int w = r.Next(16, 21);
                        l.Add(new RectInt(x, k - 2, w, S(r.Next(16, 27))));
                        x += w + r.Next(9, 15);
                    }
                    if (r.NextDouble() < 0.6) { int h = S(13); l.Add(new RectInt(r.Next(18, 35), -h, r.Next(16, 25), h + 2)); }
                    break;
                }
                case "deep":
                {
                    int w = S(r.Next(46, 55)), d = S(r.Next(38, 45));
                    int cw = r.Next(8, 13), cd = r.Next(8, 12), cx = Mathf.RoundToInt(w * r.Range(0.3f, 0.6f)), cz = Mathf.RoundToInt(d * r.Range(0.3f, 0.5f));
                    l.Add(new RectInt(0, 0, w, cz)); l.Add(new RectInt(0, cz + cd, w, d - cz - cd));
                    l.Add(new RectInt(0, cz, cx, cd)); l.Add(new RectInt(cx + cw, cz, w - cx - cw, cd));
                    break;
                }
                case "pinwheel":
                {
                    int c = S(22), a = S(24), k = r.Next(18, 23);
                    l.Add(new RectInt(a, a, c, c));
                    l.Add(new RectInt(a - r.Next(2, 7), 0, k, a + 2));
                    l.Add(new RectInt(a + c - 2, a - r.Next(2, 7), a, k));
                    l.Add(new RectInt(a + c - k + r.Next(2, 7), a + c - 2, k, a));
                    l.Add(new RectInt(0, a + c - k + r.Next(2, 7), a + 2, k));
                    break;
                }
                case "campus":
                {
                    int cx = 16, cz = 14, w = S(26), d = S(22);
                    l.Add(new RectInt(cx, cz, w, d));
                    l.Add(new RectInt(cx - r.Next(14, 19), cz + r.Next(-6, 5), 19, r.Next(14, 19)));
                    l.Add(new RectInt(cx + w - 2, cz + r.Next(4, 10), r.Next(18, 23), r.Next(15, 21)));
                    l.Add(new RectInt(cx + r.Next(2, 9), cz + d - 2, r.Next(16, 23), r.Next(14, 19)));
                    l.Add(new RectInt(cx + r.Next(-4, 6), cz - r.Next(11, 15), r.Next(17, 23), 16));
                    break;
                }
                case "cross":
                {
                    int a = S(60), b = S(48), k = r.Next(20, 26);
                    int z = Mathf.RoundToInt(b * r.Range(0.3f, 0.55f)), x = Mathf.RoundToInt(a * r.Range(0.28f, 0.5f));
                    l.Add(new RectInt(0, z, a, k)); l.Add(new RectInt(x, 0, k, b)); l.Add(new RectInt(x - r.Next(4, 9), z - r.Next(2, 7), k + 12, k + 8));
                    break;
                }
                case "spokes":
                {
                    // a hub and an arm straight out of each side (one of them missing in some houses)
                    int c = S(20), k = r.Next(15, 19), drop = r.Next(6);
                    int Off() => (c - k) / 2 + r.Next(-2, 3);
                    l.Add(new RectInt(0, 0, c, c));
                    if (drop != 0) l.Add(new RectInt(Off(), c - 2, k, S(r.Next(18, 31)) + 2));
                    if (drop != 1) l.Add(new RectInt(c - 2, Off(), S(r.Next(18, 31)) + 2, k));
                    if (drop != 2) { int n = S(r.Next(18, 31)); l.Add(new RectInt(Off(), -n, k, n + 2)); }
                    if (drop != 3) { int n = S(r.Next(18, 31)); l.Add(new RectInt(-n, Off(), n + 2, k)); }
                    break;
                }
                case "dumbbell":
                {
                    // two hubs and the bridge between them, an arm out of each (and some off the ends)
                    int c = S(20), k = r.Next(15, 19), link = S(r.Next(16, 25)), x2 = c + link;
                    int Off() => (c - k) / 2 + r.Next(-1, 2);
                    l.Add(new RectInt(0, 0, c, c));
                    l.Add(new RectInt(c - 2, Off(), link + 4, k));
                    l.Add(new RectInt(x2, 0, c, c));
                    foreach (int x in new[] { 0, x2 })
                    {
                        int n = S(r.Next(16, 27));
                        l.Add(r.Next(2) == 0 ? new RectInt(x + Off(), c - 2, k, n + 2) : new RectInt(x + Off(), -n, k, n + 2));
                    }
                    if (r.Next(3) > 0) { int n = S(r.Next(14, 23)); l.Add(new RectInt(x2 + c - 2, Off(), n + 2, k)); }
                    if (r.Next(3) > 0) { int n = S(r.Next(14, 23)); l.Add(new RectInt(-n, Off(), n + 2, k)); }
                    break;
                }
                case "z":
                {
                    int k = r.Next(20, 25), L = S(34), mid = S(30);
                    l.Add(new RectInt(0, 0, L, k)); l.Add(new RectInt(L - k, 0, k, mid + k)); l.Add(new RectInt(L - k, mid, L, k));
                    l.Add(new RectInt(L - k - r.Next(6, 11), k + r.Next(2, 6), k + 14, r.Next(14, 19)));
                    break;
                }
                default: // "stagger": bars stepping along
                {
                    int x = 0, z = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        int w = S(r.Next(26, 35)), d = S(r.Next(22, 31));
                        l.Add(new RectInt(x, z, w, d));
                        x += Mathf.RoundToInt(w * r.Range(0.62f, 0.85f));
                        z += Mathf.RoundToInt(d * r.Range(0.45f, 0.75f)) * (i % 2 == 0 ? 1 : (r.Next(2) == 0 ? 1 : -1));
                    }
                    break;
                }
            }
            int mx = int.MaxValue, mz = int.MaxValue;
            foreach (var q in l) { mx = Mathf.Min(mx, q.xMin); mz = Mathf.Min(mz, q.yMin); }
            for (int i = 0; i < l.Count; i++) l[i] = new RectInt(l[i].x - mx, l[i].y - mz, l[i].width, l[i].height);
            return l;
        }

        /// <summary>Union area of rectangles, m².</summary>
        static int UnionArea(List<RectInt> l)
        {
            int w = 0, d = 0;
            foreach (var q in l) { w = Mathf.Max(w, q.xMax); d = Mathf.Max(d, q.yMax); }
            var g = new bool[w, d];
            int n = 0;
            foreach (var q in l)
                for (int x = q.xMin; x < q.xMax; x++)
                    for (int z = q.yMin; z < q.yMax; z++) if (!g[x, z]) { g[x, z] = true; n++; }
            return n;
        }

        static readonly string[] HospitalMasses = { "figure8", "comb", "deep", "pinwheel", "campus", "cross", "stagger" };

        /// <summary>The wings of a building of blocks (metres), sized so a floor is about <paramref name="area"/> m².</summary>
        internal static List<RectInt> BlockMass(PlanContext c, System.Random rng, float area, bool station, out string kind)
        {
            var names = station ? StationMasses : HospitalMasses;
            kind = names[rng.Next(names.Length)];
            int seed = rng.Next();
            var first = BlockShape(kind, new System.Random(seed), 1f);
            float s = Mathf.Clamp(Mathf.Sqrt(area / Mathf.Max(1f, UnionArea(first))), 0.55f, 2.4f);
            c.Blocks = new BlockPlan { Station = station, Scheme = station ? BlockScheme.Hub : BlockScheme.Streets, Hall = station ? 170 : 75, Module = 4 + new System.Random(seed ^ 0x40D).Next(2) };
            return BlockShape(kind, new System.Random(seed), s);
        }

        /// <summary>
        /// The wings of an office of blocks (metres) and its scheme: the kind of house's own (<see cref="OfficeLayout"/>) —
        /// its masses, what its blocks become, how big a room stays whole. A kind without open space has no open plans.
        /// </summary>
        internal static List<RectInt> OfficeMass(PlanContext c, System.Random rng, float area, BuildingSettings b, out string kind)
        {
            bool open = false;
            foreach (var w in b.RoomWeights) open |= w.Room == RoomType.OpenSpace && w.Weight > 0;
            float o = open ? 1f : 0f;
            var scheme = b.Layout switch
            {
                OfficeLayout.Court => BlockScheme.Court, OfficeLayout.Grid => BlockScheme.Grid, OfficeLayout.Sheds => BlockScheme.Sheds, OfficeLayout.Axis => BlockScheme.Axis,
                _ => BlockScheme.Racetrack,
            };
            float scale = Mathf.Clamp(b.RoomSizeScale, 0.7f, 1.8f);
            c.Blocks = new BlockPlan
            {
                Office = true,
                Scheme = scheme,
                Hall = scheme == BlockScheme.Grid ? 210 : scheme == BlockScheme.Sheds ? 280 : Mathf.Clamp(Mathf.RoundToInt(90f * scale * scale), 60, 220),
                // (one room, back to back, a cluster, a pinwheel, open plan)
                Weights = scheme switch
                {
                    BlockScheme.Court => new[] { 0.5f, 0.5f, 4f, 3f, 3f * o },    // suites: a reception and its rooms, open floors
                    BlockScheme.Grid => new[] { 5f, 2f, 0f, 0f, 0f },             // halls
                    BlockScheme.Sheds => new[] { 1f, 0f, 0f, 0f, 0f },
                    BlockScheme.Axis => new[] { 0.6f, 4f, 2.5f, 0.4f, 0.6f * o }, // rows of offices, departments
                    _ => new[] { 2.5f, 2f, 1f, 0.3f, 3f * o },               // the core: service rooms, meeting rooms, open floors
                },
            };
            int seed = rng.Next();
            c.Blocks.Module = 4 + new System.Random(seed ^ 0x40D).Next(2);
            return SchemeShape(c, scheme, new System.Random(seed), area, out kind);
        }

        /// <summary>
        /// The masses of the offices' schemes (metres, x and z from 0), sized to <paramref name="area"/> m² a floor.
        /// </summary>
        static List<RectInt> SchemeShape(PlanContext c, BlockScheme scheme, System.Random r, float area, out string kind)
        {
            var l = new List<RectInt>();
            // a house too small for its scheme's masses: one block (its corridors and rooms the scheme's all the same)
            if (area < (scheme == BlockScheme.Racetrack ? 800f : scheme == BlockScheme.Axis ? 1000f : scheme == BlockScheme.Sheds ? 500f : 0f))
            {
                kind = "block";
                int d = Even(Mathf.Sqrt(area / r.Range(1.2f, 1.7f)));
                l.Add(new RectInt(0, 0, Even(area / d), d));
                return l;
            }
            kind = scheme switch
            {
                BlockScheme.Court => CourtShape(c, r, area, l),
                BlockScheme.Grid => GridShape(c, r, area, l),
                BlockScheme.Sheds => ShedsShape(c, r, area, l),
                BlockScheme.Axis => AxisShape(c, r, area, l),
                _ => RingShape(c, r, area, l),
            };
            return l;
        }

        /// <summary>A length in metres rounded to an even number, at least 2.</summary>
        static int Even(float v) => Mathf.Max(2, Mathf.RoundToInt(v / 2f) * 2);

        /// <summary>A rectangle of metres as plan cells.</summary>
        static RectInt Cells(RectInt m) => new(m.x * M, m.y * M, m.width * M, m.height * M);

        /// <summary>
        /// Court: one deep block (two courts in a long one): the court, the gallery round it, 8 m and more of rooms behind.
        /// </summary>
        static string CourtShape(PlanContext c, System.Random r, float area, List<RectInt> l)
        {
            string kind;
            bool two = area > 2400f && r.NextDouble() < 0.6;
            float aspect = two ? r.Range(1.7f, 2f) : r.Range(1f, 1.25f);
            int d = Even(Mathf.Sqrt(area / aspect)), w = Even(area / d), n = two ? 2 : 1;
            kind = two ? "courts" : "court";
            l.Add(new RectInt(0, 0, w, d));
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Clamp(Even(w / n * 0.3f), 10, 16), b = Mathf.Clamp(Even(d * 0.3f), 10, 16);
                if (w / n < a + 20 || d < b + 20) continue; // (too small a house for a court)
                int cx = w * (2 * i + 1) / (2 * n) + r.Next(-2, 3), cz = d / 2 + r.Next(-2, 3);
                var court = new RectInt(cx - a / 2, cz - b / 2, a, b);
                c.Blocks.Courts.Add(court);
                c.KeepClear.Add(Cells(new RectInt(court.x - 2, court.y - 2, a + 4, b + 4)));
                // the entrance: straight in front of the first court, the lobby as deep as the rooms there
                int depth = court.yMin - 2;
                if (i == 0 && depth >= 7 && depth <= 12) c.LobbyWant = Cells(new RectInt(cx - 5, 0, 10, depth));
            }
            return kind;
        }

        /// <summary>Grid: a box, or two boxes side by side.</summary>
        static string GridShape(PlanContext c, System.Random r, float area, List<RectInt> l)
        {
            string kind;
            if (area > 1500f && r.NextDouble() < 0.5)
            {
                kind = "boxes";
                float share = r.Range(0.55f, 0.65f);
                int d1 = Even(Mathf.Sqrt(area * share / r.Range(1.1f, 1.4f))), w1 = Even(area * share / d1);
                int d2 = Even(d1 * r.Range(0.6f, 0.8f)), w2 = Even(area * (1f - share) / d2);
                l.Add(new RectInt(0, 0, w1, d1));
                l.Add(new RectInt(w1 - 2, Even(r.Next(0, d1 - d2 + 1)), w2 + 2, d2));
            }
            else
            {
                kind = "box";
                int d = Even(Mathf.Sqrt(area / r.Range(1.2f, 1.6f)));
                l.Add(new RectInt(0, 0, Even(area / d), d));
            }
            return kind;
        }

        /// <summary>Sheds: one deep shed, or a row of them of different depths.</summary>
        static string ShedsShape(PlanContext c, System.Random r, float area, List<RectInt> l)
        {
            string kind;
            int n = area > 2200f ? r.Next(2, 4) : area > 1300f ? r.Next(1, 3) : 1;
            kind = n == 1 ? "shed" : "sheds";
            float left = area;
            int x = 0;
            for (int i = 0; i < n; i++)
            {
                float a = i == n - 1 ? left : area / n * r.Range(0.8f, 1.2f);
                left -= a;
                int d = Even(Mathf.Clamp(Mathf.Sqrt(a / r.Range(0.9f, 1.4f)), 28f, 44f)), w = Even(Mathf.Max(16f, a / d));
                l.Add(new RectInt(x, 0, w + (i < n - 1 ? 2 : 0), d));
                x += w;
            }
            return kind;
        }

        /// <summary>
        /// Axis: mirrored about the entrance: a T, a bar with an entrance pavilion, a trident, an H — the lobby in the
        /// middle of the front.
        /// </summary>
        static string AxisShape(PlanContext c, System.Random r, float area, List<RectInt> l)
        {
            string kind;
            int k = Even(r.Next(20, 25)), s = Even(r.Next(20, 25)), L, front = 0;
            var names = area < 1400f ? new[] { "tee", "pavilion" } : new[] { "tee", "pavilion", "trident", "aitch" };
            kind = names[r.Next(names.Length)];
            if (kind == "tee")
            {
                L = Even(Mathf.Max(s + 16, area * r.Range(0.5f, 0.62f) / k));
                l.Add(new RectInt(0, 0, L, k));
                l.Add(new RectInt(L / 2 - s / 2, k - 2, s, Even(Mathf.Max(12f, (area - L * k) / s)) + 2));
            }
            else if (kind == "pavilion")
            {
                // the stem runs through: an entrance pavilion in front of the bar
                int f = Even(r.Next(8, 13));
                L = Even(Mathf.Max(s + 16, area * 0.5f / k));
                l.Add(new RectInt(0, f, L, k));
                l.Add(new RectInt(L / 2 - s / 2, 0, s, f + k + Even(Mathf.Max(12f, (area - L * k - s * f) / s))));
            }
            else if (kind == "trident")
            {
                int w = Even(r.Next(16, 21));
                L = Even(Mathf.Max(3 * w + 20, area * 0.42f / k));
                float rest = area - L * k;
                int side = Even(Mathf.Max(10f, rest * 0.29f / w));
                l.Add(new RectInt(0, 0, L, k));
                l.Add(new RectInt(L / 2 - s / 2, k - 2, s, Even(Mathf.Max(14f, rest * 0.42f / s)) + 2));
                l.Add(new RectInt(0, k - 2, w, side + 2));
                l.Add(new RectInt(L - w, k - 2, w, side + 2));
            }
            else
            {
                // two wings and the bar between them: the entrance in its middle, on the forecourt
                int gap = Even(Mathf.Max(18f, Mathf.Sqrt(area) * 0.45f));
                int D = Even(Mathf.Max(k + 12, (area - gap * k) / (2f * k)));
                front = Even((D - k) * r.Range(0.3f, 0.5f));
                L = 2 * k + gap;
                l.Add(new RectInt(0, 0, k, D));
                l.Add(new RectInt(k + gap, 0, k, D));
                l.Add(new RectInt(k - 2, front, gap + 4, k));
            }
            int lw = 10 + 2 * r.Next(2), ld = 8 + r.Next(2), far = 0;
            foreach (var q in l) far = Mathf.Max(far, q.yMax);
            c.LobbyWant = Cells(new RectInt(L / 2 - lw / 2, front, lw, ld));
            // neither the gallery on the axis nor the one behind the lobby under a stair
            c.KeepClear.Add(Cells(new RectInt(L / 2 - 5, front + ld, 10, far)));
            c.KeepClear.Add(Cells(new RectInt(0, front + ld, L, 3)));
            return kind;
        }

        /// <summary>
        /// Racetrack (the ring round a core): wings deep enough for the ring: rooms, the corridor, a core, the corridor,
        /// rooms.
        /// </summary>
        static string RingShape(PlanContext c, System.Random r, float area, List<RectInt> l)
        {
            string kind;
            int k = Even(r.Next(24, 31));
            float total = area / k; // the wings' length, about
            var names = new List<string>();
            if (total <= 76f) names.Add("slab");
            if (total >= 60f) { names.Add("ell"); names.Add("zed"); }
            if (total >= 90f) names.Add("horseshoe");
            kind = names[r.Next(names.Count)];
            if (kind == "slab") l.Add(new RectInt(0, 0, Even(Mathf.Max(k + 8, total)), k));
            else if (kind == "ell")
            {
                int sum = Even(total + k), a = Even(sum * r.Range(0.5f, 0.62f)), b = Mathf.Max(k + 8, sum - a);
                l.Add(new RectInt(0, 0, a, k));
                l.Add(new RectInt(r.Next(2) == 0 ? 0 : a - k, 0, k, b));
            }
            else if (kind == "zed")
            {
                int sum = Even(total + 2 * k);
                int a = Mathf.Max(k + 6, Even(sum * r.Range(0.27f, 0.35f))), e = Mathf.Max(k + 6, Even(sum * r.Range(0.27f, 0.35f)));
                int m = Mathf.Max(2 * k + 4, sum - a - e);
                l.Add(new RectInt(0, 0, a, k));
                l.Add(new RectInt(a - k, 0, k, m));
                l.Add(new RectInt(a - k, m - k, e, k));
            }
            else
            {
                int sum = Even(total + 2 * k), a = Even(Mathf.Max(2 * k + 12, sum * r.Range(0.36f, 0.44f))), b = Even(Mathf.Max(k + 8, (sum - a) / 2f));
                l.Add(new RectInt(0, 0, a, k));
                l.Add(new RectInt(0, 0, k, b));
                l.Add(new RectInt(a - k, 0, k, b));
            }
            return kind;
        }

        static readonly string[] StationMasses = { "spokes", "dumbbell" }; // (a middle and arms: its hub and spokes; none of them the hospital's)
    }
}
