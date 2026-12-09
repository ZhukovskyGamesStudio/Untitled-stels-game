using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The things that belong to furniture stand as they would (a book upright among books, a magazine leaning in its rack,
    /// boots on their soles on the shoe rack) and the furniture's grey filler (<see cref="PropFiller"/>, <see cref="FillerRules"/>):
    /// half the compartments by the house's seed, never where hidden loot appears, plain scenery.
    /// </summary>
    public class FillerTests
    {
        static readonly DressingSettings Always = new() { ToiletPaperChance = 1f, BinChance = 1f, SpotChance = 1f,
            SpotsPerPiece = 99, SpotsPerRoom = 999, SameInRoom = 999, SpotsPerHouse = 9999 };

        /// <summary>A bookcase's spots as the builder makes them now: a book standing on each of two boards.</summary>
        static PropSpots UprightSpots(PropKind kind)
        {
            if (kind != PropKind.Bookshelf) return null;
            var s = new GameObject("spots").AddComponent<PropSpots>();
            s.Items = new[] { "book", "book" };
            s.Points = new[] { new Vector3(-0.2f, 0.52f, 0f), new Vector3(0.15f, 1.02f, 0f) };
            s.Yaws = new[] { 0f, 0f };
            s.Poses = new[] { SpotPose.Upright, SpotPose.Upright };
            s.Tilts = new[] { 0f, 0f };
            return s;
        }

        /// <summary>The furniture's own spots are capped: one per piece, a few per room, one of a kind per room, a house's worth.</summary>
        [Test]
        public void SpotsAreCappedPerPieceRoomKindAndHouse()
        {
            var capped = new DressingSettings { SpotChance = 1f, ToiletPaperChance = 0f, BinChance = 0f };
            Assert.IsTrue(PropDressing.Allowed(0, 0, 0, 0, capped));
            Assert.IsFalse(PropDressing.Allowed(capped.SpotsPerPiece, 0, 0, 0, capped), "the piece has its own already");
            Assert.IsFalse(PropDressing.Allowed(0, capped.SpotsPerRoom, 0, 0, capped), "the room has enough");
            Assert.IsFalse(PropDressing.Allowed(0, 0, capped.SameInRoom, 0, capped), "this kind lies in the room already");
            Assert.IsFalse(PropDressing.Allowed(0, 0, 0, capped.SpotsPerHouse, capped), "the house has enough");
            foreach (var l in TestHouses.Offices())
            {
                var things = PropDressing.Plan(l, new System.Random(5), capped, UprightSpots);
                Assert.LessOrEqual(things.Count, capped.SpotsPerHouse);
                foreach (var g in things.GroupBy(t => t.Prop)) Assert.LessOrEqual(g.Count(), capped.SpotsPerPiece, "one piece");
                foreach (var g in things.GroupBy(t => l.RoomAt(l.Props[t.Prop].Position + Vector3.up * 0.3f)?.Id ?? -1))
                    Assert.LessOrEqual(g.Count(), capped.SpotsPerRoom, "one room");
            }
        }

        [Test]
        public void ABookStandsUprightOnItsBoardSpineOut()
        {
            int books = 0;
            var size = ItemCatalog.ModelSize(ItemCatalog.Book);
            foreach (var l in TestHouses.Offices())
                foreach (var t in PropDressing.Plan(l, new System.Random(5), Always, UprightSpots))
                {
                    if (t.Shape != ItemCatalog.Book) continue;
                    var p = l.Props[t.Prop];
                    Assert.AreEqual(PropKind.Bookshelf, p.Kind);
                    var forward = Quaternion.Euler(0f, p.RotationY, 0f) * Vector3.forward;
                    Assert.Greater(Vector3.Dot(t.Rotation * Vector3.right, Vector3.up), 0.99f, "the book's top is up");
                    Assert.Greater(Vector3.Dot(t.Rotation * Vector3.forward, forward), 0.99f, "its spine faces out of the bookcase");
                    Assert.Less(Mathf.Abs((t.Rotation * Vector3.up).y), 0.05f, "its thickness runs along the board");
                    var b = PropDressing.Turned(t.Rotation, size);
                    b.center += t.Position;
                    float board = p.Position.y + (t.Spot == 0 ? 0.52f : 1.02f);
                    Assert.AreEqual(board, b.min.y, 0.01f, "it stands on its board, not in it or over it");
                    var foot = Furnisher.FootAt(p.Kind, p.Position, p.RotationY);
                    foreach (var c in new[] { new Vector2(b.min.x, b.min.z), new Vector2(b.max.x, b.max.z), new Vector2(b.min.x, b.max.z), new Vector2(b.max.x, b.min.z) })
                        Assert.IsTrue(Rect.MinMaxRect(foot.xMin - 0.01f, foot.yMin - 0.01f, foot.xMax + 0.01f, foot.yMax + 0.01f).Contains(c), $"a book's corner {c} out of its bookcase {foot}");
                    books++;
                }
            Assert.Greater(books, 0, "the offices have bookcases");
        }

        [Test]
        public void AMagazineLeansBackInItsRack()
        {
            var size = ItemCatalog.ModelSize(System.Array.FindIndex(ItemCatalog.Shapes, s => s.Id == "magazine"));
            var (rot, offset) = PropDressing.Pose(SpotPose.Leaning, 13f, 0f, size);
            var cover = rot * Vector3.up;
            var top = rot * Vector3.right;
            Assert.Greater(cover.z, 0.95f, "the cover faces out of the rack");
            Assert.Greater(cover.y, 0.1f, "and a little up: it leans back");
            Assert.Greater(top.y, 0.95f, "its top end is up");
            Assert.Less(top.z, -0.1f, "tipped back against the board");
            var b = PropDressing.Turned(rot, size);
            Assert.AreEqual(0f, b.min.y + offset.y, 1e-4f, "its lowest edge on the spot");
            Assert.AreEqual(0f, b.center.x + offset.x, 1e-4f);
            Assert.AreEqual(0f, b.center.z + offset.z, 1e-4f);
        }

        [Test]
        public void AFlatThingLiesAsBefore()
        {
            var (rot, offset) = PropDressing.Pose(SpotPose.Flat, 0f, 90f, ItemCatalog.ModelSize(ItemCatalog.Boots));
            Assert.Greater(Vector3.Dot(rot * Vector3.up, Vector3.up), 0.999f, "the boots on their soles");
            Assert.AreEqual(Vector3.zero, offset, "a flat thing's pivot is its bottom's middle");
        }

        [Test]
        public void TheGreyStandInsStepAsideWhereTheRealThingLies()
        {
            var l = TestHouses.Offices()[0];
            var things = PropDressing.Plan(l, new System.Random(9), Always, UprightSpots);
            var dressed = PropDressing.Dressed(things);
            foreach (var t in things.Where(t => t.Spot >= 0))
                Assert.IsTrue(dressed[t.Prop].Contains(t.Spot));
            Assert.AreEqual(things.Count(t => t.Spot >= 0), dressed.Values.Sum(s => s.Count));
            Assert.IsFalse(things.Any(t => t.Spot >= 0 && l.Props[t.Prop].Kind != PropKind.Bookshelf));
            var stream = PropDressing.Stream(l);
            var again = PropDressing.Stream(l);
            Assert.AreEqual(stream.Next(), again.Next(), "every peer draws the same dressing");
        }

        [Test]
        public void HalfTheCompartmentsHoldFillerByTheHousesSeed()
        {
            int filled = 0, all = 0, differ = 0;
            for (int seed = 1; seed <= 20; seed++)
                for (int prop = 0; prop < 200; prop++)
                    for (int part = 0; part < 6; part++)
                    {
                        bool f = FillerRules.Fills(seed, prop, part, 0.5f);
                        Assert.AreEqual(f, FillerRules.Fills(seed, prop, part, 0.5f), "the same on every peer");
                        if (f != FillerRules.Fills(seed + 1000, prop, part, 0.5f)) differ++;
                        Assert.IsFalse(FillerRules.Fills(seed, prop, part, 0f));
                        Assert.IsTrue(FillerRules.Fills(seed, prop, part, 1f));
                        filled += f ? 1 : 0;
                        all++;
                    }
            Assert.AreEqual(0.5f, filled / (float)all, 0.03f, "about half");
            Assert.Greater(differ, all / 4, "another house fills other compartments");
            for (int n = 1; n < 5; n++)
                for (int prop = 0; prop < 50; prop++)
                    Assert.That(FillerRules.Pick(7, prop, 3, n), Is.InRange(0, n - 1));
        }

        [Test]
        public void TheStripsKeepTheMiddleFree()
        {
            var both = FillerRules.Strips(-0.3f, 0.3f, 0);
            Assert.AreEqual(2, both.Count);
            Assert.Greater(both[1].a - both[0].b, FillerRules.MiddleMin - 1e-4f);
            Assert.AreEqual(1, FillerRules.Strips(-0.3f, 0.3f, 1).Count);
            Assert.Less(FillerRules.Strips(-0.3f, 0.3f, 1)[0].b, 0f, "the left one");
            Assert.Greater(FillerRules.Strips(-0.3f, 0.3f, 2)[0].a, 0f, "the right one");
            Assert.AreEqual(1, FillerRules.Strips(-0.12f, 0.12f, 0).Count, "too narrow for both: one side");
            Assert.IsEmpty(FillerRules.Strips(-0.08f, 0.08f, 0), "too narrow for any");
        }

        /// <summary>The zones of filler a builder would make for these strips over a compartment (all its height and depth).</summary>
        static List<Bounds> Zones(float x0, float x1, int look, bool drawer, float y0, float y1, float z0, float z1)
        {
            var list = new List<Bounds>();
            foreach (var (a, b) in FillerRules.Strips(x0, x1, look, drawer))
            {
                var z = new Bounds();
                z.SetMinMax(new Vector3(a, y0, z0), new Vector3(b, y1, z1));
                list.Add(z);
            }
            return list;
        }

        [Test]
        public void HiddenLootNeverMeetsTheFiller()
        {
            int clear = 0, blocked = 0;
            var fwd = Vector3.forward;
            foreach (float width in new[] { 0.3f, 0.45f, 0.6f, 0.9f })
                foreach (bool drawer in new[] { false, true })
                    for (int look = 0; look < 3; look++)
                    {
                        const float depth = 0.44f;
                        Bounds part;
                        List<Bounds> zones;
                        if (drawer)
                        {
                            part = new Bounds(new Vector3(0f, 0.62f, 0f), new Vector3(width, 0.16f, depth));
                            float floor = StorageMath.DrawerFloor(part, 0f);
                            zones = Zones(-width / 2f + 0.03f, width / 2f - 0.03f, look, true, floor, floor + 0.07f, -depth / 2f + 0.02f, depth / 2f - 0.08f);
                        }
                        else
                        {
                            part = new Bounds(new Vector3(0f, 0.5f, 0.23f), new Vector3(width, 0.9f, 0.02f)); // the door's panel
                            zones = Zones(-width / 2f + 0.03f, width / 2f - 0.03f, look, false, 0.06f, 0.68f, 0.23f - depth + 0.04f, 0.205f);
                        }
                        for (int shape = 0; shape < ItemCatalog.Shapes.Length; shape++)
                        {
                            var size = ItemCatalog.ModelSize(shape);
                            if (!StorageMath.Fits(size, part, fwd, depth, drawer)) continue;
                            if (!FillerRules.Clear(FillerRules.LootBox(size, part, fwd, depth, drawer, 0f), zones)) { blocked++; continue; }
                            // where it really appears, worked out again corner by corner: in none of the filler
                            var (pos, rot) = StorageMath.LootPose(size, part, fwd, depth, drawer);
                            if (drawer) pos -= fwd * StorageMath.Travel(depth);
                            for (int k = 0; k < 8; k++)
                            {
                                // (5 mm in from each face: a touch is no clash — FillerRules.Clear lets 4 mm by)
                                float ix = Mathf.Min(0.005f, size.x / 4f), iy = Mathf.Min(0.005f, size.y / 4f), iz = Mathf.Min(0.005f, size.z / 4f);
                                var corner = pos + rot * new Vector3((k & 1) == 0 ? -size.x / 2f + ix : size.x / 2f - ix, (k & 2) == 0 ? iy : size.y - iy, (k & 4) == 0 ? -size.z / 2f + iz : size.z / 2f - iz);
                                foreach (var z in zones)
                                    Assert.IsFalse(z.Contains(corner), $"{ItemCatalog.Shapes[shape].Id} hidden in a {(drawer ? "drawer" : "cupboard")} {width} m wide (look {look}) reaches into the filler at {corner}");
                            }
                            clear++;
                        }
                    }
            Assert.Greater(clear, 100, "small things still hide where filler is");
            Assert.Greater(blocked, 0, "a wide thing does not hide in a compartment with filler at its sides");
            // the pills fit beside the filler of any compartment wide enough for filler at all
            var pills = ItemCatalog.ModelSize(System.Array.FindIndex(ItemCatalog.Shapes, s => s.Id == "pills"));
            var narrow = new Bounds(new Vector3(0f, 0.5f, 0.23f), new Vector3(0.3f, 0.9f, 0.02f));
            Assert.IsTrue(FillerRules.Clear(FillerRules.LootBox(pills, narrow, fwd, 0.44f, false, 0f), Zones(-0.12f, 0.12f, 0, false, 0.06f, 0.68f, -0.17f, 0.205f)));
        }

        // ------------------------------------------------------------------ the built prefabs (Stealth → Build Missing Assets / REBUILD=…)

        static GameObject Prop(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");

        [Test]
        public void TheFillerIsSceneryAndKeepsToItsZones()
        {
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            int withFiller = 0;
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
            {
                var prefab = art.Prop(kind);
                if (prefab == null || !prefab.TryGetComponent<PropFiller>(out var filler)) continue;
                withFiller++;
                var storage = prefab.GetComponent<Storage>();
                foreach (var set in filler.Sets)
                {
                    Assert.IsNotNull(set.Root, $"{kind}: a set without its looks");
                    Assert.IsEmpty(set.Root.GetComponentsInChildren<Collider>(true), $"{kind}: filler with a collider");
                    Assert.IsEmpty(set.Root.GetComponentsInChildren<Interactable>(true), $"{kind}: filler one can use");
                    Assert.IsEmpty(set.Root.GetComponentsInChildren<WorldItem>(true), $"{kind}: filler that is loot");
                    foreach (var r in set.Root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        Assert.IsFalse(r.gameObject.activeSelf, $"{kind}: a look shown before the house picks it");
                        foreach (var m in r.sharedMaterials) Assert.That(m.name, Is.EqualTo("Filler").Or.EqualTo("FillerPale"), $"{kind}: filler of another material");
                    }
                    if (set.Part < 0) continue;
                    Assert.IsNotNull(storage, $"{kind}: compartment filler on what does not open");
                    Assert.IsNotEmpty(set.Zones, $"{kind}: compartment {set.Part}'s filler says nowhere where it stands");
                    // each look's mesh inside its zones (a centimetre's slack), with the parts closed
                    for (int look = 0; look < set.Root.childCount; look++)
                    {
                        if (!set.Root.GetChild(look).TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                        var zones = set.Zones.Where((z, i) => set.ZoneLook[i] == look).ToList();
                        Assert.IsNotEmpty(zones, $"{kind}: look {look} of compartment {set.Part} has filler and no zone");
                        var toRoot = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                        foreach (var v in mf.sharedMesh.vertices)
                        {
                            var p = toRoot.MultiplyPoint3x4(v);
                            Assert.IsTrue(zones.Any(z => { z.Expand(0.04f); return z.Contains(p); }), $"{kind}: compartment {set.Part}'s filler at {p} out of its zones");
                        }
                    }
                }
            }
            Assert.Greater(withFiller, 10, "the bookcases, the racks and what opens have filler");
            foreach (var name in new[] { "Bookshelf", "TallBookcase", "MagazineRack", "ShoeRack", "Cabinet", "Fridge", "Wardrobe" })
                Assert.IsNotNull(Prop(name)?.GetComponent<PropFiller>(), $"{name} has no filler");
        }

        [Test]
        public void ThePlainBootsStandOnTheShoeRacksTop()
        {
            var prefab = Prop("ShoeRack");
            Assert.IsNotNull(prefab);
            var spots = prefab.GetComponent<PropSpots>();
            Assert.IsNotNull(spots);
            Assert.IsNotEmpty(spots.Items);
            var size = ItemCatalog.ModelSize(ItemCatalog.Boots);
            var go = Object.Instantiate(prefab, new Vector3(0f, 500f, 0f), Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                for (int k = 0; k < spots.Items.Length; k++)
                {
                    Assert.AreEqual("boots", spots.Items[k], "the plain boots, not the jumping ones");
                    Assert.AreEqual(SpotPose.Flat, spots.PoseOf(k));
                    var (rot, offset) = PropDressing.Pose(spots.PoseOf(k), spots.TiltOf(k), spots.Yaws[k], size);
                    Assert.Greater(Vector3.Dot(rot * Vector3.up, Vector3.up), 0.99f, "on their soles");
                    var b = PropDressing.Turned(rot, size);
                    var centre = go.transform.TransformPoint(spots.Points[k] + offset + Vector3.up * 0.02f) + b.center;
                    var hits = Physics.OverlapBox(centre, b.extents * 0.95f, Quaternion.identity).Where(c => c.transform.IsChildOf(go.transform)).ToArray();
                    Assert.IsEmpty(hits, $"a pair of boots on spot {k} would stand in the rack's {string.Join(", ", hits.Select(h => h.name))}");
                    Assert.IsTrue(Physics.Raycast(centre, Vector3.down, out var floor, 0.4f) && floor.collider.transform.IsChildOf(go.transform), "with the rack under them");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
