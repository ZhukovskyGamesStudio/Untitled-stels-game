using NUnit.Framework;
using Stealth.Game;
using Stealth.UI;

namespace Stealth.Tests
{
    /// <summary>What the menu says of a saved run, and of its team in the lobby.</summary>
    public class SavedRunsViewTests
    {
        static RunSave Run(bool steam)
        {
            var run = new RunSave { Id = "r", RunSeed = 1, HouseSeed = 7, House = 3, Steam = steam, Terms = new RunTerms { Difficulty = Difficulty.Hard } };
            run.Team.Add(new SavedMember { Slot = 0, Id = "a", Name = "Ann", Host = true });
            run.Team.Add(new SavedMember { Slot = 1, Id = "b", Name = "Bob" });
            return run;
        }

        [Test]
        public void ARowSaysTheHouseTheTeamAndWhatIsMissing()
        {
            StringAssert.Contains("4", SavedRunRowView.TitleOf(Run(true)), "houses are counted from one");
            var late = Run(true);
            late.House = 20;
            StringAssert.Contains("8", SavedRunRowView.TitleOf(Run(true)), "of how many");
            StringAssert.DoesNotContain("8", SavedRunRowView.TitleOf(late), "past the route's end: only its number");
            string details = SavedRunRowView.DetailsOf(Run(true), true);
            StringAssert.StartsWith("Ann, Bob", details);
            StringAssert.Contains(Loc.T(RunTerms.NameKey(Difficulty.Hard)), details);
            StringAssert.DoesNotContain(Loc.T("friends.no_steam"), details);
            StringAssert.Contains(Loc.T("friends.no_steam"), SavedRunRowView.DetailsOf(Run(true), false));
            StringAssert.DoesNotContain(Loc.T("friends.no_steam"), SavedRunRowView.DetailsOf(Run(false), false), "a LAN run needs no Steam");
        }

        [Test]
        public void PagesHoldEveryRun()
        {
            Assert.AreEqual((1, 1, 1, 2, 3), (SavedRunsView.PagesFor(0, 6), SavedRunsView.PagesFor(1, 6), SavedRunsView.PagesFor(6, 6), SavedRunsView.PagesFor(7, 6), SavedRunsView.PagesFor(13, 6)));
        }

        [Test]
        public void TheLobbyShowsWhoOfTheTeamIsMissing()
        {
            var lobby = LobbyState.Continue(Run(true));
            lobby.Join(0, "a", "Ann", "", "", true, out _);
            Assert.AreEqual(Loc.F("lobby.host", "Ann"), LobbyView.PlaceText(lobby.Members[0]));
            Assert.AreEqual(Loc.F("lobby.away", "Bob"), LobbyView.PlaceText(lobby.Members[1]));
            Assert.AreEqual(Loc.F("lobby.from_house", 4), LobbyView.StatusOf(lobby, true));
            Assert.IsNull(LobbyView.StatusOf(new LobbyState(), true), "a new run: the button says it");
        }
    }
}
