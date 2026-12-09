using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// No partial classes in the project: a class is small and does one job, a bigger job is several classes. The classes
    /// still split into partial files are listed here until each is made of classes of its own; the list only shrinks.
    /// </summary>
    public class NoPartialClassTests
    {
        /// <summary>Still partial (to be broken into classes of their own). Do not add to it.</summary>
        static readonly string[] NotYetBrokenUp =
        {
            "AssetBuilder", "DevAutomation", "Furnisher", "GameManager", "PlayerController", "RobotController",
            "InventoryUI", "PlayerInventory",
        };

        static readonly Regex Partial = new(@"\bpartial\s+(class|struct|record|interface)\s+(\w+)");

        static (string file, string type)[] PartialTypes() =>
            new[] { "Assets/_Game/Scripts", "Assets/_Game/Editor", "Assets/_Game/Tests" }
                .SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories))
                .SelectMany(f => Partial.Matches(File.ReadAllText(f)).Cast<Match>().Select(m => (f.Replace('\\', '/'), m.Groups[2].Value)))
                .ToArray();

        [Test]
        public void NoNewPartialClasses()
        {
            var fresh = PartialTypes().Where(p => !NotYetBrokenUp.Contains(p.type)).Select(p => $"{p.type} ({p.file})").Distinct().ToArray();
            Assert.IsEmpty(fresh, "partial classes are not allowed: make the job a class of its own");
        }

        [Test]
        public void TheListOfOldOnesOnlyShrinks()
        {
            var still = PartialTypes().Select(p => p.type).ToHashSet();
            var done = NotYetBrokenUp.Where(t => !still.Contains(t)).ToArray();
            Assert.IsEmpty(done, "no longer partial: take it off NotYetBrokenUp");
        }
    }
}
