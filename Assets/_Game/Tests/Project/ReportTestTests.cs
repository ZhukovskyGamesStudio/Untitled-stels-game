using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// Every explicit test (a report or a debug run, started by name: FILTER=…) is also in the category "Report": a run by
    /// test assembly (Tools/dev.sh tests and cycle) leaves that category out — Unity runs the explicit tests of the
    /// assemblies it is given, and the reports took a minute of every run.
    /// </summary>
    public class ReportTestTests
    {
        static readonly Regex Explicit = new(@"\[Explicit\b[^\]]*\]");

        [Test]
        public void ExplicitTestsAreReports()
        {
            var bare = Directory.GetFiles("Assets/_Game/Tests", "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith("ReportTestTests.cs"))
                .SelectMany(f => Explicit.Matches(File.ReadAllText(f)).Cast<Match>()
                    .Where(m => !m.Value.Contains("Category(\"Report\")"))
                    .Select(_ => f.Replace('\\', '/')))
                .Distinct().ToArray();
            Assert.IsEmpty(bare, "an explicit test goes with [Category(\"Report\")] in the same attribute list");
        }
    }
}
