using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The spider as it is built (SpiderBuilder): a sewing machine that moves as its rule says, its web and its cocoon of thread.</summary>
    public class SpiderTests
    {
        const float Dt = 1f / 60f;
        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/_Game/" + path);

        static SpiderBot Spider(out GameObject go)
        {
            go = Object.Instantiate(Load<GameObject>("Prefabs/Robots/RobotSpider.prefab"));
            return go.GetComponent<SpiderBot>();
        }

        static float Lowest(Transform part)
        {
            var b = part.GetComponentInChildren<Renderer>().bounds;
            return b.min.y;
        }

        [Test]
        public void EveryPartHasItsMapsAndTheThreadsRunOnAlongTheirs()
        {
            var spider = Spider(out var go);
            try
            {
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (spider.Status.Renderers.Contains(r)) continue;
                    foreach (string map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                        Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name}: {map}");
                }
                Assert.AreEqual(1, spider.Status.Renderers.Length, "one lamp");
                var player = Load<GameObject>("Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
                var threads = spider.Strand.GetComponentsInChildren<MeshRenderer>(true).Concat(player.CocoonView.GetComponentsInChildren<MeshRenderer>(true));
                foreach (var r in threads)
                    Assert.AreEqual(TextureWrapMode.Repeat, r.sharedMaterial.GetTexture("_BaseMap").wrapMode, r.name);
                Assert.IsFalse(player.CocoonView.activeSelf, "worn only when held");
                var size = player.CocoonView.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh.bounds.size.y).Max();
                Assert.Greater(size, 3f, "a person's height and the rope over it");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ItsWebsAreTheUnitSquareInTheOrderTheyArePickedBy()
        {
            var webs = Load<GameObject>("Prefabs/Robots/SpiderStrand.prefab").GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(SpiderWebs.Variants, webs.Length);
            for (int i = 0; i < webs.Length; i++)
            {
                Assert.AreEqual("Web" + i, webs[i].name);
                var b = webs[i].GetComponent<MeshFilter>().sharedMesh.bounds;
                var at = webs[i].transform.localToWorldMatrix;
                var min = Vector3.Min(at.MultiplyPoint3x4(b.min), at.MultiplyPoint3x4(b.max));
                var max = Vector3.Max(at.MultiplyPoint3x4(b.min), at.MultiplyPoint3x4(b.max));
                Assert.That(min.y, Is.InRange(-0.15f, 0.05f), $"Web{i}: its foot (a wall's has its loose ends hanging under it)");
                Assert.AreEqual(1f, max.y, 0.05f, $"Web{i}: its top");
                Assert.AreEqual(0f, min.z, 0.07f, $"Web{i}: from its wall");
                Assert.That(max.z, Is.InRange(0.9f, 1.07f), $"Web{i}: to its edge");
                Assert.Less(max.x - min.x, 0.35f, $"Web{i}: a sheet");
            }
        }

        [Test]
        public void ItStandsOnItsNeedlesAndItsKneesAreUp()
        {
            Spider(out var go);
            try
            {
                var legs = go.GetComponent<ProceduralLegs>().Legs;
                Assert.AreEqual(8, legs.Length);
                foreach (var leg in legs)
                {
                    Assert.AreEqual(0f, leg.RestFoot.y, 1e-3f, "stands on the plane it walks on");
                    Assert.Less(Vector3.Distance(leg.RestFoot, leg.Knee.TransformPoint(leg.FootInKnee)), 1e-3f);
                    Assert.AreEqual(0f, Lowest(leg.Knee), 0.012f, $"{leg.Knee.name}: its point is at the foot");
                    Assert.Greater(leg.Knee.position.y, leg.Hip.position.y + 0.1f);
                    // the knee the legs work out is where it was modelled
                    var knee = LegMath.Knee(leg.Hip.position, leg.RestFoot, leg.Upper, leg.Lower, leg.KneeHint);
                    Assert.Less(Vector3.Distance(knee, leg.Knee.position), 0.01f);
                }
                foreach (int side in new[] { -1, 1 })
                    Assert.AreEqual(2, legs.Count(l => l.Group == 0 && l.RestFoot.x * side > 0f), "two of a side step at a time");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ItSewsAsItGoesAndWarnsOfItsLeap()
        {
            var spider = Spider(out var go);
            try
            {
                var body = spider.Body;
                float coil = spider.Profile.CoilTime, leap = spider.Profile.LeapTime;
                float rest = body.Needle.localPosition.y, wheel = body.Wheel.localEulerAngles.z;
                int Go(float speed, float seconds, float since = -1f)
                {
                    int n = 0;
                    for (float t = 0f; t < seconds; t += Dt)
                    {
                        go.transform.position += Vector3.forward * (speed * Dt);
                        n += body.Step(since < 0f ? -1f : since + t, coil, leap, false, Dt);
                    }
                    return n;
                }
                Assert.AreEqual(0, Go(0f, 1f), "standing");
                int crawls = Go(spider.Profile.CrawlSpeed, 2f), rushes = Go(spider.Profile.RushSpeed, 2f);
                Assert.Greater(crawls, 1);
                Assert.Greater(rushes, crawls * 4);
                Assert.AreNotEqual(wheel, body.Wheel.localEulerAngles.z);
                Go(0f, coil - 0.02f, 0f);
                Assert.AreEqual(rest + SpiderStitch.High, body.Needle.localPosition.y, 1e-3f, "gathered: the needle up");
                Assert.Greater(body.Legs.Tuck, 0.9f, "and the legs in");
                Assert.Greater(Lowest(body.Needle), 0f, "pressed down it does not go into what it stands on");
                Go(3f, 0.2f, coil + 0.02f);
                Assert.AreEqual(rest + SpiderStitch.Low, body.Needle.localPosition.y, 1e-3f, "in the leap: down");
                Assert.AreEqual(0f, body.Legs.Tuck, "and the legs out");
                Go(1.3f, 0.6f);
                Assert.Greater(Lowest(body.Needle), 0f, "its stitches do not reach the wall");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ItsMachineIsHeard()
        {
            var bank = Load<SoundBank>("Data/SoundBank.asset");
            Assert.AreEqual(3, bank.SpiderStitch.Length);
            foreach (var clip in bank.SpiderStitch.Append(bank.SpiderCoil).Append(bank.SpiderLeap)) Assert.IsNotNull(clip);
            Assert.Greater(AudioRules.StitchVolume(12f), AudioRules.StitchVolume(1.8f) * 2f);
        }
    }
}
