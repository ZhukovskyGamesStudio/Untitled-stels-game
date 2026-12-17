using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The house's own grounds (<see cref="YardPlan"/>): paths from the doors to the street, car parks, lawns and trees,
    /// nothing on the house, its doors or its shafts, everything on the plot, the same from the same seed.
    /// </summary>
    public class YardPlanTests
    {
        const float Res = HousePlan.Res;

        /// <summary>
        /// An L-shaped house 30 x 24 m, its street to the south (front 0): the wing along the west and the block along the
        /// north leave an 18 x 14 m court open to the street, a door from the wing into it, another out of the back.
        /// </summary>
        public static YardSite LHouse(int seed, HouseKind kind = HouseKind.Office)
        {
            var house = new Rect(0f, 0f, 30f, 24f);
            var site = new YardSite { House = house, Front = 0, Kind = kind, Seed = seed, Built = new bool[60, 48] };
            for (int x = 0; x < 60; x++)
                for (int z = 0; z < 48; z++)
                    site.Built[x, z] = x < 24 || z >= 28;
            site.Lot = CityPlan.LotOf(house, 0, seed);
            site.Doors.Add(new YardDoor { At = new Vector2(12f, 7f), Out = Vector2.right, Width = 1.8f });
            site.Doors.Add(new YardDoor { At = new Vector2(20f, 24f), Out = Vector2.up, Width = 1.8f });
            site.Keep.Add(new Rect(4f, 4f, 1.5f, 1.5f));
            return site;
        }

        static IEnumerable<(string name, YardSite site)> Houses()
        {
            foreach (var (kind, level, l) in TestHouses.Kinds(3)) // (the houses other tests make too)
            {
                var house = new Rect(0f, 0f, l.SizeX, l.SizeZ);
                int front = CityPlan.FrontOf(l);
                yield return ($"{kind} (seed {l.Seed})", YardSite.Of(l, front, CityPlan.LotOf(house, front, l.Seed)));
            }
            for (int seed = 1; seed <= 4; seed++) yield return ($"L house {seed}", LHouse(seed));
        }

        static bool Built(YardSite s, Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - s.House.xMin) / Res), z = Mathf.FloorToInt((p.y - s.House.yMin) / Res);
            return x >= 0 && z >= 0 && x < s.Built.GetLength(0) && z < s.Built.GetLength(1) && s.Built[x, z];
        }

        /// <summary>Whether a rectangle (world x/z) covers any built cell of the house or a kept spot.</summary>
        static bool OnHouse(YardSite s, Rect r)
        {
            foreach (var k in s.Keep)
                if (k.Overlaps(r)) return true;
            for (float x = Mathf.Floor(r.xMin / Res) * Res + Res / 2f; x < r.xMax; x += Res)
                for (float z = Mathf.Floor(r.yMin / Res) * Res + Res / 2f; z < r.yMax; z += Res)
                    if (Built(s, new Vector2(Mathf.Clamp(x, r.xMin + 1e-3f, r.xMax - 1e-3f), Mathf.Clamp(z, r.yMin + 1e-3f, r.yMax - 1e-3f)))) return true;
            return false;
        }

        static Rect Flat(Bounds b) => new(b.min.x, b.min.z, b.size.x, b.size.z);

        static Rect Shrink(Rect r, float by) => new(r.xMin + by, r.yMin + by, Mathf.Max(0f, r.width - 2f * by), Mathf.Max(0f, r.height - 2f * by));

        [Test]
        public void NothingStandsOnTheHouseItsDoorsOrItsShafts()
        {
            foreach (var (name, site) in Houses()) NothingOnTheHouse(name, site);
        }

        public static void NothingOnTheHouse(string name, YardSite site)
        {
            {
                var city = new City();
                var yard = YardPlan.Make(site, city);
                foreach (var b in city.Boxes)
                    Assert.IsFalse(OnHouse(site, Shrink(Flat(b.Bounds), 0.01f)), $"{name}: a {b.Top} box at {b.Center} lies on the house");
                foreach (var p in city.Props)
                    Assert.IsFalse(Built(site, new Vector2(p.Position.x, p.Position.z)), $"{name}: {p.Kind} at {p.Position} stands in the house");
                foreach (var s in city.Solids)
                {
                    var r = Shrink(Flat(s), 0.01f);
                    Assert.IsFalse(OnHouse(site, r), $"{name}: a solid at {s.center} is in the house");
                    foreach (var a in yard.Aprons)
                        Assert.IsFalse(a.Overlaps(r), $"{name}: a solid at {s.center} blocks a door's apron {a}");
                }
            }
        }

        [Test]
        public void EveryDoorHasAClearPathToTheStreet()
        {
            int paths = 0;
            foreach (var (name, site) in Houses()) paths += ClearPaths(name, site);
            Assert.Greater(paths, 3, "doors that open onto the plot");
        }

        /// <summary>Checks every door that can reach the street has a clear footpath there; returns how many such doors.</summary>
        public static int ClearPaths(string name, YardSite site)
        {
            int paths = 0;
            {
                var city = new City();
                var yard = YardPlan.Make(site, city);
                var solids = city.Solids.Select(s => Shrink(Flat(s), 0.01f)).ToList();
                bool Walk(int i, int j, bool pathsOnly)
                {
                    var c = yard.At(i, j);
                    if (c is YardCell.Out or YardCell.House) return false;
                    if (pathsOnly && c is not (YardCell.Path or YardCell.Apron or YardCell.Drive)) return false;
                    var r = yard.CellRect(i, j);
                    return !pathsOnly || !solids.Any(s => s.Overlaps(r));
                }
                bool Reaches(Vector2Int from, bool pathsOnly)
                {
                    var seen = new HashSet<Vector2Int> { from };
                    var queue = new Queue<Vector2Int>();
                    queue.Enqueue(from);
                    while (queue.Count > 0)
                    {
                        var c = queue.Dequeue();
                        if (yard.OnStreet(c.x, c.y) || yard.OnAlley(c.x, c.y)) return true;
                        foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                        {
                            var n = c + d;
                            if (seen.Contains(n) || !Walk(n.x, n.y, pathsOnly)) continue;
                            seen.Add(n);
                            queue.Enqueue(n);
                        }
                    }
                    return false;
                }
                foreach (var door in yard.DoorCells)
                {
                    if (!Reaches(door, false)) continue; // a closed courtyard: nowhere to go
                    paths++;
                    Assert.IsTrue(Reaches(door, true), $"{name}: the door at cell {door} has no clear footpath to the street");
                }
            }
            return paths;
        }

        [Test]
        public void EverythingStaysOnThePlot()
        {
            foreach (var (name, site) in Houses()) OnThePlot(name, site);
        }

        public static void OnThePlot(string name, YardSite site)
        {
            {
                var city = new City();
                var yard = YardPlan.Make(site, city);
                // (doors on the building line: less than 2.5 m of the plot before them)
                bool OnLine(YardDoor d) { var cell = yard.CellOf(d.At + d.Out * 2.25f); return d.Street != StreetDoor.Plain && (!yard.In(cell.x, cell.y) || yard.At(d.At + d.Out * 2.25f) == YardCell.Out); }
                var lot = new Rect(site.Lot.xMin - 0.05f, site.Lot.yMin - 0.05f, site.Lot.width + 0.1f, site.Lot.height + 0.1f);
                foreach (var b in city.Boxes)
                {
                    var r = Flat(b.Bounds);
                    // (a hospital's canopy hangs over the pavement where its doors are on the building line)
                    if (b.Bounds.min.y > 2f && site.Doors.Any(d => OnLine(d) && Vector2.Distance(d.At, r.center) < 8f)) continue;
                    Assert.IsTrue(lot.Contains(r.min) && lot.Contains(r.max), $"{name}: a {b.Top} box {r} leaves the plot {site.Lot}");
                }
                foreach (var p in city.Props)
                    Assert.IsTrue(lot.Contains(new Vector2(p.Position.x, p.Position.z)), $"{name}: {p.Kind} at {p.Position} is off the plot {site.Lot}");
                foreach (var s in city.Solids)
                    Assert.IsTrue(lot.Contains(new Vector2(s.min.x, s.min.z)) && lot.Contains(new Vector2(s.max.x, s.max.z)), $"{name}: a solid at {s.center} leaves the plot");
            }
        }

        [Test]
        public void TheLHousesCourtGetsAPathACarParkALawnAndTrees()
        {
            int parks = 0, trees = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var city = new City();
                var yard = YardPlan.Make(LHouse(seed), city);
                Assert.AreEqual(2, yard.DoorCells.Count, "both doors open onto the plot");
                Assert.AreEqual(2, yard.Paths.Count, $"seed {seed}: a path from each door");
                Assert.IsTrue(yard.OnStreet(yard.Paths[0][^1].x, yard.Paths[0][^1].y), $"seed {seed}: the court's door goes to the street, not round the back");
                Assert.IsTrue(yard.Lawns.Count > 0, $"seed {seed}: lawns");
                Assert.IsTrue(city.Ground.Count > 0, "the lawns are walked on");
                parks += yard.CarParks.Count;
                trees += city.Props.Count(p => p.Kind is CityPropKind.TreeA or CityPropKind.TreeB or CityPropKind.TreeC);
                foreach (var p in city.Props.Where(p => CityPlan.IsCar(p.Kind)))
                    Assert.IsTrue(yard.CarParks.Any(c => c.Area.Contains(new Vector2(p.Position.x, p.Position.z))), $"seed {seed}: a car at {p.Position} outside a car park");
            }
            Assert.Greater(parks, 2, "car parks in the court");
            Assert.Greater(trees, 6, "trees on the lawns");
        }

        [Test]
        public void TreesKeepOffTheWindowsAndLampsDoNotLightTheHouse()
        {
            foreach (var (name, site) in Houses()) OffTheWindows(name, site);
        }

        public static void OffTheWindows(string name, YardSite site)
        {
            var settings = new YardSettings();
            {
                var city = new City();
                YardPlan.Make(site, city, settings);
                foreach (var p in city.Props.Where(p => p.Kind is CityPropKind.TreeA or CityPropKind.TreeB or CityPropKind.TreeC))
                {
                    var spot = new Vector2(p.Position.x, p.Position.z);
                    float keep = settings.TreeClearance - 0.3f;
                    Assert.IsFalse(OnHouse(site, new Rect(spot - Vector2.one * keep, Vector2.one * 2f * keep)), $"{name}: a tree at {p.Position} crowds the house");
                }
                float pool = YardPlan.LampLight * Mathf.Tan(YardPlan.LampCone / 2f * Mathf.Deg2Rad);
                foreach (var l in city.Lamps)
                {
                    float r = (l.y - CityPlan.WalkTop) * Mathf.Tan(YardPlan.LampCone / 2f * Mathf.Deg2Rad) + 0.2f;
                    Assert.Less(r, pool + 0.4f);
                    Assert.IsFalse(OnHouse(site, new Rect(l.x - r, l.z - r, 2f * r, 2f * r)), $"{name}: the lamp at {l} lights the house");
                }
                Assert.LessOrEqual(city.Lamps.Count, settings.MaxLitLamps);
            }
        }

        [Test]
        public void ThePlotIsTheCitysLot([Values(0, 1, 2, 3)] int front)
        {
            // the plot runs from neighbour to neighbour and from the building line back to the alley: the house is in it
            var house = new Rect(0f, 0f, 34f, 22f);
            var lot = CityPlan.LotOf(house, front, 7);
            Assert.AreEqual(CityPlan.Make(house, front, 3, 7).Lot, lot, "the city's own lot");
            // (the house's front is on the plot's street edge: Rect.Contains leaves out its max edge, so a hair's margin)
            var near = new Rect(lot.xMin - 1e-3f, lot.yMin - 1e-3f, lot.width + 2e-3f, lot.height + 2e-3f);
            Assert.IsTrue(near.Contains(house.min) && near.Contains(house.max), $"front {front}: the house on its plot {lot}");
            float depth = front % 2 == 0 ? lot.height : lot.width, wide = front % 2 == 0 ? lot.width : lot.height;
            Assert.AreEqual((front % 2 == 0 ? house.height : house.width) + 2f, depth, 1e-3f, "back to the alley's kerb");
            Assert.That(wide - (front % 2 == 0 ? house.width : house.height), Is.InRange(6f, 12f), "the alleys to the neighbours on both sides");
        }

        [Test]
        public void TheYardIsTheSameFromTheSameSeedAndDiffersByKind()
        {
            var a = new City();
            var b = new City();
            YardPlan.Make(LHouse(42), a);
            YardPlan.Make(LHouse(42), b);
            Assert.AreEqual(a.Props.Count, b.Props.Count);
            Assert.AreEqual(a.Boxes.Count, b.Boxes.Count);
            for (int i = 0; i < a.Props.Count; i++)
            {
                Assert.AreEqual(a.Props[i].Kind, b.Props[i].Kind);
                Assert.AreEqual(a.Props[i].Position, b.Props[i].Position);
                Assert.AreEqual(a.Props[i].Paint, b.Props[i].Paint);
            }
            // the garage's yard is cars behind a fence, the flats' lawns, trees and a bike rack — summed over a few seeds
            int Count(HouseKind kind, System.Func<CityProp, bool> what)
            {
                int n = 0;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var c = new City();
                    YardPlan.Make(LHouse(seed, kind), c);
                    n += c.Props.Count(what);
                }
                return n;
            }
            Assert.Greater(Count(HouseKind.Garage, p => CityPlan.IsCar(p.Kind)), Count(HouseKind.Abandoned, p => CityPlan.IsCar(p.Kind)), "more cars at the garage");
            Assert.Greater(Count(HouseKind.Abandoned, p => p.Kind == CityPropKind.Bush), Count(HouseKind.Garage, p => p.Kind == CityPropKind.Bush), "the abandoned yard is overgrown");
            Assert.AreEqual(0, Count(HouseKind.Abandoned, p => p.Kind == CityPropKind.PathLamp), "no lamps at the abandoned station");
        }
    }
}
