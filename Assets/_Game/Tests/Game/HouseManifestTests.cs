using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;

namespace Stealth.Tests
{
    /// <summary>
    /// What a house loads before it is built (<see cref="HouseManifest"/>, P27): every piece of furniture it places is on
    /// the list, the list follows from the plan alone (every peer the same), and a house holds a share of the themed pieces
    /// (about half in an office-like house, far fewer in the others). The styles' part of it (step 4): the house kind's look,
    /// the families of models it shows and their replacements of what it places — the style config links none of them.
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
                var looks = HouseManifest.Looks(layout);
                CollectionAssert.AllItemsAreUnique(looks);
                foreach (var p in layout.Props)
                    if (p.Look != PropLooks.Works) CollectionAssert.Contains(looks, (p.Kind, p.Look), $"house {layout.Seed}: {p.Kind}{PropLooks.Suffix(p.Look)} is placed but not loaded");
            }
            Assert.IsEmpty(HouseManifest.PropKinds(null));
            Assert.IsEmpty(HouseManifest.Looks(null));
        }

        [Test]
        public void AHouseLoadsOnlyAShareOfTheThemedPieces()
        {
            var art = TestAssets.LevelArt;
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
        [Test]
        public void TheStyleConfigLinksNoLookAndNoFamilyVersion()
        {
            var styles = GameConfig.Load().Styles;
            foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind)))
            {
                Assert.IsTrue(styles.Houses[(int)kind] != null && styles.Houses[(int)kind].LoadableObjectId.IsValid, $"{kind}: its look is loadable");
                Assert.IsNotNull(styles.LookOf(kind), $"{kind}: its look loads");
            }
            foreach (ModelFamily f in System.Enum.GetValues(typeof(ModelFamily)))
            {
                if (f == ModelFamily.None || !ModelFamilies.InUse(f)) continue;
                var c = styles.FamilyOf(f);
                Assert.IsNotNull(c, $"{f}: its content loads");
                Assert.AreEqual(f, c.Family);
                Assert.IsNotNull(c.Kit, $"{f}: its kit");
                Assert.Greater(c.Building.Length + c.Furniture.Length, 20, $"{f}: the palette's share of its versions");
            }
            // the palette lists hold the originals only: a family's version would pin the family in memory
            var lists = styles.Building.Concat(styles.Furniture).Concat(styles.Robots).Concat(styles.Loot);
            foreach (var m in lists)
                StringAssert.DoesNotStartWith("Assets/_Game/Data/Styles/Families/", AssetDatabase.GetAssetPath(m), $"{m.name}: a family version in the style config");
            Assert.IsNotNull(styles.Kit, "the plain kit");
            Assert.AreSame(styles.Kit, styles.KitFor(ModelFamily.None));
            Assert.AreSame(styles.FamilyOf(ModelFamily.Derelict).Kit, styles.KitFor(ModelFamily.Derelict));
        }

        [Test]
        public void AReplacementLoadsWithAHouseThatPlacesWhatCarriesIt()
        {
            var always = new PropReplacement();
            var themed = new PropReplacement { Kinds = new[] { PropKind.Desk, PropKind.Sofa } };
            var none = new HashSet<PropKind>();
            Assert.IsTrue(StyleConfig.Places(always, none), "no kinds: loaded with every house");
            Assert.IsFalse(StyleConfig.Places(themed, none));
            Assert.IsTrue(StyleConfig.Places(themed, new HashSet<PropKind> { PropKind.Sofa }));
            // the builder found the themed kinds of the derelict furniture: not every one of them is loaded with every house
            var styles = GameConfig.Load().Styles;
            var derelict = styles.FamilyOf(ModelFamily.Derelict).Props;
            Assert.Greater(derelict.Count(p => p.Kinds.Length > 0), 10, "the derelict pieces of themed rooms load with a house that places them");
            foreach (var p in styles.AllFamilies().SelectMany(c => c.Props))
                Assert.IsTrue(p.Prefab != null && p.Prefab.LoadableObjectId.IsValid && styles.PrefabOf(p) != null, $"{(p.Key != null ? p.Key.name : "?")}: its replacement is loadable");
        }
    }
}
