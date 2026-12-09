using System;
using System.Linq;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// The game's assemblies are layers (Docs/AssemblyMap.md): Core ← Game ← UI, Net ← Dev. A lower one never names an
    /// upper one: the HUD and the menus see the game, the game does not see them (it tells them through events and
    /// <c>UiFocus</c>); the autopilot drives everything and nothing drives it. Core's own rules: <see cref="CoreBoundaryTests"/>.
    /// </summary>
    public class AssemblyLayerTests
    {
        static readonly (string assembly, string[] mustNotUse)[] Layers =
        {
            ("Stealth.Game", new[] { "Stealth.UI", "Stealth.Net", "Stealth.Dev" }),
            ("Stealth.UI", new[] { "Stealth.Net", "Stealth.Dev", "Unity.Netcode.Runtime" }),
            ("Stealth.Net", new[] { "Stealth.UI", "Stealth.Dev" }),
        };

        static System.Reflection.Assembly Find(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);

        [Test]
        public void EveryLayerIsItsOwnAssembly()
        {
            foreach (var name in new[] { "Stealth.Core", "Stealth.Game", "Stealth.UI", "Stealth.Net", "Stealth.Dev" })
                Assert.IsNotNull(Find(name), $"{name} is loaded");
        }

        [Test]
        public void NoLayerNamesOneAboveIt()
        {
            foreach (var (assembly, mustNotUse) in Layers)
            {
                var refs = Find(assembly).GetReferencedAssemblies().Select(a => a.Name).ToArray();
                foreach (var upper in mustNotUse)
                    CollectionAssert.DoesNotContain(refs, upper, $"{assembly} must not use {upper}: it sits above it");
            }
        }
    }
}
