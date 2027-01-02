using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>The rooms' own reflections (<see cref="RoomProbes"/>): which probe is taken next, how a picture fades with its lamps, where a probe stands.</summary>
    public class RoomProbeTests
    {
        static RoomProbes.State P(float distance, bool taken = true, bool stale = false, float age = 0f) =>
            new() { Distance = distance, Taken = taken, Stale = stale, Age = age };

        [Test]
        public void ARoomWithNoPictureComesFirstThenAStaleOneThenTheOldOneTheCameraStandsIn()
        {
            Assert.AreEqual(-1, RoomProbes.Next(new List<RoomProbes.State> { P(0f), P(3f) }), "all fresh: nothing to take");
            Assert.AreEqual(1, RoomProbes.Next(new List<RoomProbes.State> { P(0f, stale: true), P(6f, taken: false) }), "no picture beats a stale one");
            Assert.AreEqual(2, RoomProbes.Next(new List<RoomProbes.State> { P(0f, age: 99f), P(8f, stale: true), P(2f, stale: true) }), "the nearest stale one");
            Assert.AreEqual(0, RoomProbes.Next(new List<RoomProbes.State> { P(0f, age: RoomProbes.RefreshEvery + 1f), P(2f, age: 99f) }), "only the room the camera stands in is refreshed by age");
            Assert.AreEqual(-1, RoomProbes.Next(new List<RoomProbes.State> { P(RoomProbes.Reach + 1f, taken: false) }), "too far: its lamps are not drawn");
        }

        /// <summary>On the drive one room follows another without a gap, and the last is waited for: the car arrives after it.</summary>
        [Test]
        public void TheNextRoomIsBegunOnceTheViewsOfThisOneAreDrawn()
        {
            Assert.IsFalse(RoomProbes.NextMayStart(RoomProbes.Faces - 1, busy: true, last: false, took: 0.1f), "its views are still being drawn");
            Assert.IsTrue(RoomProbes.NextMayStart(RoomProbes.Faces, busy: true, last: false, took: 0.1f), "only the engine's blur is left");
            Assert.IsFalse(RoomProbes.NextMayStart(RoomProbes.Faces, busy: true, last: true, took: 0.1f), "the last one to its end");
            Assert.IsTrue(RoomProbes.NextMayStart(0, busy: false, last: true, took: 0.1f), "the engine is done with it, whatever was counted");
            Assert.IsTrue(RoomProbes.NextMayStart(0, busy: true, last: true, took: RoomProbes.TakeWithin), "one the engine never draws does not hold the team up");
        }

        [Test]
        public void APictureFadesWithItsLampsAndGoesStaleWhenTheyChange()
        {
            Assert.AreEqual(1f, RoomProbes.Share(2f, 2f));
            Assert.AreEqual(0f, RoomProbes.Share(0f, 2f), "the lamps are out: the room mirrors nothing, at once");
            Assert.AreEqual(0.5f, RoomProbes.Share(1f, 2f), 1e-4f);
            Assert.AreEqual(1f, RoomProbes.Share(3f, 2f), "never brighter than it was taken");
            Assert.AreEqual(1f, RoomProbes.Share(0f, 0f), "a dark room mirrors itself, dark: with no picture its glass showed the lit room whose box it stood in");
            Assert.AreEqual(RoomProbes.Share(1f, 2f), RoomProbes.Share(0.1f, 0.2f), 1e-4f, "by the change, not by how many lamps the room has");
            Assert.IsFalse(RoomProbes.Stale(2f, 2.02f));
            Assert.IsTrue(RoomProbes.Stale(0f, 2f));
            Assert.IsTrue(RoomProbes.Stale(2f, 0f), "a dark room lit up");
            Assert.IsFalse(RoomProbes.Stale(0f, 0f));
        }

        [Test]
        public void ProbesStandInsideTheirRoomAndFillItFloorToCeiling()
        {
            int several = 0, probes = 0;
            foreach (var l in new[] { LevelGenerator.Generate(7, 2), LevelGenerator.Generate(42, 2), TestHouses.First(HouseKind.Hospital, 1, seed => 2 + seed % 4).First(), TestHouses.First(HouseKind.Headquarters, 1, seed => 2 + seed % 4).First() })
                foreach (var r in l.Plan.Rooms)
                {
                    var boxes = RoomProbes.Boxes(l.Plan, r);
                    probes += boxes.Count;
                    Assert.IsNotEmpty(boxes);
                    if (boxes.Count > 1) several++;
                    string at = $"seed {l.Seed}, room {r.Id}";
                    foreach (var (eye, centre, size) in boxes)
                    {
                        var box = new Bounds(centre, size);
                        Assert.IsTrue(box.Contains(eye), $"{at}: the eye is outside its box");
                        Assert.AreEqual(r.Id, l.Plan.SpaceAt(r.Floor, new Vector2(eye.x, eye.z)), $"{at}: the eye is in another room");
                        if (boxes.Count > 1) Assert.GreaterOrEqual(Mathf.Min(size.x, size.z), RoomProbes.Narrow, $"{at}: a sliver with a picture of its own");
                        Assert.AreEqual(LevelLayout.FloorY(r.Floor), box.min.y, 1e-3f);
                        Assert.GreaterOrEqual(size.y, LevelMetrics.WallHeight - 1e-3f);
                        Assert.LessOrEqual(size.x, r.Bounds.width + 2f * RoomProbes.Past + 1e-3f, at);
                        Assert.LessOrEqual(size.z, r.Bounds.height + 2f * RoomProbes.Past + 1e-3f, at);
                        float length = Mathf.Max(size.x, size.z), across = Mathf.Min(size.x, size.z);
                        Assert.IsTrue(length <= RoomProbes.Longest + 1f || length <= 2f * across + 1f, $"{at}: {size} is one picture stretched along a corridor");
                    }
                    for (int z = 0; z < l.Plan.NZ; z++)
                        for (int x = 0; x < l.Plan.NX; x++)
                        {
                            if (l.Plan.KindAt(r.Floor, x, z) != CellKind.Room || l.Plan.IdAt(r.Floor, x, z) != r.Id) continue;
                            var p = new Vector3((x + 0.5f) * HousePlan.Res, LevelLayout.FloorY(r.Floor) + 1f, (z + 0.5f) * HousePlan.Res);
                            Assert.IsTrue(boxes.Any(b => new Bounds(b.centre, b.size).Contains(p)), $"{at}: its floor at {p} is in no picture's box");
                        }
                }
            Assert.Greater(several, 0, "a corridor has several");
            Debug.Log($"{probes} probes");
        }

        [Test]
        public void ARoomUpstairsCountsAsFartherThanOneAlongTheCorridor()
        {
            var eye = new Vector3(0f, 1.7f, 0f);
            float along = RoomProbes.Away(new Bounds(new Vector3(12f, 1.5f, 0f), new Vector3(4f, 3f, 4f)), eye);
            float above = RoomProbes.Away(new Bounds(new Vector3(0f, LevelMetrics.FloorHeight + 1.5f, 0f), new Vector3(4f, 3f, 4f)), eye);
            Assert.AreEqual(10f, along, 1e-3f);
            Assert.Greater(above, along);
            Assert.AreEqual(0f, RoomProbes.Away(new Bounds(eye, Vector3.one), eye));
        }

        [Test]
        public void ThePrefabIsTakenOnDemandAndProjectedAsABox()
        {
            var art = TestAssets.LevelArt;
            Assert.IsNotNull(art.RoomProbe, "no RoomProbe prefab");
            var probe = art.RoomProbe.GetComponent<RoomProbe>();
            Assert.IsNotNull(probe);
            Assert.IsNotNull(probe.Probe);
            Assert.AreEqual(ReflectionProbeMode.Realtime, probe.Probe.mode);
            Assert.AreEqual(ReflectionProbeRefreshMode.ViaScripting, probe.Probe.refreshMode, "never every frame: a cube picture is six renders of the house");
            Assert.AreEqual(ReflectionProbeTimeSlicingMode.IndividualFaces, probe.Probe.timeSlicingMode);
            Assert.IsTrue(probe.Probe.boxProjection);
            Assert.AreEqual(0, probe.Probe.cullingMask & LayerMask.GetMask("OwnBody", "WorldText"), "the player's own body and the overlays are not mirrored");
        }

        [Test]
        public void ARoomOutOfSightKeepsItsPicture()
        {
            var go = Object.Instantiate(TestAssets.LevelArt.RoomProbe);
            try
            {
                var probe = go.GetComponent<RoomProbe>();
                Vector3 eye = new(1f, 1.5f, 2f), centre = new(2f, 1.4f, 2f), size = new(6f, 2.8f, 4f);
                probe.Setup(0, eye, centre, size);
                Assert.IsFalse(probe.Shown, "nothing taken yet");
                probe.Probe.enabled = true; // (as its first picture leaves it)
                probe.Show(true);
                Assert.AreEqual(0f, (eye + probe.Probe.center - centre).magnitude, 1e-4f, "on its room");
                probe.Show(false);
                Assert.IsTrue(probe.Probe.enabled, "switched off, the engine drops its picture: the room's steel is black till the next one");
                Assert.Greater(probe.Probe.center.y, 1000f, "out of every camera's sight");
                Assert.AreEqual(centre, probe.Box.center, "its room's box stays: what is near is told by it");
                probe.Show(true);
                Assert.AreEqual(0f, (eye + probe.Probe.center - centre).magnitude, 1e-4f);
                probe.Strengthen(0.5f);
                Assert.AreEqual(0.5f, Mathf.GammaToLinearSpace(probe.Probe.intensity), 1e-3f, "half of the light is half in the shaders");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void OnlyGlossAndMetalMirrorTheirRoom()
        {
            Assert.IsFalse(RoomProbes.Mirrors(0.3f, 0f), "matt paint, cloth, carpet: a veil of light and grain, no reflection");
            Assert.IsTrue(RoomProbes.Mirrors(0.8f, 0f), "glaze, glass, gloss paint");
            Assert.IsTrue(RoomProbes.Mirrors(0.3f, 1f), "metal, however rough: it has no colour but what it mirrors");
        }

        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void EveryMaterialMirrorsItsRoomOnlyIfGlossOrMetal()
        {
            int mirrors = 0, matt = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat")) continue; // (inside an imported model: the importer's, not ours to switch)
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!MaterialGloss.Lit(m) || m.name is "CarGlass" or "VanGlass") continue; // (its own: AssetBuilder.s_OwnMirror)
                var (smoothness, metal) = MaterialGloss.Of(m);
                bool should = MaterialGloss.Mirrors(m);
                // (a material right at the line may read a hair differently on another graphics card)
                if (Mathf.Abs(smoothness - RoomProbes.MirrorFrom) < 0.02f || Mathf.Abs(metal - RoomProbes.MirrorMetal) < 0.02f) continue;
                Assert.AreEqual(!should, m.IsKeywordEnabled(MaterialGloss.NoMirrorKeyword), $"{path}: smoothness {smoothness:0.00}, metal {metal:0.00}, gloss or metal in {MaterialGloss.Part(m):0.00} of it — run the asset build (AssetBuilder.OnlyGlossMirrors)");
                if (should) mirrors++; else matt++;
            }
            Assert.Greater(mirrors, 10, "nothing mirrors its room");
            Assert.Greater(matt, 10, "everything mirrors its room");
        }

        [Test, Category("Assets")]
        public void AGuardsSteelMirrorsItsRoomThoughItsPaintIsMatt()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("GuardBody t:Material", new[] { "Assets/_Game" })[0]));
            var (smoothness, metal) = MaterialGloss.Of(m);
            Assert.IsFalse(RoomProbes.Mirrors(smoothness, metal), "matt on the whole");
            Assert.Greater(MaterialGloss.Part(m), RoomProbes.MirrorPart);
            Assert.IsFalse(m.IsKeywordEnabled(MaterialGloss.NoMirrorKeyword), "run the asset build (MirrorsBuilder.OnlyGlossMirrors)");
        }

        [Test]
        public void OnlyTheDefaultStyleMirrorsItsRooms()
        {
            var config = AssetDatabase.LoadAssetAtPath<StyleConfig>("Assets/_Game/Data/Styles/Styles.asset");
            foreach (var style in config.Styles)
                if (style.name == "S16_Derelict") Assert.That(style.Grade.Probes, Is.InRange(0.3f, 2f));
                else Assert.AreEqual(0f, style.Grade.Probes, $"{style.name}: a drawn style has its own shading");
        }
    
        /// <summary>A probe sees its own room to the far corner (a long hall's ends do not mirror black), and no farther.</summary>
        [Test]
        public void AProbeSeesItsWholeRoomAndNoFarther()
        {
            var eye = new Vector3(0f, 1.5f, 0f);
            float hall = RoomProbes.Sight(eye, new Vector3(0f, 1.5f, 0f), new Vector3(4f, 3f, 40f));
            Assert.Greater(hall, 20f, "a 40 m hall: to its ends");
            Assert.Less(hall, 24f, "and not past them");
            Assert.AreEqual(8f, RoomProbes.Sight(eye, eye, new Vector3(3f, 3f, 3f)), 1e-4f, "a small room: the least");
        }

        [Test]
        public void AHiddenLampLightsAProbesPictureOnlyIfItsLightReachesWhatThePictureShows()
        {
            var eye = new Vector3(10f, 1.5f, 10f);
            Assert.IsTrue(RoomProbes.Reaches(new Vector3(14f, 2.8f, 10f), 5f, eye, 8f), "the room's own lamp");
            Assert.IsTrue(RoomProbes.Reaches(new Vector3(22f, 2.8f, 10f), 5f, eye, 8f), "a neighbour's: its light reaches the far wall the picture sees");
            Assert.IsFalse(RoomProbes.Reaches(new Vector3(40f, 2.8f, 10f), 5f, eye, 8f), "a lamp across the house");
        }

        [Test]
        public void OnlyTheProbesNearTheCameraAreOnSoThePipelinesAtlasStaysSmall()
        {
            Assert.IsTrue(RoomProbes.Shown(0f), "the room it stands in");
            Assert.IsTrue(RoomProbes.Shown(RoomProbes.Reach), "every room near enough to be taken again");
            Assert.IsFalse(RoomProbes.Shown(40f), "a room across the house or on another floor");
        }
    }
}
