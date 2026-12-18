using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>
    /// The game's own shaders compile for the player. A broken include (a #define swallowed by a comment, once) only shows
    /// as a line in the build's log: the player is built anyway and draws the house with a shader that does not work.
    /// </summary>
    public class ShaderCompileTests
    {
        const string Folder = "Assets/_Game/Art/Shaders";

        static string[] Shaders() =>
            Directory.GetFiles(Folder, "*.shader", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();

        /// <summary>
        /// The keyword sets a pass is compiled with: none; a room's lamps the plain way; and what the game really draws
        /// with (Forward+: the clustered light loop, shadows, cookies, light layers, SSAO, SSR, the rooms' probes). With
        /// none alone the whole light loop — and our own lighting in it — is preprocessed out and never compiled.
        /// </summary>
        static readonly string[][] KeywordSets =
        {
            new string[0],
            new[] { "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS", "_SHADOWS_SOFT" },
            new[]
            {
                "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", "_MAIN_LIGHT_SHADOWS", "_ADDITIONAL_LIGHT_SHADOWS", "_SHADOWS_SOFT", "_LIGHT_COOKIES",
                "_LIGHT_LAYERS", "_SCREEN_SPACE_OCCLUSION", "_SCREEN_SPACE_REFLECTION", "_REFLECTION_PROBE_BLENDING",
                "_REFLECTION_PROBE_BOX_PROJECTION", "_REFLECTION_PROBE_ATLAS",
            },
            // …and as a matt thing is drawn (no room reflection), with the rendering layers written (our own #ifdef in the fragment)
            new[]
            {
                "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", "_ADDITIONAL_LIGHT_SHADOWS", "_SHADOWS_SOFT", "_LIGHT_LAYERS", "_SCREEN_SPACE_OCCLUSION",
                "_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_ATLAS", "_ENVIRONMENTREFLECTIONS_OFF", "_WRITE_RENDERING_LAYERS",
            },
        };

        /// <summary>Every pass, with each keyword set (those of it the pass declares), for Direct3D on Windows (what the build makes).</summary>
        [TestCaseSource(nameof(Shaders))]
        [Timeout(900000)] // (Stealth/Surface after a change of its own: ~450 s with a cold compiler cache, over the default 180)
        public void EveryPassCompiles(string path)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            Assert.NotNull(shader, path);
            var data = ShaderUtil.GetShaderData(shader);
            var errors = new List<string>();
            int compiled = 0;
            // (every subshader: the tests run with no graphics device and no render pipeline, and the "active" one is then
            // the built-in error shader — one nameless pass that compiles whatever the file says)
            for (int s = 0; s < data.SubshaderCount; s++)
            {
                var sub = data.GetSubshader(s);
                for (int p = 0; p < sub.PassCount; p++)
                {
                    var pass = sub.GetPass(p);
                    foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                    {
                        var done = new HashSet<string>();
                        foreach (var set in KeywordSets)
                        {
                            // (the keywords the shader knows; one its pass does not declare changes nothing there, and the
                            // variant is then one already compiled — by its messages a pass that does not take a keyword
                            // compiles the same)
                            var keywords = set.Where(k => shader.keywordSpace.FindKeyword(k).isValid).ToArray();
                            if (!done.Add(string.Join(" ", keywords))) continue; // (the same variant as a set before)
                            var result = pass.CompileVariant(stage, keywords, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64);
                            compiled++;
                            if (result.Success) continue;
                            string with = keywords.Length > 0 ? " with " + string.Join(" ", keywords) : "";
                            var failures = result.Messages.Where(m => m.severity == ShaderCompilerMessageSeverity.Error)
                                .Select(m => $"{pass.Name} {stage}{with}: {m.message} ({m.file}:{m.line})").ToList();
                            if (failures.Count == 0) failures.Add($"{pass.Name} {stage}{with}: did not compile"); // (a failure with warnings alone)
                            errors.AddRange(failures);
                        }
                    }
                }
            }
            Assert.IsEmpty(errors.Distinct().ToArray(), $"{shader.name} does not compile:\n" + string.Join("\n", errors.Distinct()));
            Assert.Greater(compiled, 0, $"{shader.name}: no pass was compiled");
            Debug.Log($"[ShaderCompile] {shader.name}: {compiled} variants");
        }

        /// <summary>The surface shader knows the light loop's keywords (the sets above are filtered by what a shader knows: a renamed keyword would silently leave the loop uncompiled).</summary>
        [Test]
        public void TheSurfaceShaderKnowsTheLightLoopsKeywords()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "/Surface.shader");
            foreach (string k in new[] { "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", "_ADDITIONAL_LIGHT_SHADOWS", "_REFLECTION_PROBE_BLENDING", "_SCREEN_SPACE_OCCLUSION" })
                Assert.IsTrue(shader.keywordSpace.FindKeyword(k).isValid, $"Stealth/Surface has no keyword {k}");
        }
    }
}
