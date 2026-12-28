using NUnit.Framework;
using Stealth.Enemies;

namespace Stealth.Tests
{
    /// <summary>Whose turn it is to step (<see cref="StepTurns"/>).</summary>
    public class StepTurnsTests
    {
        [Test]
        public void TheOtherGroupGoesFirst()
        {
            Assert.AreEqual(1, StepTurns.May(StepTurns.None, 0f, 0, true, true));
            Assert.AreEqual(0, StepTurns.May(StepTurns.None, 0f, 1, true, true));
            Assert.AreEqual(0, StepTurns.May(StepTurns.None, 0f, 0, true, false), "nobody else wants to: again");
            Assert.AreEqual(StepTurns.None, StepTurns.May(StepTurns.None, 0f, 0, false, false));
        }

        [Test]
        public void AStepIsJoinedOnlyAtItsBeginningAndOnlyByItsGroup()
        {
            Assert.AreEqual(1, StepTurns.May(1, 0.2f, 1, true, true));
            Assert.AreEqual(StepTurns.None, StepTurns.May(1, 0.6f, 1, true, true));
        }
    }
}
