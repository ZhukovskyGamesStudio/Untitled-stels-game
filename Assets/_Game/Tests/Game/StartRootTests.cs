using System.IO;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using UnityEditor;

namespace Stealth.Tests
{
    /// <summary>
    /// What the game opens with stays small (<see cref="StartRoot"/>): it loads within one frame, so a link too many — the
    /// styles, the level art, a robot — brings back the window that does not answer for half a minute on a cold disk.
    /// </summary>
    public class StartRootTests
    {
        static StartRoot Start => GameContent.Root<StartRoot>();

        /// <summary>The source files (fonts, sprites, prefabs) the start may reach, megabytes: 3 now; the whole game's are gigabytes.</summary>
        const float MostMegabytes = 8f;

        [Test]
        public void WhatTheGameOpensWithIsSmall()
        {
            Assert.IsNotNull(Start, "Data/Content/Start.asset (build the assets)");
            // (direct links only: a loadable is not followed — as the player loads them)
            var reached = AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(Start), true)
                .Where(p => p.StartsWith("Assets/") && !p.EndsWith(".cs")).ToArray();
            foreach (var p in reached)
            {
                var type = AssetDatabase.GetMainAssetTypeAtPath(p);
                Assert.IsFalse(type == typeof(StyleConfig) || type == typeof(LevelArt) || type == typeof(GameRoot), $"{p} reaches the whole game: link it as a Loadable");
                Assert.IsFalse(AssetImporter.GetAtPath(p) is ModelImporter, $"{p}: a model in what loads before the menu");
            }
            float mb = reached.Sum(p => new FileInfo(p).Length) / 1048576f;
            Assert.Less(mb, MostMegabytes, "the start reaches too much; the biggest: " +
                string.Join(", ", reached.OrderByDescending(p => new FileInfo(p).Length).Take(5)));
        }

        [Test]
        public void TheRestIsLoadedBehindTheMenu()
        {
            Assert.IsNotNull(Start.Menu, "the menu is there at once");
            Assert.IsNotNull(Start.Config);
            Assert.IsNotNull(GameContent.Now(Start.Audio), "the audio director");
            Assert.AreEqual(GameRoot.AssetPath, AssetDatabase.GetAssetPath(GameContent.Now(Start.Game)), "the whole game");
            Assert.IsNotNull(Start.Config.Styles, "the styles");
            // (every catalogue is a root of the content, and a root loads whole at the first ask for any)
            Assert.IsEmpty(AssetDatabase.FindAssets("t:" + nameof(GameRoot), new[] { GameContent.CatalogueFolder }), "the whole game is not a root of the content");
        }
    }
}
