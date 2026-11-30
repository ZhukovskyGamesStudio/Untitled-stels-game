using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Where a big house's generation time goes (L7: the biggest headquarters took 8 s): the largest of a few houses of each
    /// slow kind, generated alone, with <see cref="LevelGenerator.Timing"/>'s counters → Logs/generation_timings.txt.
    /// </summary>
    [Explicit("writes a report: Logs/generation_timings.txt")]
    public class GenerationTimings
    {
        [Test]
        public void WriteReport()
        {
            var config = Resources.Load<Stealth.Configs.GameConfig>("GameConfig").Level;
            var sb = new StringBuilder();
            foreach (var kind in new[] { HouseKind.Headquarters, HouseKind.Business, HouseKind.Warehouse, HouseKind.Office })
            {
                // the house of this kind at each of the late houses, the biggest of them
                var seeds = Enumerable.Range(0, 6).Select(i => HouseKinds.SeedOf(kind, 8, 1000 + i * 7919)).ToArray();
                var layouts = seeds.Select(s => LevelGenerator.Generate(s, 8, config.Building, config.Security, 2, config.Features)).ToArray();
                var big = layouts.OrderByDescending(l => l.FloorArea).First();
                LevelGenerator.Timing.Reset();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                LevelGenerator.Generate(big.Seed, big.LevelIndex, config.Building, config.Security, 2, config.Features);
                long all = watch.ElapsedMilliseconds;
                sb.AppendLine($"=== {kind}: seed {big.Seed}, {big.FloorArea:0} m², {big.Plan.Rooms.Count} rooms, {big.Floors} floors — {all} ms, the plan accepted at attempt {big.PlanAttempt}; attempts of the 6: {string.Join(" ", layouts.Select(x => x.PlanAttempt))}");
                sb.AppendLine($"  plan {LevelGenerator.Timing.Plan} ms, check {LevelGenerator.Timing.Check}, furnish {LevelGenerator.Timing.Furnish}, walk {LevelGenerator.Timing.Walk}; " +
                              $"walk grid {LevelGenerator.Timing.Grid}, flood {LevelGenerator.Timing.Flood}, reach {LevelGenerator.Timing.Reach}, barrier {LevelGenerator.Timing.Barrier} in {LevelGenerator.Timing.Rounds} rounds");
            }
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "generation_timings.txt"), sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
