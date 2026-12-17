using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>The nurse and the servants (<see cref="RescueRules"/>): what turns her on them, whom she goes for, what she strikes with.</summary>
    public class RescueRulesTests
    {
        static SeenRobot Robot(Faction faction = Faction.Servant, bool drags = false, bool off = false, bool flies = false, float distance = 5f) =>
            new() { Faction = faction, Drags = drags, Off = off, Flies = flies, Distance = distance };

        [Test]
        public void OnlyAServantWithABodyInItsHandTurnsHer()
        {
            Assert.IsTrue(RescueRules.Provokes(Robot(drags: true)));
            Assert.IsFalse(RescueRules.Provokes(Robot()), "a guard on its rounds is no business of hers");
            Assert.IsFalse(RescueRules.Provokes(Robot(Faction.Renegade, drags: true)), "another renegade with its prey");
            Assert.IsFalse(RescueRules.Provokes(Robot(drags: true, off: true)), "switched off: it drags nobody");
        }

        [Test]
        public void ACarrierHoldsABodyFromTheLiftToThePutDown()
        {
            Assert.IsFalse(RescueRules.Holds(HaulStep.None, false));
            Assert.IsFalse(RescueRules.Holds(HaulStep.Fetch, false), "still walking to the body");
            Assert.IsTrue(RescueRules.Holds(HaulStep.Lift, false), "taking it by the ankle");
            Assert.IsTrue(RescueRules.Holds(HaulStep.Carry, true));
            Assert.IsTrue(RescueRules.Holds(HaulStep.Put, true));
            Assert.IsFalse(RescueRules.Holds(HaulStep.Carry, false), "the body was freed on the way");
        }

        [Test]
        public void BeforeSheTurnsOnlyTheCarrierIsHerFoe()
        {
            Assert.IsFalse(RescueRules.Foe(Robot(), false), "not hostile to the other robots at first");
            Assert.IsTrue(RescueRules.Foe(Robot(drags: true), false));
            Assert.IsTrue(RescueRules.Foe(Robot(), true), "turned: every servant");
            Assert.IsFalse(RescueRules.Foe(Robot(Faction.Renegade), true), "never another renegade");
            Assert.IsFalse(RescueRules.Foe(Robot(off: true), true), "nothing to strike in a switched-off robot");
            Assert.IsFalse(RescueRules.Foe(Robot(flies: true), true), "a hammer does not reach a drone");
        }

        [Test]
        public void SheGoesForTheCarrierFirstThenTheNearest()
        {
            var seen = new[] { Robot(distance: 2f), Robot(drags: true, distance: 9f), Robot(distance: 4f), Robot(Faction.Renegade, distance: 1f) };
            Assert.AreEqual(1, RescueRules.Pick(seen, true), "the one with the body, however far");
            Assert.AreEqual(1, RescueRules.Pick(seen, false));
            seen[1].Drags = false;
            Assert.AreEqual(0, RescueRules.Pick(seen, true), "then the nearest servant");
            Assert.AreEqual(-1, RescueRules.Pick(seen, false), "not turned, nobody drags: nobody");
            Assert.AreEqual(-1, RescueRules.Pick(new SeenRobot[0], true));
        }

        [Test]
        public void TheRescueComesBeforeAPlayerAndAPlayerBeforeTheGrudge()
        {
            Assert.IsTrue(RescueRules.BeforePlayers(true, 0.8f), "a body in a guard's hand: that first");
            Assert.IsFalse(RescueRules.BeforePlayers(false, 0.2f), "a player in sight: the servants can wait");
            Assert.IsTrue(RescueRules.BeforePlayers(false, 0f));
        }

        [Test]
        public void ARobotGetsTheHammerAPlayerTheSyringe()
        {
            Assert.AreEqual(AttackKind.Hit, RescueRules.Blow(true, AttackKind.Sedate));
            Assert.AreEqual(AttackKind.Sedate, RescueRules.Blow(false, AttackKind.Sedate));
            Assert.AreEqual(AttackKind.Hit, RescueRules.Blow(true, AttackKind.Hit), "a guard answers her with its blow");
            Assert.AreEqual(AttackKind.Shoot, RescueRules.Blow(true, AttackKind.Shoot), "a gunner answers her with its gun");
        }

        [Test]
        public void TheServantsAnswerHerAndTheRenegadesKeepOut()
        {
            Assert.IsTrue(RescueRules.Answers(Faction.Servant, false, true, AttackKind.Hit, false, true), "a guard she goes for fights back");
            Assert.IsTrue(RescueRules.Answers(Faction.Servant, false, true, AttackKind.Hit, false, false), "and one that sees her fight joins in");
            Assert.IsTrue(RescueRules.Answers(Faction.Servant, false, true, AttackKind.Shoot, false, false), "a gunner shoots her");
            Assert.IsFalse(RescueRules.Answers(Faction.Servant, true, true, AttackKind.Hit, false, true), "not one switched off");
            Assert.IsFalse(RescueRules.Answers(Faction.Renegade, false, true, AttackKind.Hit, false, true), "another renegade keeps out of it");
            Assert.IsFalse(RescueRules.Answers(Faction.Servant, false, true, AttackKind.Net, true, true), "a drone's net does not reach her: it keeps out");
            Assert.IsFalse(RescueRules.Answers(Faction.Servant, false, true, AttackKind.Gas, false, true), "nor does gas");
            Assert.IsTrue(RescueRules.Answers(Faction.Servant, false, false, AttackKind.Hit, false, true), "a snitch she goes for reports her");
            Assert.IsFalse(RescueRules.Answers(Faction.Servant, false, false, AttackKind.Hit, false, false), "but not every fight it watches");
        }
    }
}
