using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// The project enters Play without reloading the code (Enter Play Mode Options: no domain reload), so a static field
    /// keeps what the last Play left in it — a broken culling stays off, a list holds the last session's players, a flag
    /// set mid-build stays set. Every mutable static of the game's code (a field, an auto-property with a setter, a
    /// field-like event, a static readonly list or dictionary) is put back by its class's
    /// <c>[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]</c> method (named in it, or in a
    /// method it calls), or says on its line why it may outlive a Play: <c>// survives Play: …</c>.
    /// </summary>
    public class StaticStateTests
    {
        /// <summary>
        /// Classes that held statics with no reset when this test came (2026-12-09). The list only shrinks: a class put right
        /// leaves it (the test says so), a new one never joins it.
        /// </summary>
        static readonly HashSet<string> Frozen = new()
        {
            "Audio/AudioDirector.cs", "Audio/VoiceCapture.cs",
            "Config/GameConfig.cs", "Config/StyleConfig.cs",
            "Enemies/CeilingVacuum.cs", "Enemies/Detector.cs", "Enemies/Perception.cs", "Enemies/ProceduralLegs.cs",
            "Enemies/Robot/RobotDoorways.cs", "Enemies/Robot/RobotLootErrands.cs", "Enemies/Robot/RobotRoles.cs",
            "Enemies/RobotController.cs",
            "Game/Boot.cs", "Game/DevFlags.cs", "Game/DevWindow.cs", "Game/GameContent.cs", "Game/GameManager.cs",
            "Game/PerfProfile.cs", "Game/RaccoonPack.cs", "Game/Session.cs", "Game/StorageBot.cs", "Game/UiFocus.cs",
            "Game/Upscalers.cs", "Game/VoiceHub.cs", "Game/WorldState.cs",
            "Items/SafeBox.cs", "Items/Storage.cs", "Items/WorldItem.cs",
            "Level/Build/CityBuilder.cs", "Level/ShadowCacheFeature.cs",
            "Net/GameNetwork.cs", "Net/SteamLobby.cs", "Net/SteamManager.cs",
            "Player/Controls.cs", "Player/GameSettings.cs", "Player/LookTarget.cs", "Player/PlayerController.cs",
            "UI/CheatPanel.cs", "UI/ControlsPanel.cs", "UI/GameHUD.cs", "UI/GameMenu.cs", "UI/Hud/HudCallouts.cs",
            "UI/Inventory/InventoryBenchView.cs", "UI/InventoryUI.cs", "UI/SafeCrackView.cs", "UI/StartScreen.cs",
            "UI/StashBoard.cs", "UI/StudioSplash.cs",
            "Vehicles/Car.cs", "Vehicles/CarRadio.cs",
        };

        const string Root = "Assets/_Game/Scripts/";
        const string Survives = "// survives Play:";

        static readonly Regex Field = new(
            @"^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|internal|private|protected|new)\s+)*static\s+(?!readonly\b|class\b|extern\b|void\b|implicit\b|explicit\b|async\b)(?:event\s+)?(?<type>[\w<>\[\],.?() ]+?)\s+(?<decl>[A-Za-z_]\w*(?:\s*=[^;]*)?(?:\s*,\s*[A-Za-z_]\w*(?:\s*=[^;,]*)?)*)\s*;");
        static readonly Regex AutoProperty = new(
            @"^\s*(?:(?:public|internal|private|protected|new)\s+)*static\s+(?<type>[\w<>\[\],.?() ]+?)\s+(?<name>[A-Za-z_]\w*)\s*\{\s*(?:(?:public|internal|private|protected)\s+)?get;\s*(?:(?:public|internal|private|protected)\s+)?set;\s*\}");
        static readonly Regex ReadonlyCollection = new(
            @"^\s*(?:(?:public|internal|private|protected)\s+)*static\s+readonly\s+(?:List|Dictionary|HashSet|Queue|Stack|SortedList|SortedDictionary)<.*?>\s+(?<name>[A-Za-z_]\w*)\s*=");
        static readonly Regex ResetAttribute = new(@"RuntimeInitializeLoadType\.SubsystemRegistration\s*\)\s*\]");
        static readonly Regex Identifier = new(@"\b[A-Za-z_]\w*\b");

        [Test]
        public void EveryMutableStaticIsPutBackOnEnteringPlay()
        {
            var unreset = new List<string>();
            var cleaned = new List<string>();
            foreach (var path in Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories))
            {
                string rel = path.Replace('\\', '/').Substring(Root.Length);
                if (rel.StartsWith("Core/") || rel.StartsWith("Dev/")) continue; // (pure rules hold no scene state; the autopilot runs in builds)
                var missing = Unreset(File.ReadAllText(path));
                if (missing.Count > 0 && !Frozen.Contains(rel)) unreset.Add($"{rel}: {string.Join(", ", missing)}");
                if (missing.Count == 0 && Frozen.Contains(rel)) cleaned.Add(rel);
            }
            Assert.IsEmpty(unreset, "statics a Play leaves behind (Play does not reload the code): put them back in a " +
                                    "[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] method, or say why not: " + Survives +
                                    "\n" + string.Join("\n", unreset));
            Assert.IsEmpty(cleaned, "these reset every static now: drop them from StaticStateTests.Frozen\n" + string.Join("\n", cleaned));
        }

        [Test]
        public void TheScanSeesFieldsPropertiesEventsAndLists()
        {
            const string code = @"
    public static class Sample
    {
        static int s_A, s_B = 2;
        public static bool Flag = true;
        public static int Count { get; private set; }
        public static event System.Action Changed;
        static readonly List<int> s_Live = new();
        static readonly HashSet<string> Names = new()
        {
            ""a"", ""b"",
        };
        static readonly int Id = 3;
        const int Max = 4;
        static string s_Kept; // survives Play: a cache of an asset's name
        static int Twice(int x) => x * 2;
        public static int Shown => s_A;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            s_A = 0;
            Clear();
        }

        static void Clear() { s_Live.Clear(); Count = 0; }
    }";
            CollectionAssert.AreEquivalent(new[] { "s_B", "Flag", "Changed" }, Unreset(code));
        }

        /// <summary>The mutable statics of a file its reset (and what the reset calls) never names.</summary>
        static List<string> Unreset(string code)
        {
            var lines = code.Replace("\r\n", "\n").Split('\n');
            var statics = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                if (raw.Contains(Survives)) continue;
                string line = StripComment(raw);
                if (!line.Contains("static")) continue;
                var p = AutoProperty.Match(line);
                if (p.Success) { statics.Add(p.Groups["name"].Value); continue; }
                var c = ReadonlyCollection.Match(line);
                if (c.Success)
                {
                    // a table filled where it is declared (`= new() { "a", "b" }`) is a constant, not state
                    bool tableBelow = i + 1 < lines.Length && StripComment(lines[i + 1]).Trim().StartsWith("{");
                    if (!tableBelow && !line.Substring(c.Index + c.Length).Contains("{")) statics.Add(c.Groups["name"].Value);
                    continue;
                }
                var f = Field.Match(line);
                if (!f.Success || line.Contains("=>") || f.Groups["type"].Value.Contains("(")) continue;
                foreach (var part in SplitTop(f.Groups["decl"].Value))
                {
                    var name = part.Split('=')[0].Trim();
                    if (name.Length > 0) statics.Add(name);
                }
            }
            if (statics.Count == 0) return statics;
            var named = ResetNames(lines);
            return statics.Where(s => !named.Contains(s)).Distinct().ToList();
        }

        /// <summary>Every identifier in the file's reset methods' bodies and in the bodies of the file's methods they call.</summary>
        static HashSet<string> ResetNames(string[] lines)
        {
            var names = new HashSet<string>();
            var bodies = new List<string>();
            for (int i = 0; i < lines.Length; i++)
                if (ResetAttribute.IsMatch(lines[i]))
                    bodies.Add(BodyAfter(lines, i + 1, out _));
            var called = new HashSet<string>();
            foreach (var b in bodies)
                foreach (Match m in Identifier.Matches(b)) { names.Add(m.Value); called.Add(m.Value); }
            // one call deep: a reset that calls Forget(...) or Clear() puts back what those name
            for (int i = 0; i < lines.Length; i++)
            {
                var decl = Regex.Match(StripComment(lines[i]), @"^\s*(?:(?:public|internal|private|protected)\s+)*static\s+[\w<>\[\],.? ]+\s+(?<name>[A-Za-z_]\w*)\s*\(");
                if (!decl.Success || !called.Contains(decl.Groups["name"].Value)) continue;
                foreach (Match m in Identifier.Matches(BodyAfter(lines, i, out _))) names.Add(m.Value);
            }
            return names;
        }

        /// <summary>The text from line <paramref name="start"/> to the end of the first braced block (or expression body) there.</summary>
        static string BodyAfter(string[] lines, int start, out int end)
        {
            var sb = new System.Text.StringBuilder();
            int depth = 0;
            bool opened = false;
            for (end = start; end < lines.Length; end++)
            {
                string line = StripComment(lines[end]);
                sb.Append(line).Append('\n');
                foreach (char ch in line)
                {
                    if (ch == '{') { depth++; opened = true; }
                    else if (ch == '}') depth--;
                }
                if (opened && depth <= 0) break;
                if (!opened && line.TrimEnd().EndsWith(";")) break; // an expression body: static void Reset() => s_X = 0;
            }
            return sb.ToString();
        }

        static string StripComment(string line)
        {
            int i = line.IndexOf("//", System.StringComparison.Ordinal);
            return i < 0 ? line : line.Substring(0, i);
        }

        /// <summary>Splits a declaration list at its top-level commas (not those inside generics or calls).</summary>
        static IEnumerable<string> SplitTop(string decl)
        {
            int depth = 0, from = 0;
            for (int i = 0; i < decl.Length; i++)
            {
                char ch = decl[i];
                if (ch is '(' or '<' or '[' or '{') depth++;
                else if (ch is ')' or '>' or ']' or '}') depth--;
                else if (ch == ',' && depth == 0) { yield return decl.Substring(from, i - from); from = i + 1; }
            }
            yield return decl.Substring(from);
        }
    }
}
