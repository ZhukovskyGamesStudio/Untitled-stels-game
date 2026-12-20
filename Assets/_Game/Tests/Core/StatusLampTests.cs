using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A status lamp keeps its colour on the picture (<see cref="SecurityPalette.Lamp"/>): at first every lens was white in a dark room, whatever its state.</summary>
    public class StatusLampTests
    {
        [Test]
        public void ALampIsDeepAndAsBrightInTheDarkAsInTheLight()
        {
            foreach (var colour in new[] { SecurityPalette.Calm, SecurityPalette.Alarm, SecurityPalette.Motion, SecurityPalette.Scanning, SecurityPalette.Suspicious, SecurityPalette.Hearing })
            {
                var lit = SecurityPalette.Lamp(colour, 2.5f, 0f);
                var dark = SecurityPalette.Lamp(colour, 2.5f, 1.8f);
                float top = Mathf.Max(lit.x, Mathf.Max(lit.y, lit.z)), low = Mathf.Min(lit.x, Mathf.Min(lit.y, lit.z));
                Assert.That(top, Is.InRange(0.3f, 0.7f), "some 2.5 times that on the screen: brighter is white");
                Assert.Less(low / top, 0.08f, "the weakest channel next to nothing");
                Assert.AreEqual(top, Mathf.Max(dark.x, Mathf.Max(dark.y, dark.z)) * Mathf.Pow(2f, 1.8f), 1e-4f, "the same on the picture a dark room brightens by 1.8 stops");
            }
            Assert.AreEqual(Vector3.zero, (Vector3)SecurityPalette.Lamp(SecurityPalette.Alarm, 0f, 0f), "switched off");
        }
    }
}
