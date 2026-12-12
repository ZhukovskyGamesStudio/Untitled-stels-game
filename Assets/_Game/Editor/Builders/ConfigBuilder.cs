using Stealth.Configs;
using Stealth.Enemies;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's config (see <see cref="AssetBuilder"/>): BuildConfigs.
    /// </summary>
    public static class ConfigBuilder
    {
        internal const string ConfigDir = DataDir + "/Config";

        internal const string GameConfigPath = GameConfig.AssetPath; // (once Resources/GameConfig: P27, the game's content root reaches it now)

        /// <summary>
        /// Tuning assets with the defaults from code. Created once and then edited by hand: never overwritten,
        /// not even by "Rebuild All". The root lives in Resources so that every build finds it.
        /// </summary>
        internal static void BuildConfigs()
        {
            var root = TuningAsset<GameConfig>(GameConfigPath);
            bool dirty = false;
            if (root.Player == null) { root.Player = TuningAsset<PlayerConfig>(ConfigDir + "/Player.asset"); dirty = true; }
            if (root.Run == null) { root.Run = TuningAsset<RunConfig>(ConfigDir + "/Run.asset"); dirty = true; }
            if (root.Level == null) { root.Level = TuningAsset<LevelConfig>(ConfigDir + "/Level.asset"); dirty = true; }
            if (root.Items == null) { root.Items = TuningAsset<ItemsConfig>(ConfigDir + "/Items.asset"); dirty = true; }
            if (root.Audio == null) { root.Audio = TuningAsset<AudioConfig>(ConfigDir + "/Audio.asset"); dirty = true; }
            if (root.Perception == null) { root.Perception = TuningAsset<PerceptionConfig>(ConfigDir + "/Perception.asset"); dirty = true; }
            if (root.Meta == null) { root.Meta = TuningAsset<MetaConfig>(ConfigDir + "/Meta.asset"); dirty = true; }
            if (dirty) EditorUtility.SetDirty(root);
            AssetDatabase.SaveAssets();
            Tuning.Use(root); // item colours for the materials come from the config
        }

        /// <summary>Loads a tuning asset or creates it with the defaults from code.</summary>
        internal static T TuningAsset<T>(string path) where T : ScriptableObject => TuningAsset<T>(path, out _);

        internal static T TuningAsset<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (!created) return asset;
            EnsureFolder(Path.GetDirectoryName(path)!.Replace(Path.DirectorySeparatorChar, '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>
        /// Tuning of a robot / device: <c>&lt;PrefabName&gt;Config.asset</c> next to its prefab. A separate file, so that
        /// changing the numbers and changing the prefab never conflict. <paramref name="initial"/> runs only on creation.
        /// </summary>
        internal static T Profile<T>(string prefabName, System.Action<T> initial = null) where T : ScriptableObject
        {
            var folder = prefabName.StartsWith("Robot") ? ActorsBuilder.RobotPrefabs : ActorsBuilder.SensorPrefabs;
            var profile = TuningAsset<T>($"{folder}/{prefabName}Config.asset", out bool created);
            if (!created) return profile;
            initial?.Invoke(profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
