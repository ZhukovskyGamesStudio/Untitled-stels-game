using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Robots called to one spot spread out instead of jamming in it (<see cref="BackupPlan"/>).</summary>
    public class BackupPlanTests
    {
        [Test]
        public void TheSpotIsALittleAheadOfWhereTheIntruderRan()
        {
            var seen = new Vector3(1f, 0f, 1f);
            Assert.AreEqual(seen, BackupPlan.Lead(seen, Vector3.zero, 1.2f, 4f), "standing still: where they were seen");
            Assert.AreEqual(new Vector3(4.6f, 0f, 1f).x, BackupPlan.Lead(seen, new Vector3(3f, 0f, 0f), 1.2f, 4f).x, 1e-4f, "1.2 s ahead");
            var far = BackupPlan.Lead(seen, new Vector3(0f, 5f, 10f), 1.2f, 4f);
            Assert.AreEqual(4f, (far - seen).magnitude, 1e-4f, "never further than the most");
            Assert.AreEqual(seen.y, far.y, "flat: a jump does not send them up");
        }

        [Test]
        public void TheNearestTakesTheSpotTheNextTheDoorwaysTheRestStandRound()
        {
            var spot = Vector3.zero;
            var robots = new[] { new Vector3(10f, 0f, 0f), new Vector3(3f, 0f, 0f), new Vector3(-8f, 0f, 0f), new Vector3(0f, 0f, 9f), new Vector3(0f, 0f, -12f) };
            var posts = new[] { new Vector3(-4f, 0f, 0f), new Vector3(4f, 0f, 1f) };
            var to = BackupPlan.Assign(spot, robots, posts, 2.5f);
            Assert.AreEqual(spot, to[1], "the nearest goes to the spot itself");
            Assert.AreEqual(posts[0], to[2], "the next nearest covers the doorway on its side");
            Assert.AreEqual(posts[1], to[3], "the third the other doorway");
            foreach (int i in new[] { 0, 4 }) Assert.AreEqual(2.5f, (to[i] - spot).magnitude, 1e-4f, "the rest stand round it");
            Assert.Greater(to[0].x, 0f, "on the side it comes from (it does not walk through the others)");
            Assert.Less(to[4].z, 0f);
            Assert.AreEqual(robots.Length, to.Distinct().Count(), "nobody shares a place");
        }

        [Test]
        public void RobotsFromOneSideStandApart()
        {
            var robots = Enumerable.Range(0, 6).Select(i => new Vector3(8f + i, 0f, 0.1f * i)).ToArray();
            var to = BackupPlan.Assign(Vector3.zero, robots, new Vector3[0], 2.5f);
            for (int a = 0; a < to.Length; a++)
                for (int b = a + 1; b < to.Length; b++)
                    Assert.Greater((to[a] - to[b]).magnitude, 1.2f, $"{a} and {b} would bump into each other");
        }

        [Test]
        public void NobodyCalledNothingToDo()
        {
            Assert.AreEqual(0, BackupPlan.Assign(Vector3.zero, new Vector3[0], null, 2.5f).Length);
            Assert.AreEqual(Vector3.one, BackupPlan.Assign(Vector3.one, new[] { Vector3.zero }, null, 2.5f)[0]);
        }
    }
}
