using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using static Stealth.Level.DecorGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The decay of the house: a dead room's ruin (rubble, standing water, stains) and the style's decals and posters elsewhere.
    /// </summary>
    public static class RuinDecor
    {
        /// <summary>Ruin decals per m² of a dead room's floor, per m of its walls.</summary>
        internal const float RuinFloorDensity = 0.3f, RuinWallDensity = 0.45f;

        /// <summary>
        /// The dead rooms (<see cref="DangerZone.Dead"/>), whatever the style: a ruined one's floor strewn with rubble and
        /// scorch, its walls mouldy and peeling; a flooded one under a film of standing water (strips over its cells, no
        /// overlaps), its walls stained by leaks. From the house seed, on its own stream.
        /// </summary>
        internal static void PlanDead(List<DecorPiece> list, LevelShell shell, LevelLayout layout)
        {
            if (layout.Zones == null || layout.Plan == null) return;
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.DeadZones, 1));
            int layer = 0;
            foreach (var room in layout.Plan.Rooms)
            {
                if (layout.ZoneOf(room.Id) != DangerZone.Dead) continue;
                float y = LevelLayout.FloorY(room.Floor);
                bool flooded = layout.IsFlooded(room.Id);
                var cells = new HashSet<Vector2Int>();
                foreach (var rect in room.Rects)
                    for (int x = rect.xMin; x < rect.xMax; x++)
                        for (int z = rect.yMin; z < rect.yMax; z++)
                        {
                            var c = HousePlan.CellCenter(x, z);
                            if (layout.Plan.RoomAt(new Vector3(c.x, y + 0.3f, c.y)) == room) cells.Add(new Vector2Int(x, z));
                        }
                if (flooded)
                {
                    // the water: one strip per run of cells along x, row by row
                    var rows = new SortedDictionary<int, List<int>>();
                    foreach (var c in cells) { if (!rows.TryGetValue(c.y, out var xs)) rows[c.y] = xs = new List<int>(); xs.Add(c.x); }
                    foreach (var (z, xs) in rows)
                    {
                        xs.Sort();
                        for (int i = 0; i < xs.Count;)
                        {
                            int j = i;
                            while (j + 1 < xs.Count && xs[j + 1] == xs[j] + 1) j++;
                            float x0 = xs[i] * HousePlan.Res, x1 = (xs[j] + 1) * HousePlan.Res, z0 = z * HousePlan.Res, z1 = z0 + HousePlan.Res;
                            list.Add(new DecorPiece
                            {
                                Kind = DecorKind.FloorFinish, Flood = true,
                                Position = new Vector3((x0 + x1) / 2f, y + 0.035f, (z0 + z1) / 2f),
                                Rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                                Scale = new Vector3(x1 - x0, z1 - z0, 1f),
                                Surface = new Vector4(x1 - x0, z1 - z0, x0, z0),
                            });
                            i = j + 1;
                        }
                    }
                }
                else
                {
                    var cellList = new List<Vector2Int>(cells);
                    cellList.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
                    int n = cellList.Count == 0 ? 0 : Count(rng, room.Area * RuinFloorDensity);
                    for (int i = 0; i < n; i++)
                    {
                        var cell = cellList[rng.Next(cellList.Count)];
                        var c = HousePlan.CellCenter(cell.x, cell.y) + new Vector2(rng.Range(-0.25f, 0.25f), rng.Range(-0.25f, 0.25f));
                        if (layout.Plan.RoomAt(new Vector3(c.x, y + 0.3f, c.y)) != room) continue;
                        float s = rng.Range(1.2f, 3f);
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.FloorDecal, Ruin = true, Variant = rng.Next(16),
                            Position = new Vector3(c.x, y + 0.016f + 0.002f * (layer++ % 5), c.y),
                            Rotation = Quaternion.AngleAxis(rng.Range(0f, 360f), Vector3.up) * Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            Scale = new Vector3(s, s, 1f),
                        });
                    }
                }
                foreach (var f in shell.Walls)
                {
                    if (f.Room != room.Id || f.Y0 > 0.001f || f.Length < 1.2f) continue;
                    var rot = Quaternion.LookRotation(-f.Normal);
                    var holes = WindowHoles(f, shell); // (the face under an inner window or a crawl way stands on the floor too)
                    int n = Count(rng, f.Length * RuinWallDensity);
                    for (int i = 0; i < n; i++)
                    {
                        float s = Mathf.Min(rng.Range(0.9f, 2.2f), f.Length - 0.3f);
                        float h = Mathf.Min(s * (flooded ? 1.6f : 1f), LevelMetrics.WallHeight - 0.1f);
                        float u = rng.Range(s / 2f + 0.1f, f.Length - s / 2f - 0.1f);
                        // the leaks of a flooded room run down from the ceiling, the rest sit low where the damp climbs
                        float yc = flooded ? LevelMetrics.WallHeight - 0.05f - h / 2f : rng.Range(h / 2f, Mathf.Max(h / 2f, 1.4f));
                        if (Inside(holes, u, s / 2f)) continue;
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.WallDecal, Ruin = true, Variant = flooded ? -1 : rng.Next(16), Rotation = rot,
                            Position = f.At(u) + f.Normal * (0.016f + 0.002f * (layer++ % 5)) + Vector3.up * yc, Scale = new Vector3(s, h, 1f),
                        });
                    }
                }
            }
        }

        internal static void PlanDecay(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            int nf = g.FloorDecay?.Length ?? 0, nw = g.WallDecay?.Length ?? 0, np = g.Posters?.Length ?? 0;
            if ((g.DecayDensity <= 0f || nf + nw == 0) && (g.PosterChance <= 0f || np == 0)) return;
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.Decor, 0));
            int layer = 0;
            List<(int floor, Rect area)> mounted = null;
            float Lift() => 0.002f * (layer++ % 6);              // overlapping decals never fight for the same depth

            if (nf > 0 && g.DecayDensity > 0f)
                foreach (var r in shell.Floors)
                {
                    var size = r.Max - r.Min;
                    int n = Count(rng, size.x * size.y * g.DecayDensity);
                    for (int i = 0; i < n; i++)
                    {
                        float s = Mathf.Min(rng.Range(1.6f, 4f), Mathf.Min(size.x, size.y) * 0.9f);
                        if (s < 0.5f) continue;
                        float x = rng.Range(r.Min.x + s * 0.5f, r.Max.x - s * 0.5f), z = rng.Range(r.Min.y + s * 0.5f, r.Max.y - s * 0.5f);
                        if (layout.VaultRoom >= 0 && layout.Plan.RoomAt(new Vector3(x, r.Y + 0.3f, z))?.Id == layout.VaultRoom) continue;
                        if (WallThingDecor.OverPlate(layout, new Vector3(x, r.Y, z), s * 0.5f)) continue; // a stain over a pressure plate hid what it is
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.FloorDecal, Variant = rng.Next(nf),
                            Position = new Vector3(x, r.Y + 0.014f + Lift(), z),
                            Rotation = Quaternion.AngleAxis(rng.Range(0f, 360f), Vector3.up) * Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            Scale = new Vector3(s, s, 1f),
                        });
                    }
                }

            foreach (var f in shell.Walls)
            {
                // full-height faces only (the wall under an inner window or a crawl way stands on the floor too: a poster hung in
                // the opening over it); the vault is clean steel
                if (f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f || f.Length < 1.2f || WallFaceDecor.InVault(f, layout)) continue;
                var holes = WindowHoles(f, shell);
                var rot = Quaternion.LookRotation(-f.Normal);
                if (nw > 0 && g.DecayDensity > 0f)
                {
                    int n = Count(rng, f.Length * g.DecayDensity * 0.6f);
                    for (int i = 0; i < n; i++)
                    {
                        int v = rng.Next(nw);
                        float aspect = Aspect(g.WallDecay[v]);
                        float s = Mathf.Min(rng.Range(0.9f, 2.2f), f.Length - 0.3f);
                        float h = Mathf.Min(s * aspect, LevelMetrics.WallHeight - 0.1f);
                        float u = rng.Range(s / 2f + 0.1f, f.Length - s / 2f - 0.1f);
                        if (Inside(holes, u, s / 2f)) continue;
                        // tall decals (leaks) run down from the ceiling, the rest sit low where dirt gathers
                        float yc = aspect > 1.4f ? LevelMetrics.WallHeight - 0.05f - h / 2f : rng.Range(h / 2f, Mathf.Max(h / 2f, 1.6f));
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.WallDecal, Variant = v, Rotation = rot,
                            Position = f.At(u) + f.Normal * (0.014f + Lift()) + Vector3.up * yc, Scale = new Vector3(s, h, 1f),
                        });
                    }
                }
                if (np > 0 && g.PosterChance > 0f && rng.Value() < g.PosterChance * Mathf.Min(1.5f, f.Length / 4f) && f.Length > 1.2f)
                {
                    float u = rng.Range(0.6f, f.Length - 0.6f);
                    if (Inside(holes, u, 0.4f)) continue;
                    var poster = new DecorPiece
                    {
                        Kind = DecorKind.Poster, Variant = rng.Next(np),
                        Rotation = rot * Quaternion.Euler(0f, 0f, rng.Range(-4f, 4f)),
                        Position = f.At(u) + f.Normal * 0.03f + Vector3.up * rng.Range(1.5f, 1.65f), Scale = new Vector3(0.75f, 1.06f, 1f),
                    };
                    mounted ??= WallThingDecor.Mounted(shell, layout);
                    if (!WallThingDecor.CoversMounted(poster, f, mounted)) list.Add(poster);
                }
            }
        }
    }
}
