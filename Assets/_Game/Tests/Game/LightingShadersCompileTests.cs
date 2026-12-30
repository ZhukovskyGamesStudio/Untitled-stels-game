using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>
    /// The shaders that carry the game's lamp lighting compile, in the variants the game draws with (the forward pass
    /// with the lamps listed by screen cluster, and without): run by name before a player build, which finds a slip in
    /// a lighting include only after an hour. Explicit — each variant is compiled in full, which takes a while; needs a
    /// graphics device (<c>-testFilter Stealth.Tests.LightingShadersCompileTests</c>, without <c>-nographics</c>).
    /// </summary>
    public class LightingShadersCompileTests
    {
        static readonly string[] Shaders = { "Stealth/Surface", "Stealth/Lit", "Stealth/Skin", "Stealth/Hair", "Stealth/Cloud", "Stealth/Glass", "Stealth/Goo", "Stealth/SignInk" };

        [Test, Explicit]
        public void TheLightingShadersCompile([ValueSource(nameof(Shaders))] string name, [Values(true, false)] bool clustered)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
            var shader = Shader.Find(name);
            Assert.IsNotNull(shader, $"{name} is not in the project");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                material.EnableKeyword("_ADDITIONAL_LIGHTS");
                material.EnableKeyword("_MAIN_LIGHT_SHADOWS");
                material.EnableKeyword("_ADDITIONAL_LIGHT_SHADOWS");
                if (clustered) material.EnableKeyword("_CLUSTER_LIGHT_LOOP");
                int pass = -1;
                for (int i = 0; i < shader.passCount && pass < 0; i++)
                    if (shader.FindPassTagValue(i, new ShaderTagId("LightMode")).name == "UniversalForward") pass = i;
                Assert.GreaterOrEqual(pass, 0, $"{name} has no forward pass");
                ShaderUtil.ClearShaderMessages(shader);
                ShaderUtil.CompilePass(material, pass, true);
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    if (message.severity == ShaderCompilerMessageSeverity.Error)
                        Assert.Fail($"{name} ({(clustered ? "clustered" : "per object")}): {message.message} at {message.file}({message.line})");
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), $"{name} has an error");
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }
    }
}
