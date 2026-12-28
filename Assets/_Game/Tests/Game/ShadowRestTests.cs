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

        /// <summary>
        /// What its batch draws is not followed at all (2026-12-18: every merged part of a hospital's furniture was walked
        /// every frame, 1.1 ms), and a merge undone lets everything go: each part back on its own layer before it is merged anew.
        /// </summary>
        [Test]
        public void OnlyWhatTheMergeLeftIsFollowedAndAMergeUndoneLetsItGo()
        {
            var merged = Object.Instantiate(m_Part.gameObject, m_Owner.transform).GetComponent<MeshRenderer>();
            m_Part.gameObject.layer = 3;
            PropBatches.TakePlaceOf(merged);
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f);
            Assert.AreEqual(1, ShadowRests.Holding, "the part that casts for itself");
            Assert.AreEqual(0, merged.gameObject.layer, "the merged one is its batch's");
            int version = ShadowCache.Version;
            PropBatches.Clear();
            Assert.AreEqual(0, ShadowRests.Followed);
            Assert.AreEqual(0, ShadowRests.Holding);
            Assert.AreEqual(3, m_Part.gameObject.layer, "back on its own layer, as the next merge must find it");
            CollectionAssert.DoesNotContain(ShadowCache.Casters, m_Part);
            Assert.IsTrue(ShadowCache.StaleSince(version, Vector3.zero, 2f), "the tiles that held it are drawn anew");
        }

        /// <summary>
        /// A part of furniture is looked at every frame only until it settles; then only when it is told of, and one that
        /// moves after it settled, or again and again, casts itself for good.
        /// </summary>
        [Test]
        public void ALonePartIsWatchedUntilItSettlesAndARestlessOneLeftAlone()
        {
            ShadowRests.TrackPart(m_Part, 0f);
            for (int i = 1; i <= 3; i++)
            {
                m_Part.transform.position += Vector3.right;
                ShadowRests.Step(0.1f * i);
            }
            Assert.AreEqual(1, ShadowRests.Followed, "a few moves before it settles are forgiven");
            ShadowRests.Step(5f);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
            m_Part.transform.position += Vector3.right; // (nobody said so)
            ShadowRests.Step(5.05f);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer, "settled: nobody asks it anything");
            ShadowRests.StirParts(m_Owner.transform); // (whoever moves furniture says so)
            ShadowRests.Step(5.1f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "its first move takes it out");
            Assert.AreEqual(0, ShadowRests.Followed, "moved after it settled: a clock's hand");
            ShadowRests.TrackPart(m_Part, 6f);
            for (int i = 1; i <= 8; i++)
            {
                m_Part.transform.position += Vector3.right;
                ShadowRests.Step(6f + 0.1f * i);
            }
            Assert.AreEqual(0, ShadowRests.Followed, "never still");
        }

        [Test]
        public void WhereTheSkysLightFallsNowhereAThingAtRestLeavesItsShadowMap()
        {
            ShadowRests.TellSky(_ => true);
            ShadowRests.Track(m_Owner.transform, 0f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "it may still move: every light draws it");
            ShadowRests.Step(5f);
            Assert.AreEqual(ShadowCache.NoSkyLayer, m_Part.gameObject.layer, "told before it settled");
            CollectionAssert.Contains(ShadowCache.Casters, m_Part, "the lamps have it all the same");
            ShadowRests.TellSky(_ => false); // (a wall was broken in)
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
            ShadowRests.TellSky(_ => true);
            Assert.AreEqual(ShadowCache.NoSkyLayer, m_Part.gameObject.layer, "and told while at rest");
            m_Part.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.1f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "moving: every light draws it again");
        }

        [Test]
        public void AThingStillLongEnoughCastsFromTheCacheAndItsFirstMoveTakesItBack()
        {
            ShadowRests.Track(m_Owner.GetComponent<Transform>(), 0f);
            ShadowRests.Step(0.5f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "not still long enough yet");
            ShadowRests.Step(ShadowRests.SettleSeconds + 0.1f);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer, "still: the room lamps leave it to the cache");
            CollectionAssert.Contains(ShadowCache.Casters, m_Part);

            m_Part.transform.localRotation = Quaternion.Euler(0f, 30f, 0f); // (the leaf swings)
            ShadowRests.Stir(m_Owner.transform);
            int version = ShadowCache.Version;
            ShadowRests.Step(1.2f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "moving: it casts itself again");
            CollectionAssert.DoesNotContain(ShadowCache.Casters, m_Part);
            Assert.IsTrue(ShadowCache.StaleSince(version, Vector3.zero, 2f), "the tiles that held it where it was are drawn anew");

            ShadowRests.Step(1.2f + ShadowRests.SettleSeconds * 0.5f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "the clock starts again from its last move");
            ShadowRests.Step(1.3f + ShadowRests.SettleSeconds);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
        }

        [Test]
        public void APartHiddenOrLetGoCastsItself()
        {
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
            m_Part.gameObject.SetActive(false); // (a padlock taken off)
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.1f);
            Assert.AreEqual(0, m_Part.gameObject.layer);
            CollectionAssert.DoesNotContain(ShadowCache.Casters, m_Part);

            m_Part.gameObject.SetActive(true);
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.2f);
            ShadowRests.Step(9f);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer);
            ShadowRests.Forget();
            Assert.AreEqual(0, m_Part.gameObject.layer, "let go: it casts itself");
        }

        [Test]
        public void AThingThatSaysNothingIsNotLookedAt()
        {
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f);
            m_Part.transform.position += Vector3.right; // (moved, but its owner did not say so)
            ShadowRests.Step(5.1f);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer, "its parts are not polled");
            ShadowRests.Stir(m_Owner.transform);
            ShadowRests.Step(5.2f);
            Assert.AreEqual(0, m_Part.gameObject.layer);
        }

        [Test]
        public void ADoorsTwoSidedFrameCastsFromTheCacheItsTwoSidedLeafLive()
        {
            // (a door's frame casts by both faces: the cache draws both, ShadowCacheFeature — before, every door frame in a
            // lamp's reach was drawn live into each of its faces every frame; a leaf stays live: in the cache it would
            // spoil its lamps' faces at every opening)
            m_Part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "a two-sided part is no thing's own");
            ShadowRests.TrackFrame(m_Owner.transform, new[] { m_Part.transform }, 0f);
            ShadowRests.Step(5f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "a two-sided leaf casts live");
            ShadowRests.Forget();
            ShadowRests.TrackFrame(m_Owner.transform, new Transform[0], 0f);
            ShadowRests.Step(5f);
            Assert.AreEqual(ShadowCache.Layer, m_Part.gameObject.layer, "a two-sided frame part, still: cast from the cache");
            m_Part.enabled = false; // (hidden: the door says so — its own stir looks at its frame too)
            ShadowRests.Stir(m_Owner.AddComponent<BoxCollider>());
            ShadowRests.Step(5.1f);
            Assert.AreEqual(0, m_Part.gameObject.layer, "a frame part hidden is out of the cache");
            m_Part.enabled = true;
            ShadowRests.Forget();
            m_Part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ShadowRests.Track(m_Owner.transform, 0f);
            ShadowRests.Step(5f);
            Assert.AreEqual(0, m_Part.gameObject.layer);
            Assert.AreEqual(0, ShadowRests.Holding);
        }
    }
}
