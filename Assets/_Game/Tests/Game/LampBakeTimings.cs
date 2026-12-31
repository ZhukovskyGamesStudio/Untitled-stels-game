using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>What a real house's lamp shadows cost the graphics card (<see cref="LampBake"/>): by hand, with a graphics device.</summary>
    public class LampBakeTimings
    {
        static void Wait()
        {
            using var b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 4);
            b.SetData(new uint[1]);
            AsyncGPUReadback.Request(b).WaitForCompletion();
        }

        /// <summary>Each pass of the bake by itself: its rays as they are counted, its time, and the rooms that take the most.</summary>
        static void Passes(LevelLayout layout, long part)
        {
            var baker = LampBake.s_Baker;
            var parts = new List<LampBakeGrid.Unit>();
            for (int mode = 0; mode < baker.Modes; mode++)
            {
                long rays = 0, dispatches = 0;
                var clock = Stopwatch.StartNew();
                for (int f = 0; f < baker.Grid.Floors; f++)
                {
                    parts.Clear();
                    baker.PlanWhole(f, mode, part, parts);
                    int n = 0;
                    dispatches += parts.Count;
                    foreach (var one in parts)
                    {
                        baker.Bake(one.Box, mode);
                        rays += one.Rays;
                        if (++n % 8 == 0) Wait();
                    }
                    Wait();
                }
                TestContext.WriteLine($"pass {mode} in {dispatches} parts of {part / 1e6:0.0#} M rays: {rays / 1e6:0} M rays, {clock.Elapsed.TotalMilliseconds:0} ms");
                if (part != 2_000_000) continue;
                var by = layout.Rooms.Select(r => (r, a: baker.RaysAPoint(r.Id, mode, new Rect(r.Bounds.center - Vector2.one * 0.5f, Vector2.one)))).OrderByDescending(x => x.a * x.r.Area).Take(8);
                TestContext.WriteLine("  most (rays a point x m2): " + string.Join(", ", by.Select(x => $"{x.r.Type} {x.a} x {x.r.Area:0}")));
            }
        }

        /// <summary>
        /// The baked map against the one kept in Logs/bake_&lt;name&gt;.bin by the first run (delete it to keep another): how far
        /// the points' values are apart, in 255ths.
        /// </summary>
        static void Compare(string name, RenderTexture map)
        {
            byte[] now = null;
            AsyncGPUReadback.Request(map, 0, 0, map.width, 0, map.height, 0, map.volumeDepth, TextureFormat.RGBA32, r =>
            {
                if (r.hasError) return;
                int layer = r.layerDataSize;
                now = new byte[layer * r.layerCount];
                for (int z = 0; z < r.layerCount; z++) Unity.Collections.NativeArray<byte>.Copy(r.GetData<byte>(z), 0, now, z * layer, layer);
            }).WaitForCompletion();
            Assert.IsNotNull(now, "the map cannot be read back");
            string file = $"Logs/bake_{name}.bin";
            if (!System.IO.File.Exists(file))
            {
                System.IO.File.WriteAllBytes(file, now);
                TestContext.WriteLine($"{name}: kept in {file}");
                return;
            }
            var was = System.IO.File.ReadAllBytes(file);
            long lit = 0, sum = 0, signed = 0, over8 = 0, over16 = 0, over32 = 0;
            for (int i = 0; i < now.Length; i++)
            {
                if (i % 4 == 3 || (now[i] == 0 && was[i] == 0)) continue;
                int d = now[i] - was[i], a = System.Math.Abs(d);
                lit++;
                sum += a;
                signed += d;
                if (a > 8) over8++;
                if (a > 16) over16++;
                if (a > 32) over32++;
            }
            TestContext.WriteLine($"{name}: {lit / 1e6:0.0} M values, apart by {sum / (double)lit:0.00} of 255 (brighter by {signed / (double)lit:0.000}), over 8: {100.0 * over8 / lit:0.00} %, over 16: {100.0 * over16 / lit:0.00} %, over 32: {100.0 * over32 / lit:0.000} %");
        }

        /// <summary>The house the drive of 2026-12-31 baked for 36 s, by shares of rays a frame, then by the size of its parts; and what a change of the kernel did to its maps.</summary>
        [Test, Explicit("a measurement"), Category("Report")]
        public void HowLongABigHousesLampsTake()
        {
            string cannot = LampBake.Unsupported();
            if (cannot != null) Assert.Ignore(cannot);
            const int seed = 1730206787;
            var on = typeof(RoomLight).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            var lines = new List<string>();
            LampBake.s_Able = true;
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // (the bake lets go with Destroy, as in play)
            try
            {
                var layout = LevelGenerator.Generate(seed, 0);
                var root = ActiveLevel.Load(layout, TestAssets.LevelArt);
                foreach (var lamp in root.GetComponentsInChildren<RoomLight>()) if (!RoomLight.All.Contains(lamp)) on.Invoke(lamp, null);
                PropBatches.s_Whole.Value = true; // (nothing merges outside play: every piece casts for itself)
                TestContext.WriteLine($"{layout.PlanKind} {layout.Rooms.Count} rooms, {RoomLight.All.Count} lamps");
                foreach (long rays in new long[] { 2_000_000, 8_000_000 })
                {
                    LampBake.Clear();
                    DevFlags.BakeRays = rays;
                    var whole = Stopwatch.StartNew();
                    var steps = new List<double>();
                    var one = new Stopwatch();
                    while (!LampBake.Ready && LampBake.Failure == null && steps.Count < 20000)
                    {
                        one.Restart();
                        LampBake.Step();
                        Wait();
                        AsyncGPUReadback.WaitAllRequests();
                        steps.Add(one.Elapsed.TotalMilliseconds);
                    }
                    var r = LampBake.Last;
                    Assert.IsTrue(LampBake.Ready, LampBake.Failure ?? "never done");
                    var bake = steps.Skip(steps.Count - r.Frames).OrderBy(x => x).ToList();
                    var begin = steps.Take(steps.Count - r.Frames).ToList();
                    lines.Add($"{rays / 1e6:0} M a step: {LampBake.s_Baker.Structures} structures, {begin.Count(x => x > 25)} steps over 25 ms, {r.Fixtures} fixtures, {r.Triangles / 1e6:0.0} M triangles, {r.Rays / 1e6:0} M rays, begun in {begin.Sum():0} ms over {begin.Count} steps (longest {string.Join(", ", begin.Select((ms, i) => (ms, i)).OrderByDescending(x => x.ms).Take(5).Select(x => $"{x.ms:0} at {x.i}"))}), "
                        + $"baked in {r.BakeMs:0} ms over {r.Frames} steps (half within {bake[bake.Count / 2]:0.0}, 95 % within {bake[(int)(bake.Count * 0.95)]:0.0}, longest {bake[^1]:0.0}), whole {whole.Elapsed.TotalSeconds:0.0} s{(LampBake.Failure != null ? " FAILED " + LampBake.Failure : "")}");
                    TestContext.WriteLine(lines[^1]);
                }
                foreach (long part in new long[] { 500_000, 2_000_000, 8_000_000 }) Passes(layout, part);
                Compare("map", LampBake.s_Baker.Map);
                Compare("doors", LampBake.s_Baker.DoorMap);
            }
            finally
            {
                DevFlags.BakeRays = 0;
                LampBake.Clear();
                LampBake.s_Able = false;
                RoomLight.All.Clear();
                PropBatches.Clear();
                ActiveLevel.Clear();
            }
        }
    }
}
