using NUnit.Framework;
using Stealth.Enemies;

namespace Stealth.Tests
{
    /// <summary>What a robot's role does between its errands (<see cref="RoleRules.Act"/>).</summary>
    public class RoleActTests
    {
        const float Period = 5f;

        static RoleAct Act(RobotRole role, RobotState state = RobotState.Patrol, bool resting = false, bool rolling = true, float now = 10f, float last = 0f) =>
            RoleRules.Act(role, state, resting, rolling, now, last, Period);

        [Test]
        public void CalmRolesActOncePerPeriodOnTheirRounds()
        {
            Assert.AreEqual(RoleAct.Patch, Act(RobotRole.Smoker));
            Assert.AreEqual(RoleAct.SeekDoor, Act(RobotRole.Warden));
            Assert.AreEqual(RoleAct.SeekGrille, Act(RobotRole.Repairman));
            Assert.AreEqual(RoleAct.None, Act(RobotRole.Smoker, last: 6f), "a period has not passed");
            Assert.AreEqual(RoleAct.None, Act(RobotRole.Warden, state: RobotState.Chase), "busy with a player");
            Assert.AreEqual(RoleAct.None, Act(RobotRole.Repairman, resting: true), "resting at its dock");
        }

        [Test]
        public void TheMopperLeavesGooOnlyWhileItRolls()
        {
            Assert.AreEqual(RoleAct.Patch, Act(RobotRole.Mopper, rolling: true));
            Assert.AreEqual(RoleAct.None, Act(RobotRole.Mopper, rolling: false));
        }

        [Test]
        public void TheDrillerBreaksThingsOnlyWhileItHunts()
        {
            Assert.AreEqual(RoleAct.Break, Act(RobotRole.Driller, state: RobotState.Chase, now: 1f, last: 0.5f));
            Assert.AreEqual(RoleAct.Break, Act(RobotRole.Driller, state: RobotState.Investigate, now: 1f, last: 0.5f));
            Assert.AreEqual(RoleAct.None, Act(RobotRole.Driller, state: RobotState.Chase, now: 1f, last: 0.8f), "every " + RoleRules.DrillEvery + " s");
            Assert.AreEqual(RoleAct.None, Act(RobotRole.Driller, state: RobotState.Patrol), "nothing to break on its rounds");
        }

        [Test]
        public void TheManiacAlwaysStalksAndTheRestDoNothingHere()
        {
            Assert.AreEqual(RoleAct.Stalk, Act(RobotRole.Maniac, state: RobotState.Chase, last: 9.9f));
            Assert.AreEqual(RoleAct.None, Act(RobotRole.Mimic));
            Assert.AreEqual(RoleAct.None, Act(RobotRole.None));
        }
    }
}
