using Stealth.Configs;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The test rooms (<see cref="Stealth.Level.HouseKind.TestRooms"/>, started from the cheat panel F4): a kind of house
    /// with its own level settings (Data/Config/RoomsTest/Level.asset) — small quiet houses of one floor, to tune rooms and
    /// generation in. The rest of the tuning is the game's (<see cref="Tuning.LevelOf"/>).
    /// </summary>
    public static class RoomsTestBuilder
    {
        const string RoomsTestScenePath = Root + "/Scenes/RoomsTest.unity"; // the old separate scene (removed)

        const string RoomsTestConfigDir = ConfigBuilder.ConfigDir + "/RoomsTest";

        internal static void BuildRoomsTest()
        {
            var level = BuildRoomsTestLevel();
            var main = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigBuilder.GameConfigPath);
            if (main != null && main.TestRoomsLevel != level) { main.TestRoomsLevel = level; EditorUtility.SetDirty(main); }
            // the test rooms were a game of their own once (a root with its own run rules, sound and styles): no more
            foreach (var old in new[] { RoomsTestConfigDir + "/GameConfig.asset", RoomsTestConfigDir + "/Run.asset", RoomsTestConfigDir + "/Audio.asset",
                         StylesBuilder.StylesDir + "/StylesTestRooms.asset", RoomsTestScenePath })
                if (AssetDatabase.LoadMainAssetAtPath(old) != null) AssetDatabase.DeleteAsset(old);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Data/Config/RoomsTest/Level.asset, made once from the game's (then tuned by hand, never overwritten): one floor, a
        /// plain bar, no annex, rooms a bit bigger, a corridor between them, no guards.
        /// </summary>
        static LevelConfig BuildRoomsTestLevel()
        {
            var main = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigBuilder.GameConfigPath);
            var levelPath = RoomsTestConfigDir + "/Level.asset";
            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>(levelPath);
            if (level == null)
            {
                EnsureFolder(RoomsTestConfigDir);
                var source = main != null && main.Level != null ? AssetDatabase.GetAssetPath(main.Level) : null;
                if (source != null) AssetDatabase.CopyAsset(source, levelPath);
                level = AssetDatabase.LoadAssetAtPath<LevelConfig>(levelPath) ?? ConfigBuilder.TuningAsset<LevelConfig>(levelPath);
                var b = level.Building;
                b.Sizes = Stealth.Level.HouseSize.Every(320f, 1); // 3–4 rooms of 30..200 m² and maybe a corridor
                b.MassWeights = new[] { 1, 0, 0, 0, 0, 0 };
                b.AnnexChance = 0f;
                b.AtriumChance = 0f;
                b.CorridorChance = 0f;         // no spines lined with rooms (too many rooms for the test)…
                // …but a corridor across the house joining the rooms on its two sides (below)
                b.RotundaChance = 0f;
                b.RoomSizeScale = 1.4f;
                b.RoomCountMin = 3;
                b.RoomCountMax = 4;
                b.WindowsMin = 0;              // a window or two at most
                b.WindowsMax = 2;
                b.RoomAreaMin = 30f;           // every room 30..200 m²
                b.RoomAreaMax = 200f;
                b.CrossCorridorChance = 1f;    // a corridor between the rooms…
                b.MinCorridors = 1;            // …always
                b.DarkRoomsDim = true;         // every room lit: normal, dim (instead of dark) or flickering lamps
                b.DarkChance = 0.25f; b.DarkChancePerHouse = 0f;
                b.FlickerChance = 0.25f;
                var f = level.Features;
                f.KeyDoors = 0; f.Gadgets = false; f.ObjectivesFromHouse = 999; // only the loot table's items lie around
                level.Loot.Table = new[]
                {
                    new Stealth.Items.ItemCatalog.LootWeight { Item = "shovel", Weight = 5 },
                    new Stealth.Items.ItemCatalog.LootWeight { Item = "flashlight", Weight = 2 },
                    new Stealth.Items.ItemCatalog.LootWeight { Item = "battery", Weight = 3 },
                };
                var s = level.Security;
                s.Enemies = false;             // a quiet house: no guards at all
                s.Robots = 1; s.GreenPer1000 = s.GreenPer1000PerHouse = s.YellowPer1000 = s.YellowPer1000PerHouse = s.RedPer1000 = s.RedPer1000PerHouse = 0f;
                s.Devices = 1; s.DevicesPer1000 = s.DevicesPer1000PerHouse = 0f;
                s.Cameras = 1; s.CamerasPer1000 = s.CamerasPer1000PerHouse = 0f;
                s.Lasers = 1; s.LasersPer1000 = s.LasersPer1000PerHouse = 0f;
                EditorUtility.SetDirty(level);
            }

            AssetDatabase.SaveAssets();
            return level;
        }
    }
}
