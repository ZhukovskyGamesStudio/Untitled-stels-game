using NUnit.Framework;
using Stealth.Game;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The shaders made ready behind the boot screen (<see cref="WarmShaders"/>): the list still fits the shaders.</summary>
    public class WarmShadersTests
    {
        [Test]
        public void EveryListedVariantIsOfAShaderTheGameHolds()
        {
            var root = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameRoot>("Assets/_Game/Data/Content/Game.asset"));
            var list = root.FindProperty("WarmList").objectReferenceValue as TextAsset;
            Assert.NotNull(list, "GameRoot.WarmList (Stealth → Build Missing Assets)");
            var held = root.FindProperty("WarmedShaders");
            var shaders = new Shader[held.arraySize];
            for (int i = 0; i < shaders.Length; i++) shaders[i] = held.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            var all = WarmShaders.Read(list.text, shaders, out int unknown);
            Assert.AreEqual(0, unknown, "lines of a shader or pass that is not there: trace anew (-traceshaders, Tools/warm_shaders.py), then the assets");
            Assert.Greater(all.variantCount, 100, "variants in the collection");
        }
    }
}
