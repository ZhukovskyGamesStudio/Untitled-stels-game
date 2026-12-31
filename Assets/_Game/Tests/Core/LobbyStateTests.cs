using System.Linq;
using NUnit.Framework;
using Stealth.Game;

namespace Stealth.Tests
{
    /// <summary>The lobby of a run: who gets in, the lock at the start, the way back for the team.</summary>
    public class LobbyStateTests
    {
        const string Build = "a";

        /// <summary>A lobby with its host (connection 0) and this many friends (1, 2…), each with an id of their own.</summary>
        static LobbyState With(int friends, bool open = false)
        {
            var lobby = new LobbyState { Open = open };
            for (int i = 0; i <= friends; i++) Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, (ulong)i, $"id{i}"), $"player {i}");
            return lobby;
        }

        static JoinVerdict Ask(LobbyState lobby, ulong client, string id, string build = Build, bool oneEach = true) =>
            lobby.Join(client, id, "Player " + client, build, Build, oneEach, out _);

        [Test]
        public void SixPlayersGetInEachToTheirOwnPlace()
        {
            var lobby = With(5);
            CollectionAssert.AreEqual(Enumerable.Range(0, 6), lobby.Members.Select(m => m.Slot));
            Assert.IsTrue(lobby.Members[0].IsHost);
            Assert.AreEqual(1, lobby.Members.Count(m => m.IsHost));
            Assert.AreEqual(JoinVerdict.Full, Ask(lobby, 9, "id9"));
            lobby.Left(2);
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 9, "id9"), "before the start a place left is free");
            Assert.AreEqual(2, lobby.Of(9).Slot);
        }

        [Test]
        public void TheStartLocksTheTeamAndItsOwnComeBackToTheirPlace()
        {
            var lobby = With(2);
            Assert.IsTrue(lobby.Start());
            Assert.IsFalse(lobby.Start(), "once");
            Assert.AreEqual(JoinVerdict.Started, Ask(lobby, 7, "stranger"));
            lobby.Left(1);
            Assert.AreEqual(3, lobby.Members.Count, "the place is kept");
            Assert.AreEqual(2, lobby.Here);
            Assert.AreEqual(JoinVerdict.Started, Ask(lobby, 8, "stranger"), "not even into the place of one who dropped out");
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 9, "id1"));
            Assert.AreEqual(1, lobby.Of(9).Slot);
            Assert.IsNull(lobby.Of(1));
        }

        [Test]
        public void ANewConnectionOfTheSamePersonTakesOverTheHangingOne()
        {
            var lobby = With(1);
            lobby.Start();
            Assert.AreEqual(JoinVerdict.Welcome, lobby.Join(5, "id1", "Player 1", Build, Build, true, out var stale));
            Assert.AreEqual(1UL, stale);
            Assert.AreEqual(1, lobby.Of(5).Slot);
            lobby.Left(1); // the old one closes after that
            Assert.IsNotNull(lobby.Of(5), "the new connection stays");
            Assert.AreEqual(JoinVerdict.Started, lobby.Join(6, "id0", "Not the host", Build, Build, true, out stale), "nobody takes the host's place");
            Assert.IsNull(stale);
        }

        [Test]
        public void TwoWindowsOfOneComputerAreTwoPlayers()
        {
            var lobby = new LobbyState();
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 0, "pc", oneEach: false));
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 1, "pc", oneEach: false));
            Assert.AreEqual(2, lobby.Here);
            // the team locked, the same computer again is the one of them whose game crashed, never the host
            lobby.Start();
            Assert.AreEqual(JoinVerdict.Welcome, lobby.Join(2, "pc", "Player", Build, Build, false, out var stale));
            Assert.AreEqual(1UL, stale);
            Assert.AreEqual(2, lobby.Members.Count);
        }

        [Test]
        public void ALiveWindowIsNotClosedForAnotherOfTheSameComputer()
        {
            var lobby = new LobbyState();
            for (ulong i = 0; i < 3; i++) Ask(lobby, i, "pc", oneEach: false);
            lobby.Start();
            Assert.AreEqual(JoinVerdict.Started, lobby.Join(3, "pc", "Player", Build, Build, false, out var stale), "which of the two crashed cannot be told");
            Assert.IsNull(stale);
            lobby.Left(2);
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 4, "pc", oneEach: false));
            Assert.AreEqual(2, lobby.Of(4).Slot);
        }

        [Test]
        public void OtherBuildsAreRefusedTheEditorIsNot()
        {
            var lobby = With(0);
            Assert.AreEqual(JoinVerdict.OtherVersion, Ask(lobby, 1, "id1", "b"));
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 1, "id1", ""), "the editor has no build id");
        }

        [Test]
        public void AnOpenLobbyTakesLateWindows()
        {
            var lobby = With(0, open: true);
            lobby.Start();
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 1, "id1"));
            Assert.AreEqual("", lobby.Team);
        }

        [Test]
        public void TheTermsAreFixedByTheStart()
        {
            var lobby = With(0);
            int version = lobby.Version;
            lobby.Terms = new RunTerms { Difficulty = Difficulty.Hard };
            Assert.Greater(lobby.Version, version, "the others are told");
            lobby.Start();
            lobby.Terms = default;
            Assert.AreEqual(Difficulty.Hard, lobby.Terms.Difficulty);
        }

        [Test]
        public void ClientsSeeTheSameLobbyWithoutTheIds()
        {
            var lobby = With(2);
            lobby.Join(3, "id3", "A|b\nc", Build, Build, true, out _);
            lobby.Terms = new RunTerms { Difficulty = Difficulty.Easy, NoSpiders = true };
            lobby.Start();
            lobby.Left(1);
            string packed = lobby.Pack();
            StringAssert.DoesNotContain("id2", packed);
            var seen = LobbyState.Unpack(packed);
            Assert.IsTrue(seen.Started);
            Assert.IsTrue(seen.Terms.Equals(lobby.Terms));
            CollectionAssert.AreEqual(lobby.Members.Select(m => (m.Slot, m.Here, m.Client, m.Name)), seen.Members.Select(m => (m.Slot, m.Here, m.Client, m.Name)));
            Assert.IsNull(LobbyState.Unpack("nonsense"));
            Assert.IsNull(LobbyState.Unpack(null));
        }

        [Test]
        public void FriendsOutsideTheTeamAreToldBeforeTheyJoin()
        {
            var lobby = With(1);
            Assert.IsTrue(LobbyState.TeamHas(lobby.Team, "stranger"), "not started: anyone");
            lobby.Start();
            Assert.IsFalse(LobbyState.TeamHas(lobby.Team, "stranger"));
            Assert.IsFalse(LobbyState.TeamHas(lobby.Team, "id"), "a part of an id is not the id");
            Assert.IsTrue(LobbyState.TeamHas(lobby.Team, "id1"));
        }

        [Test]
        public void ARefusalIsReadBackFromTheConnectionsEnd()
        {
            foreach (var v in new[] { JoinVerdict.Full, JoinVerdict.Started, JoinVerdict.OtherVersion })
                Assert.AreEqual(LobbyState.RefusalKey(v), LobbyState.RefusalIn($"[Disconnect Event] {LobbyState.RefusalKey(v)}."));
            Assert.IsNull(LobbyState.RefusalIn("timed out"));
            Assert.IsNull(LobbyState.RefusalIn(null));
        }
    }
}
