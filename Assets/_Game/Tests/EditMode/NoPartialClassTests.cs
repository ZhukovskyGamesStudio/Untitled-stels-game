using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// No partial classes in the project: a class is small and does one job, a bigger job is several classes (a big
    /// component holds its subjects as parts of their own, see the stealth-code skill).
    /// </summary>
    public class NoPartialClassTests
    {
        static readonly Regex Partial = new(@"\bpartial\s+(class|struct|record|interface)\s+(\w+)");

        [Test]
        public void NoPartialClasses()
        {
            var found = new[] { "Assets/_Game/Scripts", "Assets/_Game/Editor", "Assets/_Game/Tests" }
                .SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories))
                .Where(f => !f.EndsWith("NoPartialClassTests.cs"))
                .SelectMany(f => Partial.Matches(File.ReadAllText(f)).Cast<Match>().Select(m => $"{m.Groups[2].Value} ({f.Replace('\\', '/')})"))
                .Distinct().ToArray();
            Assert.IsEmpty(found, "partial classes are not allowed: make the job a class of its own");
        }
    }
}
