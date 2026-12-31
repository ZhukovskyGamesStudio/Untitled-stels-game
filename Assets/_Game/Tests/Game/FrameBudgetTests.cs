using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Work spread over frames: how much of it one frame does (<see cref="FrameBudget"/>), and where the long sums run (<see cref="BackgroundCores"/>).</summary>
    public class FrameBudgetTests
    {
        [SetUp, TearDown]
        public void Fresh() => FrameBudget.ResetStatics();

        static IEnumerator Steps(int count, int msEach, List<int> done)
        {
            for (int i = 0; i < count; i++)
            {
                if (msEach > 0) Thread.Sleep(msEach);
                done.Add(i);
                yield return null;
            }
        }

        [Test]
        public void SmallStepsFillAFrameAndLongOnesEndIt()
        {
            var done = new List<int>();
            Assert.IsFalse(FrameBudget.Run(Steps(20, 0, done)), "all of them fit");
            Assert.AreEqual(20, done.Count);
            done.Clear();
            var slow = Steps(50, 3, done);
            Assert.IsTrue(FrameBudget.Run(slow), "not all of them fit");
            Assert.That(done.Count, Is.InRange(1, 3), "6 ms of 3 ms steps");
        }

        [Test]
        public void TheJobsOfOneFrameShareItAndEachStillMoves()
        {
            var first = new List<int>();
            var second = new List<int>();
            FrameBudget.Run(Steps(50, 4, first));
            Assert.IsTrue(FrameBudget.Run(Steps(50, 0, second)));
            Assert.AreEqual(1, second.Count, "the frame is spent: one step, so that no job stands still");
        }

        [Test]
        public void AStepThatWaitsEndsTheFrame()
        {
            int steps = 0;
            IEnumerator Waits()
            {
                steps++;
                FrameBudget.EndFrame();
                yield return null;
                steps++;
            }
            var job = Waits();
            Assert.IsTrue(FrameBudget.Run(job));
            Assert.AreEqual(1, steps);
            Assert.IsFalse(FrameBudget.Run(job));
            Assert.AreEqual(2, steps);
        }

        [Test]
        public void OutsideAJobTheBudgetIsNeverSpent()
        {
            FrameBudget.EndFrame();
            Assert.IsFalse(FrameBudget.Over);
            bool ran = false;
            foreach (var _ in FrameBudget.Await(Task.Run(() => { Thread.Sleep(20); ran = true; }))) Assert.Fail("it waits at once");
            Assert.IsTrue(ran);
        }

        [Test]
        public void ALoopInsideALoopEndsOnTheBackgroundThreads()
        {
            int sum = 0, other = 0;
            Task.Run(() => Parallel.For(0, 64, BackgroundCores.Options, i =>
            {
                if (Thread.CurrentThread.Priority != System.Threading.ThreadPriority.BelowNormal) Interlocked.Increment(ref other);
                Parallel.For(0, 64, BackgroundCores.Options, j => Interlocked.Add(ref sum, j));
            })).Wait(10000);
            Assert.AreEqual(64 * 2016, sum);
            Assert.AreEqual(0, other, "nothing of it on the threads the frame needs");
        }

        /// <summary>How long each step of the decor's plan holds a frame: a step far over the budget wants cutting.</summary>
        [Test, Explicit("a report"), Category("Report")]
        public void DecorPlanSteps()
        {
            foreach (var (seed, level) in new[] { (8, 1), (12, 2), (42, 5) })
            {
                var layout = TestHouses.Get(seed, level);
                ActiveLevel.Load(layout, TestAssets.LevelArt);
                var style = UnityEditor.AssetDatabase.LoadAssetAtPath<Stealth.Configs.VisualStyle>("Assets/_Game/Data/Styles/S16_Derelict.asset");
                var g = Stealth.Configs.GameConfig.Load().Styles.AllLooks().First(l => l.Kind == layout.PlanKind).Dress(style.Geometry, layout);
                var ms = new List<double>();
                for (int round = 0; round < 2; round++) // (the second: the code compiled, as in the player)
                {
                    ms.Clear();
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    foreach (var _ in ArchitecturePlanner.PlanSteps(ActiveLevel.Shell, layout, g, new List<DecorPiece>()))
                    {
                        ms.Add(watch.Elapsed.TotalMilliseconds);
                        watch.Restart();
                    }
                    ms.Add(watch.Elapsed.TotalMilliseconds);
                }
                int faces = ActiveLevel.Shell.Walls.Count;
                TestContext.WriteLine($"{layout.Kind} {seed}: {faces} faces {ms.Take(faces).Sum():0.0} ms, the longest {ms.Take(faces).Max():0.0}; then {ms.Count - faces} steps {ms.Skip(faces).Sum():0.0} ms, the longest {string.Join(", ", ms.Skip(faces).Select((x, i) => (x, i)).OrderByDescending(s => s.x).Take(6).Select(s => $"{s.x:0.0} (step {s.i})"))}");
                ActiveLevel.Clear();
            }
        }

        [Test]
        public void MergedOverFramesTheMeshesAreTheSame()
        {
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var shape = mesh.GetComponent<MeshFilter>().sharedMesh;
            var material = mesh.GetComponent<MeshRenderer>().sharedMaterial;
            Object.DestroyImmediate(mesh);
            MeshBatcher Filled()
            {
                var b = new MeshBatcher(Matrix4x4.identity);
                for (int i = 0; i < 60; i++)
                    b.Add(new Vector3Int(i % 20, 0, 0), new BatchLook { Shadows = UnityEngine.Rendering.ShadowCastingMode.On }, material, shape, 0, Matrix4x4.Translate(Vector3.right * i));
                return b;
            }
            var once = Filled().Bake();
            var into = new List<BakedBatch>();
            var steps = Filled().BakeSteps(into).GetEnumerator();
            for (int frame = 0; FrameBudget.Run(steps); frame++)
            {
                FrameBudget.ResetStatics(); // (the next frame)
                Assert.Less(frame, 1000000);
            }
            Assert.AreEqual(once.Count, into.Count);
            for (int i = 0; i < once.Count; i++)
            {
                CollectionAssert.AreEqual(once[i].Mesh.vertices, into[i].Mesh.vertices);
                CollectionAssert.AreEqual(once[i].Mesh.triangles, into[i].Mesh.triangles);
                Assert.AreEqual(once[i].Mesh.bounds, into[i].Mesh.bounds);
            }
        }
    }
}
