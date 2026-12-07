using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Player;

namespace Stealth.Tests
{
    /// <summary>The four Windows players: what each is, where it goes, and the names BUILD= takes.</summary>
    public class BuildVariantTests
    {
        [Test]
        public void EveryVariantIsDevelopmentOrReleaseAndPlainOrShipping()
        {
            Assert.That(BuildVariants.All.Distinct().Count(), Is.EqualTo(4));
            var kinds = BuildVariants.All.Select(v => (BuildVariants.IsDevelopment(v), BuildVariants.IsShipping(v))).Distinct().Count();
            Assert.That(kinds, Is.EqualTo(4), "each pair of development/release and plain/shipping is one variant");
            Assert.That(BuildVariants.IsDevelopment(BuildVariant.Development) && !BuildVariants.IsShipping(BuildVariant.Development));
            Assert.That(!BuildVariants.IsDevelopment(BuildVariant.ReleaseShipping) && BuildVariants.IsShipping(BuildVariant.ReleaseShipping));
        }

        [Test]
        public void EachVariantHasItsOwnFolderAndTheDevelopmentOneStaysWhereTheCycleLooks()
        {
            Assert.That(BuildVariants.All.Select(BuildVariants.Folder).Distinct().Count(), Is.EqualTo(4));
            Assert.That(BuildVariants.Exe(BuildVariant.Development), Is.EqualTo("Builds/Windows/USG.exe"));
        }

        [Test]
        public void ShippingPlayersShareCompressedContentAndPlainOnesUncompressed()
        {
            Assert.That(BuildVariants.ContentFolder(BuildVariant.Development), Is.EqualTo(BuildVariants.ContentFolder(BuildVariant.Release)));
            Assert.That(BuildVariants.ContentFolder(BuildVariant.DevelopmentShipping), Is.EqualTo(BuildVariants.ContentFolder(BuildVariant.ReleaseShipping)));
            Assert.That(BuildVariants.ContentFolder(BuildVariant.Development), Is.Not.EqualTo(BuildVariants.ContentFolder(BuildVariant.ReleaseShipping)));
        }

        [TestCase("dev", BuildVariant.Development)]
        [TestCase("Development", BuildVariant.Development)]
        [TestCase("release", BuildVariant.Release)]
        [TestCase("devship", BuildVariant.DevelopmentShipping)]
        [TestCase("development-shipping", BuildVariant.DevelopmentShipping)]
        [TestCase("ship", BuildVariant.ReleaseShipping)]
        [TestCase("Release_Shipping", BuildVariant.ReleaseShipping)]
        public void NamesParse(string name, BuildVariant expected)
        {
            Assert.That(BuildVariants.TryParse(name, out var v), Is.True);
            Assert.That(v, Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("debug")]
        public void UnknownNamesDoNot(string name) => Assert.That(BuildVariants.TryParse(name, out _), Is.False);

        [Test]
        public void TheEditorHasTheCheatsAndOnlyTheirKeysAreDevelopmentOnly()
        {
            Assert.That(BuildVariants.HasCheats, Is.True, "the editor (and a development player) has the cheats");
            var devOnly = Controls.All.Select(i => i.Action).Where(Controls.DevOnly).ToArray();
            Assert.That(devOnly, Is.EquivalentTo(new[] { GameAction.Cheats, GameAction.Ghost }));
            Assert.That(Controls.All.All(i => Controls.Offered(i.Action)), "in the editor every action is offered");
        }
    }
}
