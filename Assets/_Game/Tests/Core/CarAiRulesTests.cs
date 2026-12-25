using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Vehicles;

namespace Stealth.Tests
{
    /// <summary>What the Bunker's AI says over the van's terminal, and when (<see cref="CarAiRules"/>).</summary>
    public class CarAiRulesTests
    {
        static CarAiState Sewer(int fuel, int need, int errand = -1, bool chosen = false) =>
            new() { Phase = RunPhase.Sewer, Errand = errand, Fuel = fuel, Need = need, Chosen = chosen };

        static IEnumerable<CarAiLine> Lines()
        {
            foreach (CarAiLine line in System.Enum.GetValues(typeof(CarAiLine)))
                if (line != CarAiLine.None) yield return line;
        }

        static CarAiLine Next(CarAiState was, CarAiState now)
        {
            var memory = new CarAiMemory();
            return CarAiRules.Next(was, now, false, ref memory);
        }

        [Test]
        public void ItSpeaksByItselfOnlyWhenSomethingHasHappened()
        {
            var poor = Sewer(10, 40, errand: 2);
            Assert.AreEqual(CarAiLine.None, Next(poor, poor), "nothing new: silent");
            Assert.AreEqual(CarAiLine.None, Next(poor, Sewer(25, 40, errand: 2)), "more fuel, not enough yet");
            Assert.AreEqual(CarAiLine.Ready, Next(poor, Sewer(41, 40, errand: 2)), "enough now");
            Assert.AreEqual(CarAiLine.Board, Next(Sewer(10, 40, chosen: true), Sewer(41, 40, chosen: true)), "enough, and the tunnel is chosen: it is no more spoken of");
            Assert.AreEqual(CarAiLine.None, Next(poor, Sewer(10, 10, errand: 2, chosen: true)), "a cheaper tunnel is no news");
            Assert.AreEqual(CarAiLine.Refuel, Next(poor, Sewer(10, 40, errand: 2, chosen: true)), "a tunnel chosen, no fuel for it");
            Assert.AreEqual(CarAiLine.None, Next(Sewer(50, 40), Sewer(50, 40, chosen: true)), "fuelled: it just goes");
            Assert.AreEqual(CarAiLine.Done, Next(poor, Sewer(10, 40)), "the errand done");

            var drive = Drive();
            Assert.AreEqual(CarAiLine.Go, Next(Sewer(50, 40), drive), "the first drive has no results");
            drive.Results = true;
            Assert.AreEqual(CarAiLine.Results, Next(Sewer(50, 40), drive));
            var emptied = drive;
            emptied.Fuel = 0;
            Assert.AreEqual(CarAiLine.None, Next(drive, emptied), "on the way it does not talk of fuel");
            Assert.AreEqual(CarAiLine.Arrive, Next(drive, new CarAiState { Phase = RunPhase.Playing, Errand = -1 }));
            Assert.AreEqual(CarAiLine.None, Next(drive, new CarAiState { Phase = RunPhase.Failed, Errand = -1 }), "a run that failed: silent");
        }

        static CarAiState Drive(int errand = -1)
        {
            var drive = Sewer(50, 40, errand);
            drive.Driving = true;
            return drive;
        }

        [Test]
        public void TheErrandIsGivenAloudByWhoeverWasAsked()
        {
            var camp = new CarAiState { Phase = RunPhase.Sewer, InCamp = true, Offers = true, Errand = -1 };
            var given = new CarAiState { Phase = RunPhase.Sewer, InCamp = true, Errand = 3 };
            Assert.AreEqual(CarAiLine.None, Next(camp, given), "the camp's chief gives it himself");
            given.AskedHere = true;
            Assert.AreEqual(CarAiLine.Give, Next(camp, given));
        }

        /// <summary>A house cleared is an errand done by the arrival itself: "we are here" is said to the end, then "errand done" — in whichever order the two came.</summary>
        [Test]
        public void AnErrandDoneByTheArrivalIsSaidAfterIt()
        {
            var there = new CarAiState { Phase = RunPhase.Playing, Errand = -1 };
            var late = there;
            late.Errand = 2;
            foreach (bool atOnce in new[] { true, false })
            {
                var memory = new CarAiMemory();
                Assert.AreEqual(CarAiLine.Arrive, CarAiRules.Next(Drive(errand: 2), atOnce ? there : late, false, ref memory));
                Assert.AreEqual(CarAiLine.None, CarAiRules.Next(atOnce ? there : late, there, true, ref memory), "not over its own words");
                Assert.AreEqual(CarAiLine.Done, CarAiRules.Next(there, there, false, ref memory));
                Assert.AreEqual(CarAiLine.None, CarAiRules.Next(there, there, false, ref memory), "once");
            }
        }

        [Test]
        public void TheSameWantOfFuelIsToldOnce()
        {
            var memory = new CarAiMemory();
            CarAiState outside = Sewer(10, 40), inside = Sewer(10, 40, chosen: true), more = Sewer(20, 40, chosen: true);
            Assert.AreEqual(CarAiLine.Refuel, CarAiRules.Next(outside, inside, false, ref memory));
            Assert.AreEqual(CarAiLine.None, CarAiRules.Next(inside, outside, false, ref memory));
            Assert.AreEqual(CarAiLine.None, CarAiRules.Next(outside, inside, false, ref memory), "the car rocks over the tunnel's mouth");
            Assert.AreEqual(CarAiLine.Refuel, CarAiRules.Next(Sewer(20, 40), more, false, ref memory), "some put in, still short");
        }

        [Test]
        public void AskedItSaysWhatToDoNow()
        {
            Assert.AreEqual(CarAiLine.Give, CarAiRules.Answer(new CarAiState { Phase = RunPhase.Sewer, InCamp = true, Offers = true, Errand = -1 }), "in the camp: the errand it has");
            Assert.AreEqual(CarAiLine.Errand, CarAiRules.Answer(new CarAiState { Phase = RunPhase.Sewer, InCamp = true, Errand = 1, Fuel = 0, Need = 40 }), "…taken; the first drive is free");
            Assert.AreEqual(CarAiLine.Refuel, CarAiRules.Answer(Sewer(10, 40, errand: 1)), "first what keeps the car from going");
            Assert.AreEqual(CarAiLine.Errand, CarAiRules.Answer(Sewer(50, 40, errand: 1)));
            Assert.AreEqual(CarAiLine.Board, CarAiRules.Answer(Sewer(50, 40, errand: 1, chosen: true)), "everything is ready: it waits for the team only");
            Assert.AreEqual(CarAiLine.Ready, CarAiRules.Answer(Sewer(50, 40)));
        }

        [Test]
        public void EveryLineIsWrittenInBothLanguagesShortEnoughForTheTube()
        {
            foreach (var line in Lines())
            {
                string key = CarAiRules.Key(line);
                Assert.IsTrue(Loc.Has(key), key);
                foreach (var language in new[] { Language.Ru, Language.En }) Assert.Less(Loc.T(key, language).Length, 60, $"{key}: three lines of the tube at most");
            }
            Assert.AreEqual("car.ai.refuel", CarAiRules.Key(CarAiLine.Refuel));
            Assert.AreEqual("ai_refuel_ru", CarAiRules.ClipName(CarAiLine.Refuel, Language.Ru));
        }

        [Test]
        public void ALineIsTypedOutStaysAWhileAndGoes()
        {
            Assert.AreEqual(0, CarAiRules.Letters(0f, 30));
            Assert.AreEqual((int)CarAiRules.Typed, CarAiRules.Letters(1f, 30));
            Assert.AreEqual(30, CarAiRules.Letters(20f, 30), "all of it, no more");
            Assert.IsTrue(CarAiRules.Speaking(1f, 30) && !CarAiRules.Speaking(30 / CarAiRules.Typed + CarAiRules.Breath + 0.1f, 30) && !CarAiRules.Speaking(float.PositiveInfinity, 30));
            Assert.IsFalse(CarAiRules.Shown(-1f, 30));
            Assert.IsTrue(CarAiRules.Shown(30 / CarAiRules.Typed + CarAiRules.Stays - 0.1f, 30));
            Assert.IsFalse(CarAiRules.Shown(30 / CarAiRules.Typed + CarAiRules.Stays + 0.1f, 30));
            Assert.IsFalse(CarAiRules.Shown(float.PositiveInfinity, 30), "nothing said yet");
        }
    }
}
