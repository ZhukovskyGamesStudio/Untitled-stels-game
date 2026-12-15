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
    /// boots on their soles on the shoe rack) and the furniture's filler (<see cref="PropFiller"/>, <see cref="FillerRules"/>):
    /// only the books of a bookcase and the magazines of a rack, in muted covers, plain scenery — nothing grey in what opens.
    /// </summary>
    public class FillerTests
    {
        static readonly DressingSettings Always = new() { ToiletPaperChance = 1f, BinChance = 1f, SpotChance = 1f,
            SpotsPerPiece = 99, SpotsPerRoom = 999, SameInRoom = 999, SpotsPerHouse = 9999 };

        /// <summary>A bookcase's spots as the builder makes them now: a book standing on each of two boards.</summary>
        static SpotSet UprightSpots(PropKind kind) => kind != PropKind.Bookshelf ? null
            : new SpotSet(new[] { "book", "book" }, new[] { new Vector3(-0.2f, 0.52f, 0f), new Vector3(0.15f, 1.02f, 0f) }, new[] { 0f, 0f },
                          new[] { SpotPose.Upright, SpotPose.Upright }, new[] { 0f, 0f });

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
                    var foot = PropFootprints.FootAt(p.Kind, p.Position, p.RotationY);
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
        public void TheStandInsStepAsideWhereTheRealThingLies()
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
        public void EveryPeerShowsTheSameLook()
        {
            for (int n = 1; n < 5; n++)
                for (int prop = 0; prop < 50; prop++)
                {
                    Assert.That(FillerRules.Pick(7, prop, 3, n), Is.InRange(0, n - 1));
                    Assert.AreEqual(FillerRules.Pick(7, prop, 3, n), FillerRules.Pick(7, prop, 3, n));
                }
        }

        // ------------------------------------------------------------------ the built prefabs (Stealth → Build Missing Assets / REBUILD=…)

        static GameObject Prop(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");

        [Test]
        public void TheFillerIsBooksAndMagazinesInMutedCovers()
        {
            var art = TestAssets.LevelArt;
            var tones = new HashSet<string>(PropFiller.Tones);
            var kinds = new List<PropKind>();
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
            {
                var prefab = art.Prop(kind);
                if (prefab == null || !prefab.TryGetComponent<PropFiller>(out var filler)) continue;
                kinds.Add(kind);
                foreach (var set in filler.Sets)
                {
                    Assert.IsNotNull(set.Root, $"{kind}: a set without its looks");
                    Assert.IsEmpty(set.Root.GetComponentsInChildren<Collider>(true), $"{kind}: filler with a collider");
                    Assert.IsEmpty(set.Root.GetComponentsInChildren<Interactable>(true), $"{kind}: filler one can use");
                    Assert.IsEmpty(set.Root.GetComponentsInChildren<WorldItem>(true), $"{kind}: filler that is loot");
                    foreach (var r in set.Root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        Assert.IsFalse(r.gameObject.activeSelf, $"{kind}: a look shown before the house picks it");
                        foreach (var m in r.sharedMaterials) Assert.IsTrue(tones.Contains(m.name), $"{kind}: filler in {m.name}, not a muted cover");
                    }
                }
            }
            // (user, 2026-12-14: grey things in drawers and cupboards misled the players — only the books and the magazines stay)
            CollectionAssert.AreEquivalent(new[] { PropKind.Bookshelf, PropKind.TallBookcase, PropKind.MagazineRack }, kinds, "the furniture with filler");
            foreach (var name in new[] { "Cabinet", "Fridge", "Desk", "Lockers" })
                Assert.IsNull(Prop(name)?.GetComponentInChildren<PropFiller>(true), $"{name}: filler in what opens");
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
