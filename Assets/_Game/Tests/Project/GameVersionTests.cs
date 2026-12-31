using NUnit.Framework;
using Stealth.Game;

namespace Stealth.Tests
{
    /// <summary>The game's version keeps the form Tools/version.py and the commits write: four plain numbers.</summary>
    public class GameVersionTests
    {
        [Test]
        public void TheVersionIsFourPlainNumbers() =>
            StringAssert.IsMatch(@"^(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){3}$", GameVersion.Text);
    }
}
