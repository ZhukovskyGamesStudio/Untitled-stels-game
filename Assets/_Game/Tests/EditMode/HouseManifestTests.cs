using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;

namespace Stealth.Tests
{
    /// <summary>
    /// What a house loads before it is built (<see cref="HouseManifest"/>, P27): every piece of furniture it places is on
    /// the list, the list follows from the plan alone (every peer the same), and a house holds a share of the themed pieces
    /// (about half in an office-like house, far fewer in the others).
    /// </summary>
    public class HouseManifestTests
    {
        [Test]
        public void TheListHoldsEveryPieceTheHousePlacesAndIsTheSameForTheSamePlan()
        {
            foreach (var layout in TestHouses.Corpus(12))
            {
                var kinds = HouseManifest.PropKinds(layout);
                CollectionAssert.AllItemsAreUnique(kinds);
                foreach (var p in layout.Props) CollectionAssert.Contains(kinds, p.Kind, $"house {layout.Seed}: {p.Kind} is placed but not loaded");
                CollectionAssert.AreEqual(kinds, HouseManifest.PropKinds(layout), "the list is a function of the plan");
            }
            Assert.IsEmpty(HouseManifest.PropKinds(null));
        }

        [Test]
        public void AHouseLoadsOnlyAShareOfTheThemedPieces()
        {
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            Assert.IsNotNull(art);
            var themed = art.RoomProps.Select(p => p.Kind).ToHashSet();
            Assert.Greater(themed.Count, 100, "the themed pieces are loadable content");
            Assert.IsTrue(art.RoomProps.All(p => p.Prefab != null && p.Prefab.LoadableObjectId.IsValid), "every themed piece has its loadable reference");
            // (the test rooms hold every type of room on purpose: they load most of them)
            var counts = TestHouses.Kinds(3).Where(k => k.kind != HouseKind.TestRooms)
                .Select(k => (k.kind, n: HouseManifest.PropKinds(k.layout).Count(themed.Contains))).ToList();
            UnityEngine.Debug.Log("[Manifest] themed pieces per house: " + string.Join(", ", counts.Select(c => $"{c.kind} {c.n}")) + $" of {themed.Count}");
            // (2026-11-30: office-like houses — business, data centre, headquarters — place about half of them, a garage a
            // quarter, flats a tenth)
            foreach (var (kind, n) in counts) Assert.Less(n, themed.Count * 0.6f, $"{kind} loads under 60 % of the themed pieces");
            Assert.Less(counts.Average(c => c.n), themed.Count / 2f, "the house kinds load under half of them on average");
        }
    }
}
