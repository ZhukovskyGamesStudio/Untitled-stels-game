using NUnit.Framework;
using Stealth.Audio;
using Stealth.Enemies;

namespace Stealth.Tests
{
    /// <summary>The nurse's own lines (<see cref="RobotLineRules"/>): which moment calls for which line, and which take.</summary>
    public class RobotLineRulesTests
    {
        static RobotDoing At(RobotState s, bool armed = false, bool dragging = false, bool hacked = false) =>
            new() { State = s, Armed = armed, Dragging = dragging, Hacked = hacked };

        [Test]
        public void SheSaysHerOwnWordsAtTheGuardsMoments()
        {
            Assert.AreEqual(RobotLine.Spotted, RobotLineRules.Line(At(RobotState.Suspicious), At(RobotState.Alerted)));
            Assert.AreEqual(RobotLine.Chase, RobotLineRules.Line(At(RobotState.Alerted), At(RobotState.Chase)));
            Assert.AreEqual(RobotLine.Lost, RobotLineRules.Line(At(RobotState.Chase), At(RobotState.Investigate)));
            Assert.AreEqual(RobotLine.Downed, RobotLineRules.Line(At(RobotState.Chase), At(RobotState.Patrol)));
            Assert.AreEqual(RobotLine.None, RobotLineRules.Line(At(RobotState.Patrol), At(RobotState.Patrol)));
        }

        [Test]
        public void TakingABodyUpAndLettingItGoComeFirstAndSheIsQuietBetween()
        {
            Assert.AreEqual(RobotLine.Dragging, RobotLineRules.Line(At(RobotState.Patrol), At(RobotState.Patrol, dragging: true)));
            Assert.AreEqual(RobotLine.Dragging, RobotLineRules.Line(At(RobotState.Chase), At(RobotState.Patrol, dragging: true)), "not «downed» as well");
            Assert.AreEqual(RobotLine.None, RobotLineRules.Line(At(RobotState.Patrol, dragging: true), At(RobotState.Alerted, dragging: true)));
            Assert.AreEqual(RobotLine.Bedded, RobotLineRules.Line(At(RobotState.Patrol, dragging: true), At(RobotState.Patrol)));
        }

        [Test]
        public void AQuarrelWithAServantHasItsOwnLineAndNoPatientTalk()
        {
            Assert.AreEqual(RobotLine.Foe, RobotLineRules.Line(At(RobotState.Patrol), At(RobotState.Alerted, armed: true)));
            Assert.AreEqual(RobotLine.None, RobotLineRules.Line(At(RobotState.Alerted, armed: true), At(RobotState.Chase, armed: true)));
            Assert.AreEqual(RobotLine.None, RobotLineRules.Line(At(RobotState.Chase, armed: true), At(RobotState.Patrol)), "the servant down is no patient down");
        }

        [Test]
        public void AHackedNurseIsSilentAndMurmursOnlyOnAQuietRound()
        {
            Assert.AreEqual(RobotLine.None, RobotLineRules.Line(At(RobotState.Patrol), At(RobotState.Alerted, hacked: true)));
            Assert.AreEqual(RobotLine.Rounds, RobotLineRules.Aside(At(RobotState.Patrol)));
            Assert.AreEqual(RobotLine.None, RobotLineRules.Aside(At(RobotState.Investigate)));
            Assert.AreEqual(RobotLine.None, RobotLineRules.Aside(At(RobotState.Patrol, dragging: true)));
            Assert.AreEqual(RobotLine.None, RobotLineRules.Aside(At(RobotState.Patrol, hacked: true)));
        }

        [Test]
        public void SheKeepsTalkingThroughAChaseAndAFightMoreOftenThanOnHerRounds()
        {
            Assert.AreEqual(RobotLine.Chase, RobotLineRules.Aside(At(RobotState.Chase)));
            Assert.AreEqual(RobotLine.Foe, RobotLineRules.Aside(At(RobotState.Chase, armed: true)), "a fight with a servant is no patient talk");
            Assert.AreEqual(RobotLine.Foe, RobotLineRules.Aside(At(RobotState.Patrol, armed: true)));
            Assert.AreEqual(RobotLine.None, RobotLineRules.Aside(At(RobotState.Chase, dragging: true)), "dragging a body: quiet");
            Assert.AreEqual(RobotLine.None, RobotLineRules.Aside(At(RobotState.Chase, hacked: true)));
            Assert.IsTrue(RobotLineRules.Heated(RobotLine.Chase));
            Assert.IsTrue(RobotLineRules.Heated(RobotLine.Foe));
            Assert.IsFalse(RobotLineRules.Heated(RobotLine.Rounds));
        }

        [Test]
        public void ATakeIsNeverTheLastOneAgain()
        {
            Assert.AreEqual(-1, RobotLineRules.Pick(0, -1, 0.5f));
            Assert.AreEqual(0, RobotLineRules.Pick(1, 0, 0.9f), "one take: that one");
            for (int last = -1; last < 5; last++)
                for (float roll = 0f; roll < 1f; roll += 0.01f)
                {
                    int k = RobotLineRules.Pick(5, last, roll);
                    Assert.That(k, Is.InRange(0, 4));
                    Assert.AreNotEqual(last, k);
                }
            Assert.AreEqual(4, RobotLineRules.Pick(5, -1, 0.999f));
            Assert.AreEqual(4, RobotLineRules.Pick(5, 2, 0.999f));
        }
    }
}
