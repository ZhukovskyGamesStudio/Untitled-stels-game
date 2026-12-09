using NUnit.Framework;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>
    /// A room type added to <see cref="RoomType"/> is not forgotten where a missing answer is silent: its size rule (the
    /// others — light, voice, wall things, vents — have their own coverage tests; the list of places is in stealth-level).
    /// </summary>
    public class RoomTypeCoverageTests
    {
        [Test]
        public void EveryRoomTheProgramDrawsHasASizeRule()
        {
            var rules = RoomRules.Defaults();
            foreach (RoomType t in System.Enum.GetValues(typeof(RoomType)))
            {
                // (the ways through are cut by the plan, not drawn; the charging room is a tech room the robots took over)
                if (RoomTraits.Circulation(t) || t == RoomType.ChargingStation) continue;
                Assert.IsTrue(System.Array.Exists(rules, r => r.Room == t), $"{t}: no RoomRule in RoomRules.Defaults (it would be any size)");
            }
        }
    }
}
