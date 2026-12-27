using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A client gets the server's robots at once and builds its house over many frames: a device that takes its room from the
    /// house takes it once the house stands (<see cref="SecurityDevice.MeetHouse"/>). Before it, whoever was not the host saw no web.
    /// </summary>
    public class DeviceHouseTests
    {
        readonly System.Collections.Generic.List<GameObject> m_Made = new();

        [TearDown]
        public void Cleanup()
        {
            foreach (var go in m_Made)
            {
                go.GetComponent<Detector>().Despawned();
                Object.DestroyImmediate(go);
            }
            m_Made.Clear();
            ActiveLevel.Clear();
        }

        T Make<T>(string prefab, Vector3 at) where T : SecurityDevice
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Robots/{prefab}.prefab"), at, Quaternion.identity);
            m_Made.Add(go);
            return go.GetComponent<T>();
        }

        static int Sheets() => ActiveLevel.Root.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("SpiderStrand"));

        [Test]
        public void ASpiderThatCameBeforeTheClientsHouseStringsTheHostsWebOnceItStands()
        {
            var house = TestHouses.Corpus(1)[0];
            var room = house.Rooms.OrderByDescending(r => r.Bounds.width * r.Bounds.height).First();
            var at = new Vector3(room.Bounds.center.x, LevelLayout.FloorY(room.Floor) + 1f, room.Bounds.center.y);
            ActiveLevel.Load(house, TestAssets.LevelArt);
            var host = Make<SpiderBot>("RobotSpider", at);
            host.Spawned(new FakeDetectorLink(), 71, isServer: true);
            var web = host.Web.ToArray();
            int sheets = Sheets();
            Assert.Greater(web.Length, 0);
            Assert.Greater(sheets, 0);
            var crawls = host.transform.position; // (on its wall: where a client hears it is)

            ActiveLevel.Clear();
            var client = Make<SpiderBot>("RobotSpider", crawls);
            client.Spawned(new FakeDetectorLink(), 72, isServer: false);
            client.MeetHouse(false);
            Assert.AreEqual(0, client.Web.Count, "no house yet");
            ActiveLevel.Load(house, TestAssets.LevelArt);
            client.MeetHouse(true);
            CollectionAssert.AreEqual(web, client.Web, "the same web as the host's");
            Assert.AreEqual(sheets, Sheets(), "and it is seen");
            client.MeetHouse(true);
            Assert.AreEqual(sheets, Sheets(), "strung once");
        }

        /// <summary>The user 2026-12-27: it walks over its web as over the walls.</summary>
        [Test]
        public void ItsRoundsTakeTheSpiderOverItsWebsWithoutAJump()
        {
            int crossed = 0, rooms = 0;
            foreach (var room in TestHouses.Corpus(1)[0].Rooms.OrderByDescending(r => r.Bounds.width * r.Bounds.height).Take(3))
            {
                var house = TestHouses.Corpus(1)[0];
                ActiveLevel.Load(house, TestAssets.LevelArt);
                float floor = LevelLayout.FloorY(room.Floor);
                var spider = Make<SpiderBot>("RobotSpider", new Vector3(room.Bounds.center.x, floor + 1f, room.Bounds.center.y));
                spider.Spawned(new FakeDetectorLink(), (ulong)(74 + rooms++), isServer: true);
                var rect = house.RoomRectAt(spider.transform.position);
                var was = spider.transform.position;
                float dt = 1f / 30f, now = Time.time;
                bool on = false;
                for (int i = 0; i < 30 * 240; i++)
                {
                    spider.Walk(now += dt, dt);
                    var at = spider.transform.position;
                    Assert.Less(Vector3.Distance(was, at), 0.09f, $"a jump at {at} after {i * dt:0.0} s, on a web: {spider.OnWeb}");
                    Assert.IsTrue(rect.Contains(new Vector2(at.x, at.z)), $"out of its room at {at}");
                    Assert.That(at.y - floor, Is.InRange(1.2f, LevelMetrics.WallHeight), "over people's heads");
                    if (spider.OnWeb && !on) crossed++;
                    on = spider.OnWeb;
                    was = at;
                }
            }
            TestContext.WriteLine($"over a web {crossed} times in {rooms} rooms, four minutes each");
            Assert.Greater(crossed, 3);
        }

        [Test]
        public void ACeilingVacuumThatCameBeforeTheClientsHouseLightsItsFloor()
        {
            var house = TestHouses.Corpus(1)[0];
            var room = house.Rooms.OrderByDescending(r => r.Bounds.width * r.Bounds.height).First();
            float floor = LevelLayout.FloorY(room.Floor);
            ActiveLevel.Clear();
            var vacuum = Make<CeilingVacuum>("RobotVacuum", new Vector3(room.Bounds.center.x, floor + LevelMetrics.WallHeight - 0.05f, room.Bounds.center.y));
            vacuum.transform.rotation = Quaternion.Euler(180f, 0f, 0f);
            vacuum.Spawned(new FakeDetectorLink(), 73, isServer: false);
            ActiveLevel.Load(house, TestAssets.LevelArt);
            vacuum.MeetHouse(true);
            Assert.AreEqual(floor, vacuum.FloorY, 0.01f);
        }
    }
}
