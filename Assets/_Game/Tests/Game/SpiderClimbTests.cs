using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The spider on its real prefab going round a room and over its ceiling: every foot that stands stands on a surface, in the
    /// corners on both of them, and nothing of it is inside a wall (the user 2026-12-27: its feet all stood on one plane,
    /// though that was inside the next wall).
    /// </summary>
    public class SpiderClimbTests
    {
        const float Dt = 1f / 60f, Wide = 6f, Deep = 4.5f, High = LevelMetrics.WallHeight;
        readonly List<GameObject> m_Made = new();
        SpiderBot m_Spider;
        RobotAnimator m_Animator;
        Vector3 m_Min, m_Max;
        Vector3[] m_Shell;

        [SetUp]
        public void Build()
        {
            void Solid(Vector3 at, Vector3 size)
            {
                var go = new GameObject("Wall");
                go.transform.position = at;
                go.AddComponent<BoxCollider>().size = size;
                m_Made.Add(go);
            }
            Solid(new Vector3(Wide / 2f, -0.5f, Deep / 2f), new Vector3(Wide + 2f, 1f, Deep + 2f));
            Solid(new Vector3(Wide / 2f, High + 0.5f, Deep / 2f), new Vector3(Wide + 2f, 1f, Deep + 2f));
            Solid(new Vector3(-0.5f, High / 2f, Deep / 2f), new Vector3(1f, High, Deep + 2f));
            Solid(new Vector3(Wide + 0.5f, High / 2f, Deep / 2f), new Vector3(1f, High, Deep + 2f));
            Solid(new Vector3(Wide / 2f, High / 2f, -0.5f), new Vector3(Wide + 2f, High, 1f));
            Solid(new Vector3(Wide / 2f, High / 2f, Deep + 0.5f), new Vector3(Wide + 2f, High, 1f));
            var spider = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Robots/RobotSpider.prefab"));
            m_Made.Add(spider);
            m_Spider = spider.GetComponent<SpiderBot>();
            m_Animator = spider.GetComponent<RobotAnimator>();
            m_Min = new Vector3(SpiderPath.Off, 0f, SpiderPath.Off);
            m_Max = new Vector3(Wide - SpiderPath.Off, 0f, Deep - SpiderPath.Off);
            var body = m_Spider.Body.Model;
            m_Shell = body.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Body" || f.name == "Yarn")
                .SelectMany(f => f.sharedMesh.vertices.Where((_, i) => i % 7 == 0).Select(v => body.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Clear()
        {
            foreach (var go in m_Made) Object.DestroyImmediate(go);
            m_Made.Clear();
        }

        /// <summary>How far inside the room a point is: to its nearest surface, below 0 — inside a wall.</summary>
        static float Free(Vector3 p) => Mathf.Min(Mathf.Min(p.x, Wide - p.x), Mathf.Min(p.z, Deep - p.z), Mathf.Min(p.y, High - p.y));

        static int Surface(Vector3 p)
        {
            var off = new[] { p.x, Wide - p.x, p.z, Deep - p.z, p.y, High - p.y };
            return System.Array.IndexOf(off, off.Min());
        }

        sealed class Worst
        {
            public float Foot, Knee = 1f, Body = 1f, Shin = 1f, Stretch;
            public int Surfaces, Frames, Missed;
            public string Where = "", Far = "", Bent = "";
            public override string ToString() => $"feet off the surface {Foot * 1000f:0} mm, knees {Knee * 1000f:0} mm free, shins {Shin * 1000f:0} mm, body {Body * 1000f:0} mm, legs miss their feet by {Stretch * 1000f:0} mm, on {Surfaces} surfaces at once; {Where}; {Far}, {Missed} of {Frames * 8}; {Bent}";
        }

        void Frame(Vector3 pos, Quaternion rot, Worst w, bool look)
        {
            m_Spider.transform.SetPositionAndRotation(pos, rot);
            m_Spider.Body.Step(-1f, 0.4f, 0.7f, false, Dt);
            m_Animator.Tick(Dt);
            m_Spider.Body.Legs.Step(Dt);
            if (!look) return;
            w.Frames++;
            var on = new HashSet<int>();
            foreach (var leg in m_Spider.Body.Legs.Legs)
            {
                var foot = leg.Knee.TransformPoint(leg.FootInKnee);
                if (!leg.Stepping)
                {
                    w.Foot = Mathf.Max(w.Foot, Mathf.Abs(Free(leg.Planted)));
                    float miss = Vector3.Distance(foot, leg.Planted);
                    if (miss > 0.04f) w.Missed++;
                    if (miss > w.Stretch) (w.Stretch, w.Far) = (miss, $"a leg of group {leg.Group} out of reach at {pos}");
                    on.Add(Surface(leg.Planted));
                }
                float knee = Free(leg.Knee.position);
                if (knee < w.Knee) (w.Knee, w.Bent) = (knee, $"knee nearest at {leg.Knee.position}, hip {leg.Hip.position}, foot {foot}, stepping {leg.Stepping}");
                w.Shin = Mathf.Min(w.Shin, Free(Vector3.Lerp(leg.Knee.position, foot, 0.5f)));
            }
            w.Surfaces = Mathf.Max(w.Surfaces, on.Count);
            float body = m_Shell.Min(v => Free(m_Spider.Body.Model.TransformPoint(v)));
            if (body < w.Body) (w.Body, w.Where) = (body, $"body nearest at {pos}");
        }

        void Check(Worst w, int surfaces)
        {
            TestContext.WriteLine(w.ToString());
            Assert.Less(w.Foot, 0.005f, w.ToString());
            Assert.Greater(w.Knee, 0f, w.ToString());
            Assert.Greater(w.Shin, 0f, w.ToString());
            Assert.Greater(w.Body, 0f, w.ToString());
            Assert.Less(w.Stretch, 0.04f, w.ToString());
            Assert.GreaterOrEqual(w.Surfaces, surfaces, w.ToString());
        }

        [Test]
        public void RoundTheRoomEveryFootStandsOnAWallOrTheCeiling([Values(1f, -1f)] float dir, [Values(false, true)] bool rushes)
        {
            var p = m_Spider.Profile;
            float speed = rushes ? p.RushSpeed : p.CrawlSpeed, loop = 2f * (m_Max.x - m_Min.x + m_Max.z - m_Min.z), t = 2f;
            var w = new Worst();
            var rot = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, t, dir).rot;
            m_Spider.transform.SetPositionAndRotation(SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, t, dir).pos, rot);
            m_Animator.Setup();
            m_Spider.Body.Legs.Setup();
            for (float gone = -1f; gone < loop; gone += speed * Dt)
            {
                var (at, to) = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, t + gone * dir, dir);
                rot = Quaternion.RotateTowards(rot, to, (rushes ? 600f : 300f) * Dt);
                Frame(at, rot, w, gone > 0f);
            }
            Check(w, 3);
        }

        [Test]
        public void OverTheCeilingEveryFootStandsOnIt()
        {
            var p = m_Spider.Profile;
            var from = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, 2f, 1f);
            var path = new List<(Vector3 pos, Quaternion rot)>();
            Assert.IsTrue(SpiderPath.Crossing(path, from, SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, 2f + 9.9f, 1f), High));
            m_Spider.transform.SetPositionAndRotation(from.pos, from.rot);
            m_Animator.Setup();
            m_Spider.Body.Legs.Setup();
            var w = new Worst();
            for (int i = 0; i < 30; i++) Frame(from.pos, from.rot, w, false);
            var (at, rot) = from;
            foreach (var (to, facing) in path)
                while ((at - to).sqrMagnitude > 1e-6f)
                {
                    at = Vector3.MoveTowards(at, to, p.CrawlSpeed * Dt);
                    rot = Quaternion.RotateTowards(rot, facing, 300f * Dt);
                    Frame(at, rot, w, true);
                }
            Check(w, 2);
        }

        [Test]
        public void ItsWayRoundTheRoomHasNoJumps()
        {
            float loop = 2f * (m_Max.x - m_Min.x + m_Max.z - m_Min.z);
            var was = SpiderPath.Wall(m_Min, m_Max, 2.6f, 0f, 1f);
            for (float t = 0.02f; t <= loop + 0.02f; t += 0.02f)
            {
                var now = SpiderPath.Wall(m_Min, m_Max, 2.6f, t, 1f);
                Assert.Less(Vector3.Distance(was.pos, now.pos), 0.021f, $"at {t}");
                Assert.Less(Quaternion.Angle(was.rot, now.rot), 2f, $"at {t}");
                was = now;
            }
        }
    }
}
