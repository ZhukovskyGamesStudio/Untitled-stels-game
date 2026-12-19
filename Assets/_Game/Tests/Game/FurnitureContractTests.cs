using System.Text.RegularExpressions;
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
    /// The furniture's contract with the player: what looks like it opens, opens (every piece of <see cref="PropOpening.Opens"/>
    /// has moving parts, named so <see cref="Storage"/> moves them), and nothing baked into a model looks like a thing to take
    /// (a loose keyboard, a book, shoes, clothes) — such things are spots where the real item lies now and then
    /// (<see cref="PropSpots"/>). Both came apart before: each model decided for itself, and nothing checked.
    /// </summary>
    public class FurnitureContractTests
    {
        static IEnumerable<(PropKind kind, GameObject prefab)> Props()
        {
            var art = TestAssets.LevelArt;
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
            {
                var prefab = art.Prop(kind);
                if (prefab != null) yield return (kind, prefab);
            }
        }

        [Test]
        public void WhatOpensHasPartsThatMove()
        {
            var bad = new List<string>();
            foreach (var (kind, prefab) in Props())
            {
                if (!PropOpening.Opens.Contains(kind)) continue;
                int parts = prefab.GetComponentsInChildren<Transform>(true).Count(t => StorageMath.ParsePart(t.name, out _, out _, out _));
                if (parts == 0) bad.Add(kind.ToString());
            }
            Assert.IsEmpty(bad, "these open but their models have no BodyDoor/BodyDrawer/BodyFlap/BodySash: " + string.Join(", ", bad));
        }

        /// <summary>
        /// Pieces with doors, drawers or fronts that are drawn shut for good, on purpose: what nobody would search (a fuse
        /// box, a copier) or what is not furniture to open. Everything else that shows a door or a drawer opens.
        /// </summary>
        static readonly HashSet<PropKind> FixedFronts = new()
        {
            PropKind.CoffeeMachine,  // (its front panel: an appliance's face, not a door)
            PropKind.ArcadeMachine,  // (the coin door: locked, nobody searches it)
            PropKind.DrumKit,        // (the bass drum's front head)
            PropKind.InfoKiosk,      // (its screen's housing)
            PropKind.Ventilator,     // (its front: the machine's panel with the screen, not a door)
            PropKind.ChartingCart,   // (its locked medication bin's front: it does not open)
        };

        /// <summary>
        /// 2026-12-04 play: a lab bench with four drawers and a cupboard, a glass-door medicine fridge — they looked like
        /// storage and did not open. A part named for a door, a drawer or a front is a moving part (Items.Storage), unless
        /// the piece is one of <see cref="FixedFronts"/>.
        /// </summary>
        [Test]
        public void WhatLooksLikeItOpensOpens()
        {
            var bad = new List<string>();
            foreach (var (kind, prefab) in Props())
            {
                if (PropOpening.Opens.Contains(kind) || FixedFronts.Contains(kind)) continue;
                var shut = prefab.GetComponentsInChildren<Renderer>(true).Select(r => r.name)
                    .Where(n => !StorageMath.ParsePart(n, out _, out _, out _) && (n.Contains("Door") || n.Contains("Drawer") || n.Contains("Front")))
                    .Distinct().ToList();
                if (shut.Count > 0) bad.Add($"{kind} ({string.Join(" ", shut.Take(4))})");
            }
            Assert.IsEmpty(bad, "these show doors or drawers that do not open (make them open, or list them in FixedFronts): " + string.Join(", ", bad));
        }

        [Test]
        public void ThePartsAreNumberedOncePerModel()
        {
            foreach (var (kind, prefab) in Props())
            {
                var seen = new HashSet<int>();
                foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                    if (StorageMath.ParsePart(t.name, out _, out int n, out _))
                        Assert.IsTrue(seen.Add(n), $"{kind}: two moving parts numbered {n}");
            }
        }

        /// <summary>Keyboards that are part of a console, not things lying on a desk.</summary>
        static readonly HashSet<PropKind> BuiltInKeyboards = new() { PropKind.Terminal, PropKind.ConsoleDesk };

        [Test]
        public void NothingBakedInLooksLikeAThingToTake()
        {
            var bad = new List<string>();
            foreach (var (kind, prefab) in Props())
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name;
                    bool loose = n.StartsWith("Loose") || n.StartsWith("garment_") || (n.StartsWith("Keys") && !BuiltInKeyboards.Contains(kind));
                    if (loose) bad.Add($"{kind}/{n}");
                }
            Assert.IsEmpty(bad, "loose things baked into furniture (name them Loose<Item>{n}: the builder makes spots of them): " + string.Join(", ", bad.Take(30)));
        }

        [Test]
        public void TheSpotsNameRealItems()
        {
            foreach (var (kind, prefab) in Props())
            {
                var spots = prefab.GetComponent<PropSpots>();
                if (spots == null) continue;
                Assert.AreEqual(spots.Items.Length, spots.Points.Length, kind.ToString());
                foreach (var id in spots.Items)
                    Assert.IsTrue(System.Array.Exists(ItemCatalog.Shapes, s => s.Id == id), $"{kind}: a spot for '{id}', which is no item");
            }
        }

        /// <summary>The lamp table's book was part of its model and could not be taken (2026-12-19): the real one fits there, beside the lamp and whole on the top.</summary>
        [Test]
        public void ARealBookLiesOnTheLampTable()
        {
            var prefab = TestAssets.LevelArt.Prop(PropKind.SideTable);
            Assert.IsFalse(prefab.GetComponentsInChildren<Renderer>(true).Any(r => r.name.StartsWith("Trim")), "the model has a book of its own");
            var spots = prefab.GetComponent<PropSpots>();
            Assert.IsNotNull(spots, "no place for a book");
            Assert.AreEqual(new[] { "book" }, spots.Items);
            var size = ItemCatalog.ModelSize(ItemCatalog.Book);
            var go = Object.Instantiate(prefab, new Vector3(0f, 500f, 0f), Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                foreach (float turn in new[] { -6f, 0f, 6f }) // (as far as PropDressing turns a thing that lies flat)
                {
                    var (rot, offset) = PropDressing.Pose(SpotPose.Flat, 0f, spots.Yaws[0] + turn, size);
                    var at = go.transform.TransformPoint(spots.Points[0] + offset + Vector3.up * 0.004f);
                    var hits = Physics.OverlapBox(at + Vector3.up * size.y / 2f, size / 2f * 0.98f, rot).Where(c => c.transform.IsChildOf(go.transform)).ToArray();
                    Assert.IsEmpty(hits, $"turned {turn}: the book would lie in {string.Join(", ", hits.Select(h => h.name))}");
                    foreach (int sx in new[] { -1, 1 })
                        foreach (int sz in new[] { -1, 1 })
                        {
                            var corner = at + rot * new Vector3(sx * size.x / 2f, 0.01f, sz * size.z / 2f);
                            Assert.IsTrue(Physics.Raycast(corner, Vector3.down, out var top, 0.03f) && top.collider.transform.IsChildOf(go.transform), $"turned {turn}: a corner hangs over the edge");
                        }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PartNamesSayHowTheyMove()
        {
            Assert.IsTrue(StorageMath.ParsePart("BodyDrawer3", out var m, out int n, out int side));
            Assert.AreEqual((PartMotion.Drawer, 3, -1), (m, n, side));
            Assert.IsTrue(StorageMath.ParsePart("BodyDoorL1", out m, out n, out side));
            Assert.AreEqual((PartMotion.Door, 1, 0), (m, n, side));
            Assert.IsTrue(StorageMath.ParsePart("BodyDoorR2", out m, out n, out side));
            Assert.AreEqual((PartMotion.Door, 2, 1), (m, n, side));
            Assert.IsTrue(StorageMath.ParsePart("BodyDoor0", out m, out _, out side));
            Assert.AreEqual((PartMotion.Door, -1), (m, side));
            Assert.IsTrue(StorageMath.ParsePart("BodyFlap4", out m, out n, out _));
            Assert.AreEqual((PartMotion.Flap, 4), (m, n));
            Assert.IsTrue(StorageMath.ParsePart("BodySash5", out m, out n, out _));
            Assert.AreEqual((PartMotion.Sash, 5), (m, n));
            Assert.IsFalse(StorageMath.ParsePart("BodyPedestal", out _, out _, out _));
            Assert.IsTrue(StorageMath.RiderOf("AccentGlassDoor1", out n));
            Assert.AreEqual(1, n);
            Assert.IsTrue(StorageMath.RiderOf("AccentHandleFlap4", out n));
            Assert.AreEqual(4, n);
            Assert.IsFalse(StorageMath.RiderOf("BodyDoorL1", out _), "a part is not its own rider");
        }

        [Test]
        public void AFlapDropsAboutItsBottomFrontEdge()
        {
            var flap = new Bounds(new Vector3(0f, 0.5f, 0.3f), new Vector3(0.6f, 0.5f, 0.04f));
            var hinge = StorageMath.FlapHinge(flap, Vector3.forward);
            Assert.AreEqual(0.25f, hinge.y, 1e-4f);
            Assert.AreEqual(0.32f, hinge.z, 1e-4f);
        }

        [Test]
        public void TheClockGoes()
        {
            var (h, m, s) = ClockMath.Angles(3 * 3600 + 30 * 60);
            Assert.AreEqual(105f, h, 0.01f, "half past three: the hour hand half way from three to four");
            Assert.AreEqual(180f, m, 0.01f);
            Assert.AreEqual(0f, s, 0.01f);
            Assert.AreEqual(ClockMath.Angles(15 * 3600).hour, ClockMath.Angles(3 * 3600).hour, 0.01f, "a twelve-hour dial");
            float start = ClockMath.StartOf(42);
            Assert.That(start, Is.InRange(8f * 3600f, 18f * 3600f));
        }

        static GameObject PropPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");

        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void NoModelHasTwoPartsOfOneName()
        {
            // a second merge("Body") in a model script exports "Body.001": the prefab keeps one of them and the other is gone
            // (the kitchen counter's microwave stood without its casing)
            var twice = new Regex(@"(\.\d{3}| \d+)$");
            var wrong = AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game/Art/Models/Props", "Assets/_Game/Art/Models/Level" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshFilter>(true)
                    .Where(mf => twice.IsMatch(mf.name)).Select(mf => $"{System.IO.Path.GetFileName(path)}: {mf.name}"))
                .ToList();
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void NothingHangsOverTheKitchenCountersWorktop()
        {
            // its built-in microwave lost its casing (the glass and the display hung in the air): the worktop is bare now,
            // what stands on it are pieces of their own
            foreach (var r in PropPrefab("KitchenCounter").GetComponentsInChildren<MeshRenderer>(true))
                Assert.Less(r.bounds.max.y, 0.96f, $"{r.name} stands over the worktop");
        }

        [Test]
        public void ThePrintersBedDoesNotGlow()
        {
            var eyes = PropPrefab("Printer3d").GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Eye")).ToArray();
            Assert.IsNotEmpty(eyes, "its display");
            foreach (var e in eyes)
                Assert.Less(Mathf.Max(e.bounds.size.x, e.bounds.size.z), 0.2f, "a sheet of light: the bed is no screen");
        }
    }
}
