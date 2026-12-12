using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// The test and debug hooks (<c>DevFlags</c>) are set by the autopilot (Stealth.Dev) and tests only: the game reads them
    /// and never writes them — a flag consumed once (the forced seed, the forced level) is taken through its Take method.
    /// </summary>
    public class DevFlagsTests
    {
        static readonly Regex Write = new(@"\bDevFlags\.(\w+)\s*(?:=(?!=)|\+=|-=|\+\+|--)");

        [Test]
        public void TheGameReadsTheDevFlagsButNeverSetsThem()
        {
            const string root = "Assets/_Game/Scripts/";
            var writes = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/'))
                .Where(f => !f.StartsWith(root + "Dev/") && !f.EndsWith("/DevFlags.cs"))
                .SelectMany(f => File.ReadAllLines(f).Select((line, i) => (f, i, line)))
                .Where(x => Write.IsMatch(x.line.Split("//")[0]))
                .Select(x => $"{x.f.Substring(root.Length)}:{x.i + 1}: {x.line.Trim()}")
                .ToArray();
            Assert.IsEmpty(writes, "game code sets a dev flag: the autopilot sets them (a flag used once — a Take method in DevFlags)");
        }
    }
}
