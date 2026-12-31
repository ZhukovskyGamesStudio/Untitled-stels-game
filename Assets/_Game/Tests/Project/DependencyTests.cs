using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// Dependencies a method's signature does not show — a search of the whole scene, a global — are kept to the few places
    /// that need them, so what a class depends on can be read from its fields and parameters.
    /// </summary>
    public class DependencyTests
    {
        const string Root = "Assets/_Game/Scripts/";
        static readonly Regex Comment = new(@"//[^\n]*");

        /// <summary>The game's code (the autopilot aside), path relative to Scripts/ → text without comments.</summary>
        internal static Dictionary<string, string> Code() => Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/').Substring(Root.Length))
            .Where(rel => !rel.StartsWith("Dev/"))
            .ToDictionary(rel => rel, rel => Comment.Replace(File.ReadAllText(Root + rel), ""));

        static readonly Regex SceneSearch = new(
            @"\b(?:FindObjects?(?:Of|By)Type|FindAnyObjectByType|FindFirstObjectByType|GameObject\.Find\w*|Camera\.main)\b");

        static readonly Regex Strings = new("@?\"(?:[^\"\\\\\\n]|\\\\.)*\"|'(?:[^'\\\\\\n]|\\\\.)'");
        static readonly Regex QueryHead = new(
            @"^[ \t]*(?:(?:public|internal|private|protected|static|override|virtual|sealed|new)[ \t]+)*[\w<>\[\],.?]+[ \t]+(?<name>(?:Is|Has|Can|Get|Find|Count|Should|Was|Will|Contains)[A-Z]\w*)[ \t]*(?:<[^>\n]*>)?\([^)\n]*\)[ \t]*\r?\n?[ \t]*\{",
            RegexOptions.Multiline);
        static readonly Regex FieldWrite = new(
            @"(?<![\w.])(?:this\.)?(?<f>[ms]_[A-Za-z]\w*)\s*(?:\[[^\]]*\])?\s*(?:=(?!=)|\+=|-=|\*=|/=|\|=|&=|\+\+|--)|(?<![\w.])(?:this\.)?(?<f>[ms]_[A-Za-z]\w*)\.(?:Add|Clear|Remove|RemoveAt|Insert|Enqueue|Dequeue|Push|Pop)\(|\+\+\s*(?:this\.)?(?<f>[ms]_\w+)");

        /// <summary>
        /// A method named as a question (Is…, Has…, Can…, Get…, Find…, Count…) changes nothing: its name is a promise a
        /// reader (and an agent) builds on. One that sets fields says what it does — Bind…, Show…, Poll…, Try… (an attempt
        /// may change state). A lazy cache (<c>m_X ??= …</c>) is allowed.
        /// </summary>
        [Test]
        public void QueryNamedMethodsChangeNoFields()
        {
            var bad = new List<string>();
            foreach (var (rel, raw) in Code())
            {
                string text = Strings.Replace(raw, m => new string(' ', m.Length));
                foreach (Match head in QueryHead.Matches(text))
                {
                    int depth = 0, end = head.Index + head.Length - 1;
                    for (; end < text.Length; end++)
                        if (text[end] == '{') depth++;
                        else if (text[end] == '}' && --depth == 0) break;
                    string body = text.Substring(head.Index + head.Length, System.Math.Max(0, end - head.Index - head.Length));
                    var fields = FieldWrite.Matches(body).Cast<Match>()
                        .Where(w => !body.Substring(w.Index, System.Math.Min(w.Length + 3, body.Length - w.Index)).Contains("??="))
                        .Select(w => w.Groups["f"].Value).Distinct().ToList();
                    if (fields.Count > 0) bad.Add($"{rel}: {head.Groups["name"].Value} sets {string.Join(", ", fields)}");
                }
            }
            CollectionAssert.IsEmpty(bad, "a method named as a question sets fields — rename it for what it does (Bind…, Show…, Poll…, Try…) "
                + "or split the change out:\n" + string.Join("\n", bad));
        }

        static readonly Regex WholeManager = new(@"\bGameManager\.Instance\b|\bGameManager\s+\w+\s*[,)=;]|\bout\s+GameManager\b|<GameManager>");

        /// <summary>
        /// The scene and the screens take from the run only what they name: <c>Run.Stats</c>, <c>Run.Sewer</c>,
        /// <c>Run.View.Phase</c>… (Game/Run.cs) — never the whole GameManager, by its instance or as a parameter. The manager
        /// itself and its parts (Game/Manager), its network twin and offline links, the loader and the autopilot are the
        /// places that hold it. Its static rules (<c>GameManager.CampRules</c>) are fine anywhere.
        /// </summary>
        [Test]
        public void GameManagerIsReachedOnlyThroughRun()
        {
            string[] holders = { "Game/GameManager.cs", "Game/Manager/", "Game/Run.cs", "Game/OfflineLinks.cs", "Game/Boot.cs", "Net/" };
            var found = Code().Where(f => !holders.Any(h => f.Key.StartsWith(h)))
                .SelectMany(f => WholeManager.Matches(f.Value).Cast<Match>().Select(m => $"{f.Key}: {m.Value.Trim()}")).ToList();
            CollectionAssert.IsEmpty(found, "the whole GameManager outside its holders — take the subject from Run (Run.Stats, Run.Items, "
                + "Run.View…), or add the narrow member to the interface it belongs to in Game/Run.cs:\n" + string.Join("\n", found));
        }

        static readonly Regex RunUse = new(@"(?<![\w.])(?:Stealth\.)?(?:Game\.)?Run\.[A-Z]\w*");
        static readonly Regex RunDeclaration = new(@"^\s*static\s+[\w.<>?]+\s+\w+\s*=>\s*(?:Stealth\.)?(?:Game\.)?Run\.\w+;\s*$");

        /// <summary>
        /// What a class takes from the run is listed at its head, one line each — <c>static GameSewer Sewer =&gt; Run.Sewer;</c>,
        /// <c>static bool InRun =&gt; Run.Active;</c> — and its methods use those names, never <c>Run.</c> itself: the class's
        /// dependencies on the run read from one block, like a constructor's parameters. (Read on every use, not kept in a
        /// field: the manager is a network object that comes and goes with the session, the screens outlive it.)
        /// </summary>
        [Test]
        public void RunIsTakenOnlyInDependencyDeclarations()
        {
            string[] holders = { "Game/GameManager.cs", "Game/Manager/", "Game/Run.cs", "Game/OfflineLinks.cs", "Game/Boot.cs", "Net/" };
            var found = Code().Where(f => !holders.Any(h => f.Key.StartsWith(h)))
                .SelectMany(f => f.Value.Split('\n').Select((line, i) => (line, i))
                    .Where(x => RunUse.IsMatch(x.line) && !RunDeclaration.IsMatch(x.line.TrimEnd('\r')))
                    .Select(x => $"{f.Key}:{x.i + 1}: {x.line.Trim()}")).ToList();
            CollectionAssert.IsEmpty(found, "Run used inside a method — declare it at the head of the class "
                + "(static GameSewer Sewer => Run.Sewer;) and use the name:\n" + string.Join("\n", found));
        }

        static readonly Regex SingletonDeclared = new(@"public\s+static\s+(?<type>\w+)\s+(?<prop>Instance|Active|Current|Local)\s*\{\s*get;\s*private\s+set;");
        static readonly Regex HeadDeclaration = new(@"^\s*static\s+[\w.<>?]+\s+\w+\s*=>\s*[\w.]+;\s*$");

        /// <summary>
        /// The scene's one-of-a-kind objects (a class's own <c>public static X Instance/Active/Current/Local { get; private set; }</c>:
        /// the local player, the car, the sewer, the HUD…) are dependencies like the run: a class that uses one lists it at
        /// its head (<c>static Car TheCar =&gt; Car.Active;</c>) and uses the name, so everything a class takes from outside
        /// reads from one block. The singleton's own file, the network layer and GameManager's own instance (Run) aside.
        /// </summary>
        [Test]
        public void SingletonsAreTakenOnlyInDependencyDeclarations()
        {
            var code = Code();
            var singletons = code.SelectMany(f => SingletonDeclared.Matches(f.Value).Cast<Match>()
                    .Where(m => m.Groups["type"].Value != "GameManager" && f.Value.Contains("class " + m.Groups["type"].Value))
                    .Select(m => (file: f.Key, use: new Regex(@"(?<![\w])" + m.Groups["type"].Value + @"\." + m.Groups["prop"].Value + @"\b"))))
                .ToList();
            Assert.That(singletons.Count, Is.GreaterThan(10), "the scan finds the singletons");
            var found = code.Where(f => !f.Key.StartsWith("Net/"))
                .SelectMany(f => f.Value.Split('\n').Select((line, i) => (line, i))
                    .Where(x => singletons.Any(s => s.file != f.Key && s.use.IsMatch(x.line)) && !HeadDeclaration.IsMatch(x.line.TrimEnd('\r')))
                    .Select(x => $"{f.Key}:{x.i + 1}: {x.line.Trim()}")).ToList();
            CollectionAssert.IsEmpty(found, "a singleton used inside a method — declare it at the head of the class "
                + "(static Car TheCar => Car.Active;) and use the name:\n" + string.Join("\n", found));
        }

        static readonly Regex StaticEvent = new(@"\bstatic\s+event\b");
        static readonly Regex OneArgumentListen = new(@"(?<signal>[\w.]+)\.Listen\(\s*(?<handler>[^,()]+?)\s*\)\s*;");

        /// <summary>
        /// A static notice is a <see cref="Signal"/>, never a static event: its listeners go when a new Play begins (the code
        /// is not reloaded — a static event kept the last Play's handlers) and each one either lets go itself
        /// (<c>Listen(h)</c> with <c>Unlisten(h)</c> in the same file, a component's OnEnable / OnDisable) or names the scope it
        /// lives in (<c>Listen(h, Scope.House)</c>). So how long a listener stays reads from where it listens.
        /// </summary>
        [Test]
        public void EverySignalListenerLetsGoOrNamesItsScope()
        {
            var code = Code();
            var events = code.Where(f => StaticEvent.IsMatch(f.Value)).Select(f => f.Key + ": a static event — make it a Signal");
            var held = code.SelectMany(f => OneArgumentListen.Matches(f.Value).Cast<Match>()
                .Where(m => !f.Value.Contains(m.Groups["signal"].Value + ".Unlisten(" + m.Groups["handler"].Value + ")"))
                .Select(m => $"{f.Key}: {m.Value} — never Unlisten-ed: let it go, or Listen(handler, Scope.…)"));
            var found = events.Concat(held).ToList();
            CollectionAssert.IsEmpty(found, string.Join("\n", found));
        }

        static readonly Regex ScopeBegin = new(@"\bScopes\.Begin\s*\(");

        /// <summary>
        /// Each scope begins in one known place (Core/Game/Scopes.cs says which): App in Boot, Session in GameManager.Bind/Unbind,
        /// Run in GameStarts.StartRunServer and a client's ApplyReplicated, House in ActiveLevel. Anyone else beginning one
        /// would wipe state that is not theirs.
        /// </summary>
        [Test]
        public void ScopesBeginOnlyAtTheirBoundaries()
        {
            string[] boundaries = { "Game/Boot.cs", "Game/GameManager.cs", "Game/Manager/GameStarts.cs", "Level/ActiveLevel.cs" };
            var found = Code().Where(f => !boundaries.Contains(f.Key) && ScopeBegin.IsMatch(f.Value)).Select(f => f.Key).ToList();
            CollectionAssert.IsEmpty(found, "a scope begun outside its boundary — let the state be a Scoped<T> of the scope it lives in:\n"
                + string.Join("\n", found));
        }

        static readonly Regex HouseWatch = new(@"ActiveLevel\.(?:Root|Layout)\s*[!=]=\s*[ms]_\w+|\b[ms]_\w+\s*[!=]=\s*ActiveLevel\.(?:Root|Layout)\b");

        /// <summary>
        /// State that belongs to one house is a <c>Scoped&lt;T&gt;(Scope.House, …)</c>, not a field that remembers which house it
        /// was made for and clears itself when <c>ActiveLevel.Root</c> differs — the scope says how long it lives and nobody
        /// has to remember the check.
        /// </summary>
        [Test]
        public void HouseStateIsScopedNotWatchedByHand()
        {
            var found = Code().SelectMany(f => HouseWatch.Matches(f.Value).Cast<Match>().Select(m => $"{f.Key}: {m.Value}")).ToList();
            CollectionAssert.IsEmpty(found, "a field compared with the house to notice a new one — make the state a Scoped<T>(Scope.House, …):\n"
                + string.Join("\n", found));
        }

        static readonly Regex PlayerPrefsUse = new(@"\bPlayerPrefs\s*\.");
        static readonly Regex DiskWrite = new(@"\bpersistentDataPath\b|\bFile\s*\.\s*(?:Write\w*|Append\w*|Move|Copy|Delete|Create\w*|Replace)\s*\(");

        /// <summary>
        /// What outlives the game goes through the saved layer: this computer's choices through <c>Prefs</c> (the only door to
        /// PlayerPrefs), the camp through <c>MetaSave</c> and the runs through <c>RunSaves</c> (both on <c>SaveFile</c>, the only one that
        /// writes the disk). So everything saved reads from the callers of those three.
        /// </summary>
        [Test]
        public void SavedStateGoesThroughTheSavedLayer()
        {
            var prefs = Code().Where(f => f.Key != "Core/Game/Prefs.cs" && PlayerPrefsUse.IsMatch(f.Value)).Select(f => f.Key + ": PlayerPrefs");
            var disk = Code().Where(f => f.Key != "Game/SaveFile.cs" && DiskWrite.IsMatch(f.Value)).Select(f => f.Key + ": " + DiskWrite.Match(f.Value).Value);
            var found = prefs.Concat(disk).ToList();
            CollectionAssert.IsEmpty(found, "saved outside the saved layer — use Prefs (this computer's choices), MetaSave (the camp) or RunSaves (the runs), which go through SaveFile:\n"
                + string.Join("\n", found));
        }

        static readonly Regex OpenCollection = new(
            @"public\s+static\s+(?:readonly\s+)?(?:List|HashSet|Dictionary|Queue|Stack|SortedList|SortedDictionary)<[^;=(]*>\s+(?<name>\w+)\s*(?:=(?!>)(?<init>[^;]*);|;)");

        /// <summary>
        /// A live set others read (the players, the robots, the things lying about) is a <c>Registry&lt;T&gt;</c>: read only
        /// outside the class that keeps it, which alone adds and removes — so who changes the set reads from one file. Find
        /// one thing by its index with the keeper's named lookup (<c>AutoDoor.ByIndex</c>, <c>Interactable.Find</c>,
        /// <c>WorldItem.FirstOf</c>), not a <c>FirstOrDefault</c> of your own. A table filled where it is declared
        /// (<c>= new() { … }</c>) is a constant and allowed.
        /// </summary>
        [Test]
        public void SharedCollectionsAreChangedOnlyByTheirKeeper()
        {
            var open = Code().SelectMany(f => OpenCollection.Matches(f.Value).Cast<Match>()
                    .Where(m => !m.Groups["init"].Value.Contains("{"))
                    .Select(m => $"{f.Key}: {m.Groups["name"].Value}")).ToList();
            CollectionAssert.IsEmpty(open, "a public static collection anyone can change — keep the list private (s_All) and show it as "
                + "public static readonly Registry<T> All = new(s_All):\n" + string.Join("\n", open));
        }

        [Test]
        public void SceneIsSearchedOnlyBySceneQuery()
        {
            var found = Code().Where(f => f.Key != "Level/SceneQuery.cs")
                .SelectMany(f => SceneSearch.Matches(f.Value).Cast<Match>().Select(m => $"{f.Key}: {m.Value}")).ToList();
            CollectionAssert.IsEmpty(found, "a search of the whole scene outside SceneQuery — take a reference (builder, field, registry), "
                + "or add a named query to SceneQuery that says why it must see everything:\n" + string.Join("\n", found));
        }
    }
}
