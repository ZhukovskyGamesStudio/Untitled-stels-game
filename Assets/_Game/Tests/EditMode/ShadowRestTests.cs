using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Things that move now and then cast from the shadow cache while still (<see cref="ShadowRests"/>), and a change
    /// spoils only the cache tiles that reach it (<see cref="ShadowCache.StaleSince"/>).
    /// </summary>
    public class ShadowRestTests
    {
        GameObject m_Owner;
        MeshRenderer m_Part;
        Mesh m_Mesh;

        /// <summary>
        /// The cache reads URP's shadow pass by its internal fields: an engine update that moves them (Unity 7 did) must
        /// fail here, not leave every lamp without the house's static shadows in the game.
        /// </summary>
        [Test]
        public void ThePipelinesShadowPassIsOneTheCacheCanRead() => Assert.IsTrue(ShadowCacheFeature.Supported, "URP's additional-lights shadow pass is not as ShadowCacheFeature expects");

        [SetUp]
        public void SetUp()
        {
            ShadowRests.Forget();
            ShadowCache.Forget();
            m_Owner = new GameObject("Door");
            var part = new GameObject("Leaf");
            part.transform.SetParent(m_Owner.transform, false);
            m_Mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
            m_Mesh.RecalculateBounds();
            part.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Part = part.AddComponent<MeshRenderer>();
        }

        [TearDown]
        public void TearDown()
        {
            ShadowRests.Forget();
            ShadowCache.Forget();
            Object.DestroyImmediate(m_Owner);
            Object.DestroyImmediate(m_Mesh);
        }

        [Test]
        public void AChangeSpoilsOnlyTheTilesThatReachIt()
        {
            int before = ShadowCache.Version;
            Assert.IsFalse(ShadowCache.StaleSince(before, Vector3.zero, 5f), "nothing changed");
            ShadowCache.Touch(new Bounds(new Vector3(20f, 0f, 0f), Vector3.one));
            Assert.IsFalse(ShadowCache.StaleSince(before, Vector3.zero, 5f), "a lamp that does not reach the change keeps its tile");
            Assert.IsTrue(ShadowCache.StaleSince(before, new Vector3(16f, 0f, 0f), 5f), "a lamp that reaches it draws anew");
            int after = ShadowCache.Version;
            Assert.IsFalse(ShadowCache.StaleSince(after, new Vector3(16f, 0f, 0f), 5f), "a tile drawn after the change is good");
            ShadowCache.Invalidate();
            Assert.IsTrue(ShadowCache.StaleSince(after, new Vector3(100f, 0f, 0f), 1f), "a change everywhere spoils every tile");
        }

        [Test]
        public void ManyChangesStillSpoilATileTooOldToTell()
        {
            int before = ShadowCache.Version;
            for (int i = 0; i < 300; i++) ShadowCache.Touch(new Bounds(new Vector3(50f, 0f, 0f), Vector3.one));
            Assert.IsTrue(ShadowCache.StaleSince(before, Vector3.zero, 1f), "the changes it would need are forgotten: drawn anew");
        }

        /// <summary>
        /// A tile in use and checked every frame stays good through any number of far-away changes (found fresh, it is
        /// stamped anew), and still goes stale at the first change it reaches. Before, 256 changes anywhere in the house
        /// spoiled every tile in use in one frame (21–80 ms).
        /// </summary>
        [Test]
        public void ATileCheckedEveryFrameOutlivesFarChangesButNotANearOne()
        {
            int tile = ShadowCache.Version;
            for (int frame = 0; frame < 300; frame++)
            {
                ShadowCache.Touch(new Bounds(new Vector3(50f, 0f, 0f), Vector3.one));
                Assert.IsFalse(ShadowCache.CheckStale(ref tile, Vector3.zero, 5f), $"a far change spoiled the tile (frame {frame})");
            }
            Assert.AreEqual(ShadowCache.Version, tile, "a tile found fresh carries the current version");
            ShadowCache.Touch(new Bounds(new Vector3(3f, 0f, 0f), Vector3.one));
            Assert.IsTrue(ShadowCache.CheckStale(ref tile, Vector3.zero, 5f), "a change it reaches spoils it");
        }

        [Test]
        public void AThingStillLongEnoughCastsFromTheCacheAndItsFirstMoveTakesItBack()
        {
            ShadowRests.Track(m_Owner.GetComponent<Transform>(), 0f);
            ShadowRests.Step(0.5f, true);
            Assert.AreEqual(0, m_Part.gameObject.layer, "not still long enough yet");
            ShadowRests.Step(ShadowRests.SettleSeconds + 0.1f, true);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer, "still: the room lamps leave it to the cache");
            CollectionAssert.Contains(ShadowCache.Casters, m_Part);

            m_Part.transform.localRotation = Quaternion.Euler(0f, 30f, 0f); // (the leaf swings)
            ShadowRests.Stir(m_Owner.transform);
            int version = ShadowCache.Version;
            ShadowRests.Step(1.2f, true);
            Assert.AreEqual(0, m_Part.gameObject.layer, "moving: it casts itself again");
            CollectionAssert.DoesNotContain(ShadowCache.Casters, m_Part);
            Assert.IsTrue(ShadowCache.StaleSince(version, Vector3.zero, 2f), "the tiles that held it where it was are drawn anew");

            ShadowRests.Step(1.2f + ShadowRests.SettleSeconds * 0.5f, true);
            Assert.AreEqual(0, m_Part.gameObject.layer, "the clock starts again from its last move");
            ShadowRests.Step(1.3f + ShadowRests.SettleSeconds, true);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
        }

        [Test]
        public void APartHiddenOrTheCacheOffWakesIt()
        {
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f, true);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
            m_Part.gameObject.SetActive(false); // (a padlock taken off)
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.1f, true);
            Assert.AreEqual(0, m_Part.gameObject.layer);
            CollectionAssert.DoesNotContain(ShadowCache.Casters, m_Part);

            m_Part.gameObject.SetActive(true);
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.2f, true);
            ShadowRests.Step(9f, true);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
            ShadowRests.Step(9.1f, false);
            Assert.AreEqual(0, m_Part.gameObject.layer, "the cache turned off: everything casts itself");
        }

        [Test]
        public void AMarkedPartKeepsItsMarkAndGetsItsLayerBack()
        {
            const int marked = 10;
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f, true);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
            m_Part.gameObject.layer = marked; // marked while held
            m_Part.transform.position += Vector3.right; // and moved
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.1f, true);
            Assert.AreEqual(marked, m_Part.gameObject.layer, "the mark stays");
            m_Part.gameObject.layer = ShadowCache.Layer; // the mark taken off puts back the layer it saw
            ShadowRests.StirAll();
            ShadowRests.Step(5.2f, true);
            Assert.AreEqual(0, m_Part.gameObject.layer, "not held: its own layer");
        }

        [Test]
        public void AThingThatSaysNothingIsNotLookedAt()
        {
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f, true);
            m_Part.transform.position += Vector3.right; // (moved, but its owner did not say so)
            ShadowRests.Step(5.1f, true);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer, "its parts are not polled");
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.2f, true);
            Assert.AreEqual(0, m_Part.gameObject.layer);
        }

        [Test]
        public void TwoSidedOrNonCastingPartsAreLeftAlone()
        {
            m_Part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f, true);
            Assert.AreEqual(0, m_Part.gameObject.layer);
            Assert.AreEqual(0, ShadowRests.Holding);
        }
    }
}
