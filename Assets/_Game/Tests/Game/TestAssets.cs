using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The project's assets a test builds with: one place for their paths, so no test spells them itself.</summary>
    public static class TestAssets
    {
        /// <summary>The level pieces every house is built from (what <c>ActiveLevel.Load</c> takes).</summary>
        public static LevelArt LevelArt => AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");

        /// <summary>The player's prefab, not instantiated.</summary>
        public static GameObject Player => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab");
    }
}
