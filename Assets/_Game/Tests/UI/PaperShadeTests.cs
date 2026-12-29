using NUnit.Framework;
using Stealth.UI;

namespace Stealth.Tests
{
    /// <summary>World papers follow the light of the room they hang in (<see cref="PaperShade"/>).</summary>
    public class PaperShadeTests
    {
        [Test]
        public void APaperIsAsDarkAsItsWall()
        {
            Assert.AreEqual(0.85f, PaperShade.OpacityAt(0f, 0.1f, 0.5f, 0.3f, 0.85f), 1e-4f);
            Assert.AreEqual(0.3f, PaperShade.OpacityAt(2f, 0.1f, 0.5f, 0.3f, 0.85f), 1e-4f);
            Assert.That(PaperShade.OpacityAt(0.3f, 0.1f, 0.5f, 0.3f, 0.85f), Is.InRange(0.31f, 0.84f));
        }
    }
}
