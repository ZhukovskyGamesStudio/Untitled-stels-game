using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>
    /// A fingerprint of what the generator makes: every public field of each house's <see cref="LevelLayout"/>, walked by
    /// reflection with exact numbers, hashed per house into Logs/layout_fingerprint.txt. Run it before and after a
    /// refactor of the generator: the same lines mean the same houses. Not part of the normal run.
    /// </summary>
    [Explicit("writes Logs/layout_fingerprint.txt"), Category("Report")]
    public class LayoutFingerprint
    {
        [Test]
        public void Write()
        {
            var lines = new List<string>();
            foreach (var l in TestHouses.Corpus(18)) lines.Add($"corpus {l.Seed}:{l.LevelIndex} {Digest(l)}");
            foreach (var (kind, level, l) in TestHouses.Kinds(0, 3)) lines.Add($"{kind} {level} {Digest(l)}");
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/layout_fingerprint.txt", lines);
            Assert.Greater(lines.Count, 20);
        }

        /// <summary>
        /// The architecture laid on built houses (<see cref="ArchitecturePlanner.Plan"/>): with every style's geometry, and with
        /// one that turns everything on (trims, pipes, strips, decay, posters, things), into Logs/decor_fingerprint.txt.
        /// </summary>
        [Test]
        public void WriteDecor()
        {
            var art = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            var looks = new List<(string name, StyleGeometry g)>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:VisualStyle"))
            {
                var style = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualStyle>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                looks.Add((style.name, style.Geometry));
                var all = style.Geometry.Clone();
                all.Baseboard = all.Crown = all.Pipes = true; all.RailHeight = 0.9f; all.WainscotHeight = 1.1f; all.StripSpacing = 2f;
                all.DecayDensity = 0.3f; all.PosterChance = 1f; all.ThingChance = 1f;
                foreach (CeilingKind c in Enum.GetValues(typeof(CeilingKind))) { var k = all.Clone(); k.Ceiling = c; looks.Add(($"{style.name}+all/{c}", k)); }
            }
            var lines = new List<string>();
            try
            {
                foreach (var (seed, level) in new[] { (99991, 4), (7, 1), (42, 2), (1337, 3) })
                {
                    var l = TestHouses.Get(seed, level);
                    ActiveLevel.Load(l, art);
                    foreach (var (name, g) in looks)
                    {
                        var sb = new StringBuilder();
                        Walk(ArchitecturePlanner.Plan(ActiveLevel.Shell, l, g), sb, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
                        using var sha = SHA1.Create();
                        lines.Add($"{seed}:{level} {name} {BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "").Substring(0, 16)}");
                    }
                }
            }
            finally { ActiveLevel.Clear(); }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/decor_fingerprint.txt", lines);
            Assert.Greater(lines.Count, 4);
        }

        /// <summary>
        /// The scene a built house is (<see cref="ActiveLevel.Load"/>): every object's path, place, turn, scale, active state
        /// and components, and the recorded shell, hashed per house into Logs/scene_fingerprint.txt.
        /// </summary>
        [Test]
        public void WriteScene()
        {
            var art = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            var lines = new List<string>();
            try
            {
                foreach (var (seed, level) in new[] { (99991, 4), (7, 1), (42, 2), (1337, 3), (17, 3) })
                {
                    var l = TestHouses.Get(seed, level);
                    ActiveLevel.Load(l, art);
                    var sb = new StringBuilder();
                    void Node(UnityEngine.Transform t, string path)
                    {
                        sb.Append(path).Append('|').Append(t.gameObject.activeSelf ? 1 : 0).Append('|');
                        Walk(t.localPosition, sb, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
                        Walk(t.localRotation, sb, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
                        Walk(t.localScale, sb, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
                        foreach (var c in t.GetComponents<UnityEngine.Component>()) sb.Append(c == null ? "missing" : c.GetType().Name).Append(',');
                        sb.Append('\n');
                        for (int i = 0; i < t.childCount; i++) Node(t.GetChild(i), path + "/" + t.GetChild(i).name);
                    }
                    var root = ActiveLevel.Root.transform;
                    Node(root, root.name);
                    Walk(ActiveLevel.Shell, sb, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
                    using var sha = SHA1.Create();
                    lines.Add($"{seed}:{level} {root.childCount} {BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "").Substring(0, 16)}");
                }
            }
            finally { ActiveLevel.Clear(); }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/scene_fingerprint.txt", lines);
            Assert.Greater(lines.Count, 2);
        }

        static string Digest(LevelLayout l)
        {
            var sb = new StringBuilder();
            Walk(l, sb, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
            using var sha = SHA1.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "").Substring(0, 16);
        }

        static void Walk(object o, StringBuilder sb, HashSet<object> seen, int depth)
        {
            if (o == null) { sb.Append("null;"); return; }
            var t = o.GetType();
            if (depth > 12 || o is Delegate || o is UnityEngine.Object) { sb.Append(t.Name).Append(';'); return; }
            switch (o)
            {
                case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)).Append(';'); return;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)).Append(';'); return;
                case string s: sb.Append('"').Append(s).Append("\";"); return;
                case IFormattable p when t.IsPrimitive || t.IsEnum: sb.Append(p.ToString(null, CultureInfo.InvariantCulture)).Append(';'); return;
            }
            if (t.IsPrimitive || t.IsEnum) { sb.Append(o).Append(';'); return; }
            if (!t.IsValueType && !seen.Add(o)) { sb.Append("^;"); return; }
            if (o is IDictionary dict)
            {
                // (keys in a stable order: by their own fingerprint)
                var entries = new List<(string key, object value)>();
                foreach (DictionaryEntry e in dict)
                {
                    var k = new StringBuilder();
                    Walk(e.Key, k, new HashSet<object>(ReferenceEqualityComparer.Instance), depth + 1);
                    entries.Add((k.ToString(), e.Value));
                }
                sb.Append('{');
                foreach (var (key, value) in entries.OrderBy(e => e.key, StringComparer.Ordinal)) { sb.Append(key).Append('='); Walk(value, sb, seen, depth + 1); }
                sb.Append('}');
                return;
            }
            if (o is IEnumerable list && !(o is string))
            {
                if (o is ISet<int> || t.IsGenericType && t.GetGenericTypeDefinition() == typeof(HashSet<>))
                {
                    var items = new List<string>();
                    foreach (var x in list) { var e = new StringBuilder(); Walk(x, e, new HashSet<object>(ReferenceEqualityComparer.Instance), depth + 1); items.Add(e.ToString()); }
                    sb.Append('(').Append(string.Join(",", items.OrderBy(x => x, StringComparer.Ordinal))).Append(')');
                    return;
                }
                sb.Append('[');
                foreach (var x in list) Walk(x, sb, seen, depth + 1);
                sb.Append(']');
                return;
            }
            sb.Append(t.Name).Append('{');
            // public and internal fields and auto-properties (an init-only or privately set property is data too: its backing field)
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                         .Where(f => f.IsPublic || f.IsAssembly || f.Name.EndsWith(">k__BackingField", StringComparison.Ordinal))
                         .OrderBy(Shown, StringComparer.Ordinal))
            {
                sb.Append(Shown(f)).Append(':');
                Walk(f.GetValue(o), sb, seen, depth + 1);
            }
            sb.Append('}');
        }

        /// <summary>A field's name as the code spells it (an auto-property's, not its backing field's).</summary>
        static string Shown(FieldInfo f) => f.Name.StartsWith("<", StringComparison.Ordinal) ? f.Name.Substring(1, f.Name.IndexOf('>') - 1) : f.Name;

        sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }
    }
}
