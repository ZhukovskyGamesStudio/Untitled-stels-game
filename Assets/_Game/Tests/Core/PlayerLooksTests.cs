using System.Linq;
using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    public class PlayerLooksTests
    {
        [Test]
        public void FourSlotsAreFourDepartments()
        {
            var depts = Enumerable.Range(0, PlayerLooks.Slots).Select(PlayerLooks.DepartmentOf).ToArray();
            Assert.AreEqual(4, depts.Distinct().Count());
            Assert.AreEqual(Department.Backend, PlayerLooks.DepartmentOf(4), "the fifth player wraps around");
            Assert.AreEqual(4, PlayerLooks.DepartmentNames.Distinct().Count());
        }

        [Test]
        public void TheTeamColourIsOnlyOnTheSmallThings()
        {
            for (int slot = 0; slot < PlayerLooks.TeamColors.Length; slot++)
            {
                var team = PlayerLooks.TeamColor(slot);
                Assert.IsTrue(PlayerLooks.PartColor("Accent", slot, out var accent));
                Assert.AreEqual(team, accent, "the lanyard, the cable, the headphones' tape");
                foreach (var part in new[] { "Body", "EyeGlasses" })
                {
                    Assert.IsTrue(PlayerLooks.PartColor(part, slot, out var c), part);
                    Assert.AreNotEqual(team, c, $"{part} must not wear the team colour");
                }
                Assert.IsFalse(PlayerLooks.PartColor("AccentHead", slot, out _), "the skin is the look's own, whoever joined when");
                Assert.IsFalse(PlayerLooks.PartColor("Something", slot, out _));
            }
            Assert.AreEqual(Stealth.Game.LobbyState.MaxPlayers, PlayerLooks.TeamColors.Length, "a colour each");
            // told apart at a glance: no two are close
            for (int a = 0; a < PlayerLooks.TeamColors.Length; a++)
                for (int b = 0; b < a; b++)
                {
                    var d = PlayerLooks.TeamColor(a) - PlayerLooks.TeamColor(b);
                    Assert.Greater(Mathf.Sqrt(d.r * d.r + d.g * d.g + d.b * d.b), 0.3f, $"players {b} and {a}");
                }
        }
    }
}
