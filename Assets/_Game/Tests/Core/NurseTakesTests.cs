using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;

namespace Stealth.Tests
{
    /// <summary>Which take the nurse shows for what she does, how she waits, and her blows (<see cref="NurseTakes"/>).</summary>
    public class NurseTakesTests
    {
        const float Step = 1f / 30f;

        static RobotTake Of(NurseTakes nurse, RobotState state = RobotState.Patrol, float speed = 0f, bool armed = false, bool drags = false, bool off = false) =>
            nurse.TakeOf(Step, new RobotMotion { State = state, Speed = speed, Armed = armed, Drags = drags, Off = off });

        static RobotTake Of(RobotState state, float speed = 0f, bool armed = false, bool drags = false, bool off = false) =>
            Of(Calm(), state, speed, armed, drags, off);

        /// <summary>A nurse seen at her rounds before anything happens.</summary>
        static NurseTakes Calm()
        {
            var nurse = new NurseTakes(1);
            Assert.AreEqual(RobotTake.Idle, Of(nurse));
            return nurse;
        }

        [Test]
        public void TheTakeFollowsWhatSheDoes()
        {
            Assert.AreEqual(RobotTake.Idle, Of(RobotState.Patrol));
            Assert.AreEqual(RobotTake.Ride, Of(RobotState.Patrol, 1.6f));
            Assert.AreEqual(RobotTake.Ride, Of(RobotState.Investigate, 2.6f));
            Assert.AreEqual(RobotTake.Notice, Of(RobotState.Suspicious), "she starts at what she has noticed");
            Assert.AreEqual(RobotTake.Notice, Of(RobotState.Alerted));
            Assert.AreEqual(RobotTake.Chase, Of(RobotState.Chase, 3.6f));
            Assert.AreEqual(RobotTake.Draw, Of(RobotState.Alerted, armed: true), "after a robot: first her mallet");
            Assert.AreEqual(RobotTake.Rush, Of(Armed(), RobotState.Chase, 3.6f, armed: true), "with it in her hand");
            Assert.AreEqual(RobotTake.Fight, Of(Armed(), RobotState.Alerted, armed: true));
            Assert.AreEqual(RobotTake.Drag, Of(RobotState.Chase, 2.2f, armed: true, drags: true), "a patient before all");
            Assert.AreEqual(RobotTake.Off, Of(RobotState.Chase, 3.6f, armed: true, drags: true, off: true), "switched off, whatever she did");
        }

        /// <summary>A nurse after a robot, her mallet drawn.</summary>
        static NurseTakes Armed()
        {
            var nurse = Calm();
            Assert.AreEqual(RobotTake.Fight, After(nurse, NurseTakes.DrawTime + 2f * Step, armed: true));
            return nurse;
        }

        /// <summary>The take so many seconds on.</summary>
        static RobotTake After(NurseTakes nurse, float seconds, RobotState state = RobotState.Patrol, float speed = 0f, bool armed = false)
        {
            var take = RobotTake.Idle;
            for (float t = 0f; t < seconds; t += Step) take = Of(nurse, state, speed, armed);
            return take;
        }

        [Test]
        public void TurningOnARobotSheTakesTheMalletFromHerBelt()
        {
            var nurse = Calm();
            Assert.IsFalse(nurse.MalletInHand);
            float drawn = 0f, taken = 0f;
            while (Of(nurse, RobotState.Alerted, armed: true) == RobotTake.Draw)
            {
                drawn += Step;
                if (!nurse.MalletInHand) taken += Step;
            }
            Assert.AreEqual(NurseTakes.DrawTime, drawn, 2f * Step, "the whole take, once");
            Assert.AreEqual(NurseTakes.TakenAt, taken, 2f * Step, "from when she has hold of it, it is in her hand");
            Assert.IsTrue(nurse.MalletInHand);
            Assert.AreEqual(RobotTake.Rush, Of(nurse, RobotState.Chase, 3.6f, armed: true), "and she goes for it");
        }

        [Test]
        public void DoneWithRobotsShePutsTheMalletBackBeforeAnythingElse([Values(0f, 2.6f)] float speed)
        {
            var nurse = Armed();
            float stowed = 0f, held = 0f;
            while (Of(nurse, RobotState.Investigate, speed) == RobotTake.Stow)
            {
                stowed += Step;
                if (nurse.MalletInHand) held += Step;
            }
            Assert.AreEqual(NurseTakes.StowTime, stowed, 2f * Step, "the whole take, once");
            Assert.AreEqual(NurseTakes.HomeAt, held, 2f * Step, "from when it hangs there, it is on her belt");
            Assert.AreEqual(speed > 0f ? RobotTake.Ride : RobotTake.Idle, Of(nurse, RobotState.Investigate, speed));
        }

        [Test]
        public void ChangingHerMindSheTakesTheShortestWay()
        {
            var nurse = Calm();
            After(nurse, NurseTakes.TakenAt * 0.7f, armed: true);
            Assert.AreEqual(RobotTake.Idle, Of(nurse), "it is gone before she had hold of the mallet: she leaves it");

            After(nurse, NurseTakes.TakenAt + 3f * Step, armed: true);
            Assert.AreEqual(RobotTake.Draw, Of(nurse), "off the belt already: she finishes the draw");
            Assert.AreEqual(RobotTake.Stow, After(nurse, NurseTakes.DrawTime - NurseTakes.TakenAt), "then puts it back");

            nurse = Armed();
            After(nurse, NurseTakes.LetGoAt * 0.7f);
            Assert.AreEqual(RobotTake.Fight, Of(nurse, armed: true), "another robot, the mallet still in her hand");
            Assert.IsTrue(nurse.MalletInHand);

            After(nurse, (NurseTakes.LetGoAt + NurseTakes.HomeAt) / 2f);
            Assert.AreEqual(RobotTake.Stow, Of(nurse, armed: true), "just let go of: first it drops home");
            Assert.AreEqual(RobotTake.Draw, After(nurse, NurseTakes.HomeAt - NurseTakes.LetGoAt, armed: true), "and is drawn anew");
        }

        [Test]
        public void ABodyToDragFindsHerHandFree()
        {
            var nurse = Armed();
            Of(nurse);
            Assert.AreEqual(RobotTake.Drag, Of(nurse, speed: 2f, drags: true));
            Assert.IsFalse(nurse.MalletInHand);
            Assert.AreEqual(RobotTake.Idle, Of(nurse), "nothing to put back after it");
        }

        [Test]
        public void SwitchedOffSheKeepsTheMalletWhereItIs()
        {
            var nurse = Armed();
            for (float t = 0f; t < 5f; t += Step) Assert.AreEqual(RobotTake.Off, Of(nurse, off: true));
            Assert.IsTrue(nurse.MalletInHand, "it hangs in her hand");
            Assert.AreEqual(RobotTake.Stow, Of(nurse), "awake again, she puts it back");

            nurse = Armed();
            After(nurse, (NurseTakes.LetGoAt + NurseTakes.HomeAt) / 2f);
            Of(nurse, off: true);
            Assert.IsFalse(nurse.MalletInHand, "let go of already: it is home");
            Assert.AreEqual(RobotTake.Idle, Of(nurse), "nothing to put back");
        }

        [Test]
        public void ABlowInTheMiddleOfItLeavesNothingToFinish()
        {
            var nurse = Calm();
            After(nurse, NurseTakes.TakenAt * 0.7f, armed: true);
            nurse.Blow(true);
            Assert.AreEqual(RobotTake.Fight, Of(nurse, armed: true), "the mallet was in her hand for the blow: no draw after it");
            After(nurse, NurseTakes.LetGoAt * 0.7f);
            nurse.Blow(true);
            Assert.AreEqual(RobotTake.Fight, Of(nurse, armed: true));
            Of(nurse);
            nurse.Blow(false);
            Assert.AreEqual(RobotTake.Alert, Of(nurse, RobotState.Chase), "a blow with the needle: the mallet is on her belt");
        }

        [Test]
        public void ANeedleBlowGivesWayToTheMallet()
        {
            foreach (var blow in new[] { StaffBlow.Jab, StaffBlow.Plunge, StaffBlow.Hook })
            {
                Assert.IsTrue(NurseTakes.Drops(blow, true), $"{blow}");
                Assert.IsFalse(NurseTakes.Drops(blow, false), $"{blow}");
            }
            Assert.IsFalse(NurseTakes.Drops(StaffBlow.Smash, true));
            Assert.IsFalse(NurseTakes.Drops(StaffBlow.None, true));
        }

        [Test]
        public void FoundFightingSheHasTheMalletInHerHand()
        {
            var nurse = new NurseTakes(1);
            Assert.AreEqual(RobotTake.Fight, Of(nurse, RobotState.Alerted, armed: true), "a peer that came later does not see her draw it");
            Assert.IsTrue(nurse.MalletInHand);
        }

        [Test]
        public void SheStartsOnceAtWhatSheNoticesThenWatchesIt()
        {
            var nurse = new NurseTakes(1);
            Of(nurse);
            float started = 0f;
            while (Of(nurse, RobotState.Suspicious) == RobotTake.Notice) started += Step;
            Assert.AreEqual(NurseTakes.NoticeTime, started, 2f * Step);
            Assert.AreEqual(RobotTake.Alert, Of(nurse, RobotState.Suspicious), "then she stares at it");
            Assert.AreEqual(RobotTake.Alert, Of(nurse, RobotState.Alerted), "sure of it: no second start");
            Assert.AreEqual(RobotTake.Chase, Of(nurse, RobotState.Chase, 3.6f));
            Assert.AreEqual(RobotTake.Alert, Of(nurse, RobotState.Chase), "at arm's length: the needle ready");
            Of(nurse);
            Assert.AreEqual(RobotTake.Notice, Of(nurse, RobotState.Suspicious), "calm again, she starts anew");
            Of(nurse, speed: 1.6f);
            for (float t = 0f; t < 1f; t += Step) Of(nurse, RobotState.Alerted, 1f);
            Assert.AreEqual(RobotTake.Notice, Of(nurse, RobotState.Alerted), "noticed on her rounds: she starts once she stands");
            Of(nurse, speed: 1.6f);
            Assert.AreEqual(RobotTake.Alert, Of(nurse, RobotState.Chase), "called to a chase: nothing to start at");
        }

        [Test]
        public void ASlowRollDoesNotFlickerBetweenRidingAndStanding()
        {
            var nurse = new NurseTakes(1);
            float between = (NurseTakes.StartsAt + NurseTakes.StopsAt) / 2f;
            Assert.AreEqual(RobotTake.Idle, Of(nurse, speed: between), "not yet riding");
            Assert.AreEqual(RobotTake.Ride, Of(nurse, speed: 1f));
            Assert.AreEqual(RobotTake.Ride, Of(nurse, speed: between), "still riding");
            Assert.AreEqual(RobotTake.Idle, Of(nurse, speed: 0f));
        }

        [Test]
        public void WaitingSheStandsEasyBetweenLookingHerNeedleOverAndAHandOnHerHip()
        {
            var seen = new HashSet<RobotTake>();
            for (int seed = 0; seed < 6; seed++)
            {
                var nurse = new NurseTakes(seed);
                var now = RobotTake.Idle;
                float held = 0f;
                for (float t = 0f; t < 120f; t += Step)
                {
                    var take = Of(nurse);
                    seen.Add(take);
                    if (take == now) { held += Step; continue; }
                    Assert.IsTrue(take == RobotTake.Idle || now == RobotTake.Idle, "never straight from one to the other");
                    float least = now switch { RobotTake.Needle => NurseTakes.NeedleTime, RobotTake.Hip => NurseTakes.HipTime, _ => NurseTakes.IdleFor };
                    float most = now == RobotTake.Idle ? least + NurseTakes.IdleMore : least;
                    Assert.That(held, Is.InRange(least - 3f * Step, most + 3f * Step), $"{now} seen through");
                    now = take;
                    held = 0f;
                }
            }
            CollectionAssert.AreEquivalent(new[] { RobotTake.Idle, RobotTake.Needle, RobotTake.Hip }, seen);
        }

        [Test]
        public void DisturbedSheBeginsWaitingAnew()
        {
            var nurse = new NurseTakes(2);
            while (Of(nurse) == RobotTake.Idle) { }
            Assert.AreEqual(RobotTake.Ride, Of(nurse, speed: 1.6f));
            Assert.AreEqual(RobotTake.Idle, Of(nurse), "not on with what she was doing before");
        }

        [Test]
        public void TheNeedleIsForPlayersTheMalletForRobotsAndNoBlowComesTwiceRunning()
        {
            var nurse = new NurseTakes(5);
            var needle = new List<StaffBlow>();
            var mallet = new List<StaffBlow>();
            for (int i = 0; i < 60; i++) needle.Add(nurse.Blow(false));
            Assert.IsFalse(nurse.MalletInHand);
            for (int i = 0; i < 60; i++) mallet.Add(nurse.Blow(true));
            Assert.IsTrue(nurse.MalletInHand, "a blow at a robot is never struck with an empty hand");
            CollectionAssert.AreEquivalent(new[] { StaffBlow.Jab, StaffBlow.Plunge, StaffBlow.Hook }, needle.Distinct());
            CollectionAssert.AreEquivalent(new[] { StaffBlow.Smash, StaffBlow.Swing, StaffBlow.Scoop }, mallet.Distinct());
            foreach (var blows in new[] { needle, mallet })
                for (int i = 1; i < blows.Count; i++) Assert.AreNotEqual(blows[i - 1], blows[i]);
        }

        [Test]
        public void EveryBlowHasATakeThatStrikes()
        {
            var takes = System.Enum.GetValues(typeof(StaffBlow)).Cast<StaffBlow>().Where(b => b != StaffBlow.None).Select(BlowRules.TakeOf).ToArray();
            CollectionAssert.AllItemsAreUnique(takes);
            foreach (var take in System.Enum.GetValues(typeof(RobotTake)).Cast<RobotTake>())
                Assert.AreEqual(takes.Contains(take), RobotTakeRules.Strikes(take), $"{take}");
        }
    }
}
