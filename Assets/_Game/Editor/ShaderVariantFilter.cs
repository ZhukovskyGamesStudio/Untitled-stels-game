using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Stealth.Game;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The build's last word on which shader variants are compiled (after URP's own stripping): what
    /// <see cref="ShaderVariantRules"/> says no frame can ask for is dropped — the fog curves the game never sets from
    /// every shader of the build, and from the game's own shaders the variants without fog. What it saw
    /// and kept goes to <c>Logs/shader_variants.txt</c> — a count for every pass, and for the game's own shaders each
    /// variant's keywords. <c>KEEPVARIANTS=1</c> drops nothing (the list is still written); the builds' stamps carry
    /// <see cref="Stamp"/>, so changed rules — or that switch — make the content's shaders again.
    /// </summary>
    public class ShaderVariantFilter : IPreprocessShaders
    {
        public const string ListPath = "Logs/shader_variants.txt";
        /// <summary>One list a run of the editor (a batch build is one run; in an open editor a second build adds to the first's).</summary>
        static bool s_Started;

        static bool KeepAll => !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("KEEPVARIANTS"));

        /// <summary>What a build's shaders were filtered by: a build made under another one makes them again (DevCycle.ContentStamp, ContentBuild.BuildStamp).</summary>
        public static string Stamp => ShaderVariantRules.Version + (KeepAll ? " all kept" : "");

        /// <summary>After URP's (0): it has already dropped what the pipeline's settings rule out.</summary>
        public int callbackOrder => 1000;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (shader == null || data == null || data.Count == 0) return;
            bool keepAll = KeepAll;
            var fogLinear = shader.keywordSpace.FindKeyword(ShaderVariantRules.FogLinear);
            var fogExp = shader.keywordSpace.FindKeyword(ShaderVariantRules.FogExp);
            var fogExp2 = shader.keywordSpace.FindKeyword(ShaderVariantRules.FogExp2);
            // the game's own shaders: listed one by one, and the only ones the rule asks about a twin with fog
            bool own = ShaderVariantRules.IsOwn(shader.name);
            var list = new StringBuilder();
            int seen = data.Count, kept = 0;
            // each variant's keywords, and the ones this pass has with the game's fog on (named by everything else they hold)
            var names = own ? new string[seen] : null;
            var withFog = new HashSet<string>();
            for (int i = 0; own && i < seen; i++)
            {
                names[i] = string.Join(" ", data[i].shaderKeywordSet.GetShaderKeywords().Select(k => k.name).OrderBy(n => n, System.StringComparer.Ordinal));
                if (fogExp2.isValid && data[i].shaderKeywordSet.IsEnabled(fogExp2)) withFog.Add(WithoutFog(data[i], names[i]));
            }
            for (int i = 0; i < seen; i++)
            {
                var set = data[i].shaderKeywordSet;
                bool exp2 = fogExp2.isValid && set.IsEnabled(fogExp2);
                bool built = keepAll || ShaderVariantRules.Built(shader.name, fogLinear.isValid && set.IsEnabled(fogLinear), fogExp.isValid && set.IsEnabled(fogExp),
                    exp2, own && !exp2 && withFog.Contains(WithoutFog(data[i], names[i])));
                if (own)
                    list.Append(built ? "kept\t" : "cut\t").Append(shader.name).Append('\t').Append(snippet.passName).Append('\t').Append(snippet.shaderType).Append('\t')
                        .Append(names[i]).Append('\n');
                if (built) data[kept++] = data[i];
            }
            for (int i = seen - 1; i >= kept; i--) data.RemoveAt(i); // (from the end: nothing is moved)
            list.Append("#\t").Append(shader.name).Append('\t').Append(snippet.passName).Append('\t').Append(snippet.shaderType).Append('\t').Append(seen).Append('\t').Append(kept).Append('\n');
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ListPath));
                if (!s_Started)
                {
                    File.WriteAllText(ListPath, "# kept|cut, shader, pass, stage, keywords; '#' lines: shader, pass, stage, variants seen, kept\n");
                    Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[Variants] the build's shader variants are listed in {0}{1}", ListPath, keepAll ? " (KEEPVARIANTS: nothing dropped)" : "");
                }
                File.AppendAllText(ListPath, list.ToString());
            }
            // (the list is a report: a locked or read-only file must not fail the build)
            catch (IOException) { }
            catch (System.UnauthorizedAccessException) { }
            s_Started = true;
        }

        static readonly string[] FogKeywords = { ShaderVariantRules.FogLinear, ShaderVariantRules.FogExp, ShaderVariantRules.FogExp2 };

        /// <summary>What a variant is apart from its fog: its other keywords, and what it is compiled for.</summary>
        static string WithoutFog(ShaderCompilerData variant, string names)
            => $"{variant.shaderCompilerPlatform}|{variant.graphicsTier}|{string.Join(" ", names.Split(' ').Where(n => System.Array.IndexOf(FogKeywords, n) < 0))}";
    }
}
