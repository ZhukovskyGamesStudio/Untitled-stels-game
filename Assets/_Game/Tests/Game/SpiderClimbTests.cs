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

        float OffWebs(Vector3 p) => m_Spider.Body.Legs.Webs.Select(s => Mathf.Abs(Vector3.Dot(p - s.Origin, s.Normal))).DefaultIfEmpty(1f).Min();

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

        void Frame(Vector3 pos, Quaternion rot, Worst w, bool look, float coil = -1f)
        {
            m_Spider.transform.SetPositionAndRotation(pos, rot);
            m_Spider.Body.Step(coil, m_Spider.Profile.CoilTime, m_Spider.Profile.LeapTime, false, Dt);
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
                    if (!leg.Loose) w.Foot = Mathf.Max(w.Foot, Mathf.Min(Mathf.Abs(Free(leg.Planted)), OffWebs(leg.Planted)));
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

        string Say(Transform part)
        {
            var l = m_Spider.Body.Legs.Legs.First(x => part.IsChildOf(x.Hip));
            return $"hip {l.Hip.position} knee {l.Knee.position} foot {l.Knee.TransformPoint(l.FootInKnee)} stepping {l.Stepping} loose {l.Loose} roll {l.Roll:0}";
        }

        /// <summary>The needles, shins and thighs as they are drawn, in the space of the part they hang on.</summary>
        List<(Transform part, Vector3[] at)> Drawn() => m_Spider.Body.Legs.Legs.SelectMany(l => l.Hip.GetComponentsInChildren<MeshFilter>())
            .Select(f => (f.transform, f.sharedMesh.vertices.Where((_, i) => i % 5 == 0).ToArray())).ToList();

        /// <summary>The user 2026-12-27: before its leap it put its legs into the wall (turned upright at once while still in the corner).</summary>
        [Test]
        public void GatheringLeapingAndComingBackItsLegsStayOutOfTheWalls([Values(1f, -1f)] float dir)
        {
            var p = m_Spider.Profile;
            float loop = 2f * (m_Max.x - m_Min.x + m_Max.z - m_Min.z);
            var drawn = Drawn();
            var log = new System.Text.StringBuilder();
            float worst = 1f, gathered = 1f;
            for (float t = 0f; t < loop; t += 0.45f)
            {
                var (at, rot) = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, t - 2f * dir, dir);
                m_Spider.transform.SetPositionAndRotation(at, rot);
                m_Animator.Setup();
                m_Spider.Body.Legs.Setup();
                foreach (var l in m_Spider.Body.Legs.Legs) l.Ready = false;
                var w = new Worst();
                for (float gone = -2f; gone < 0f; gone += p.RushSpeed * Dt)
                {
                    (at, var to) = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, t + gone * dir, dir);
                    rot = Quaternion.RotateTowards(rot, to, 600f * Dt);
                    Frame(at, rot, w, false);
                }
                float free = 1f, gathers = 1f, before = drawn.Min(d => d.at.Min(v => Free(d.part.TransformPoint(v))));
                string where = "";
                // to someone in the room, then to someone right under it by the wall
                var room = new Vector3(Wide / 2f, 0.2f, Deep / 2f);
                var prey = Mathf.RoundToInt(t / 0.45f) % 2 == 0 ? room : new Vector3(Mathf.Clamp(at.x, 0.35f, Wide - 0.35f), 0.2f, Mathf.Clamp(at.z, 0.35f, Deep - 0.35f));
                (Vector3 pos, Quaternion rot) wall = (at, rot), landed = default;
                for (float since = 0f; since < p.CoilTime + p.LeapTime + p.ReturnTime; since += Dt)
                {
                    var now = wall;
                    if (since >= p.CoilTime + p.LeapTime) now = SpiderPath.Return(landed, wall, (since - p.CoilTime - p.LeapTime) / p.ReturnTime);
                    else if (since >= p.CoilTime) now = landed = SpiderPath.Leap(wall, prey, (since - p.CoilTime) / p.LeapTime);
                    Frame(now.pos, now.rot, w, true, since);
                    foreach (var (part, vs) in drawn)
                    {
                        float f = vs.Min(v => Free(part.TransformPoint(v)));
                        if (since < p.CoilTime) gathers = Mathf.Min(gathers, f);
                        if (f < free) (free, where) = (f, $"{part.name} at {since:0.00} s [{Say(part)}]");
                    }
                }
                log.AppendLine($"t {t:0.0} before {before * 1000f:0} then {free * 1000f:0} mm {where}; {w}");
                worst = Mathf.Min(worst, free);
                gathered = Mathf.Min(gathered, gathers);
            }
            TestContext.WriteLine(log.ToString());
            // (a needle's point is as thick as this over the spot it stands on)
            Assert.Greater(gathered, -0.009f, log.ToString());
            Assert.Greater(worst, -0.02f, log.ToString());
        }

        /// <summary>The user 2026-12-27: the spider must be able to walk over its web as over the walls.</summary>
        [Test]
        public void OverAWebEveryFootStandsOnItAsOnAWall([Values(-7f, 0f, 7f)] float lean, [Values(false, true)] bool fromTheOtherSide, [Values(0.2f, 1f)] float dip)
        {
            var p = m_Spider.Profile;
            const float half = LevelMetrics.WallThickness / 2f;
            var strand = new SpiderWebs.Strand { A = new Vector3(3f, SpiderWebs.Foot, -half + 0.11f), B = new Vector3(3f, SpiderWebs.Foot, Deep - 1f), Top = High + SpiderWebs.IntoCeiling, Lean = lean };
            var sheet = SpiderWebs.Surface(strand);
            m_Spider.Body.Legs.Webs = new[] { sheet };
            Assert.IsTrue(SpiderPath.Walkable(sheet, m_Min, m_Max, p.CrawlHeight, out float t));
            float dir = fromTheOtherSide ? -1f : 1f;
            var w = new Worst();
            var (pos, rot) = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, t - 1.8f * dir, dir);
            m_Spider.transform.SetPositionAndRotation(pos, rot);
            m_Animator.Setup();
            m_Spider.Body.Legs.Setup();
            for (float to = 1.8f; to > SpiderPath.TurnOff; to -= p.CrawlSpeed * Dt)
            {
                (pos, rot) = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, t - to * dir, dir);
                Frame(pos, rot, w, false);
            }
            var path = new List<(Vector3 pos, Quaternion rot)>();
            var end = SpiderPath.Bridge(path, sheet, (pos, rot), m_Min, m_Max, p.CrawlHeight, High, dip);
            for (int i = 1; i < path.Count; i++)
            {
                Assert.Less(Vector3.Distance(path[i - 1].pos, path[i].pos), 0.07f, $"point {i}");
                Assert.Less(Quaternion.Angle(path[i - 1].rot, path[i].rot), 12f, $"point {i}");
            }
            var wall = SpiderPath.Wall(m_Min, m_Max, p.CrawlHeight, end.t, end.dir);
            Assert.Less(Vector3.Distance(path[^1].pos, wall.pos), 0.001f);
            Assert.Less(Quaternion.Angle(path[^1].rot, wall.rot), 0.5f);
            Assert.Greater(wall.pos.z, Deep - 0.2f, "on the opposite wall");
            float ends = -Mathf.Sign(Vector3.Dot(pos - sheet.Origin, sheet.Normal)) * Vector3.Dot(wall.pos - sheet.Origin, sheet.Normal);
            Assert.Greater(ends, 0.2f, "past the web: it does not come back to the same one");

            float side = Mathf.Sign(Vector3.Dot(pos - sheet.Origin, sheet.Normal));
            int step = 1, held = 0, cut = 0, frames = 0;
            float most = 0f;
            string where = "";
            for (bool over = false; !over;)
            {
                over = SpiderPath.Follow(path, ref step, ref pos, ref rot, p.CrawlSpeed * Dt);
                Frame(pos, rot, w, true);
                frames++;
                var body = m_Spider.Body.Model;
                var middle = body.TransformPoint(new Vector3(0f, 0.12f, 0f));
                foreach (var v in m_Shell)
                {
                    var at = body.TransformPoint(v);
                    if (sheet.Meets(middle, (at - middle).normalized, (at - middle).magnitude, out _, out _)) { cut++; where = $"body at {pos}, {at}"; break; }
                }
                int on = 0;
                foreach (var leg in m_Spider.Body.Legs.Legs)
                {
                    var foot = leg.Knee.TransformPoint(leg.FootInKnee);
                    if (!leg.Stepping && Mathf.Abs(Vector3.Dot(leg.Planted - sheet.Origin, sheet.Normal)) < 0.003f && leg.Planted.z < Deep - 0.99f) on++;
                    float through = -side * Vector3.Dot(leg.Knee.position - sheet.Origin, sheet.Normal);
                    if (leg.Knee.position.z < Deep - 1.5f && through > most) most = through;
                }
                held = Mathf.Max(held, on);
            }
            string all = $"{w}; {held} feet on the web at once, body through it in {cut} of {frames} frames ({where}), knees {most * 1000f:0} mm";
            TestContext.WriteLine(all);
            Assert.GreaterOrEqual(held, 5, all);
            Assert.AreEqual(0, cut, all);
            Assert.Less(most, 0.001f, all);
            Assert.Less(w.Foot, 0.005f, all);
            Assert.Greater(w.Knee, 0f, all);
            Assert.Greater(w.Body, 0f, all);
            Assert.Less(w.Stretch, 0.06f, all);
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
