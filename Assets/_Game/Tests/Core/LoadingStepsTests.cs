using System;
using NUnit.Framework;
using Stealth.Game;

namespace Stealth.Tests
{
    /// <summary>The loading bar (<see cref="LoadingSteps"/>): it moves on through every step, never back, and is full only at the end.</summary>
    public class LoadingStepsTests
    {
        [Test]
        public void TheHousesBarGoesOnThroughEveryStep()
        {
            float before = -1f;
            foreach (HouseStep step in Enum.GetValues(typeof(HouseStep)))
            {
                float begins = LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, step, 0f), goesOn = LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, step, 1f);
                Assert.Greater(begins, before, $"{step} begins past where the step before it began");
                Assert.Greater(goesOn, begins, $"{step} moves the bar while it lasts");
                Assert.IsNotEmpty(LoadingSteps.Text(step), $"{step} has its words in the log");
                before = begins;
            }
            Assert.AreEqual(0f, LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, HouseStep.Waiting, 0f), 1e-4f, "empty at the start");
            Assert.Less(LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, HouseStep.Light, 5f), 1f, "not full while the last step still goes on");
        }

        [Test]
        public void AStepThatTakesLongNeverRunsIntoTheNext()
        {
            float next = LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, HouseStep.Content, 0f);
            Assert.LessOrEqual(LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, HouseStep.NavBake, 60f), next + 1e-4f);
        }

        [Test]
        public void APlatformsBarIsMeasuredByItsOwnSteps()
        {
            Assert.AreEqual(0f, LoadingSteps.Reached(HouseStep.Furniture, HouseStep.NavBake, HouseStep.Furniture, 0f), 1e-4f);
            Assert.AreEqual(0f, LoadingSteps.Reached(HouseStep.Furniture, HouseStep.NavBake, HouseStep.Plan, 1f), 1e-4f, "a step before its first");
            Assert.AreEqual(1f, LoadingSteps.Reached(HouseStep.Furniture, HouseStep.NavBake, HouseStep.Light, 0f), 1e-4f, "a step after its last");
        }

        [Test]
        public void TheGamesBarEndsFull()
        {
            Assert.AreEqual(0f, LoadingSteps.Reached(BootStep.Content, 0f), 1e-4f);
            Assert.AreEqual(LoadingSteps.Reached(BootStep.Shaders, 0f), LoadingSteps.Reached(BootStep.Content, 1f), 1e-4f, "one step ends where the next begins");
            Assert.AreEqual(1f, LoadingSteps.Reached(BootStep.Screens, 1f), 1e-4f);
        }

        [Test]
        public void TheShownBarGlidesAndNeverGoesBack()
        {
            Assert.AreEqual(0.6f, LoadingSteps.Glide(0.6f, 0.2f, 0.02f), "a smaller share leaves it where it is");
            float step = LoadingSteps.Glide(0.2f, 0.6f, 0.02f);
            Assert.Greater(step, 0.2f);
            Assert.Less(step, 0.6f, "a jump is walked over a few frames");
            float shown = 0f;
            for (int i = 0; i < 120; i++) shown = LoadingSteps.Glide(shown, 1f, 1f / 60f);
            Assert.AreEqual(1f, shown, 0.01f, "and it gets there");
        }
    }
}
