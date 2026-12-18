using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Day or night over a house (<see cref="HouseWeather"/>) and what the style draws at each (<see cref="StyleSky"/>).</summary>
    public class HouseWeatherTests
    {
        [Test]
        public void AHouseKeepsItsTimeAndBothTimesCome()
        {
            var settings = new WeatherSettings { DayChance = 0.5f };
            var times = Enumerable.Range(1, 400).Select(seed => HouseWeather.Of(seed, settings)).ToList();
            CollectionAssert.AreEqual(times, Enumerable.Range(1, 400).Select(seed => HouseWeather.Of(seed, settings)).ToList(), "the same seed, the same time");
            int days = times.Count(t => t == DayTime.Day);
            Assert.That(days, Is.InRange(150, 250), "about half of the houses by day");
        }

        [Test]
        public void TheSkysLightStandsInItsRangeAndAnywhereRoundTheCompass()
        {
            var settings = new WeatherSettings { NightElevation = new Vector2(12f, 26f), DayElevation = new Vector2(15f, 30f) };
            var yaws = new System.Collections.Generic.List<float>();
            foreach (var time in new[] { DayTime.Night, DayTime.Day })
                for (int seed = 1; seed <= 300; seed++)
                {
                    var r = HouseWeather.SkyRotation(seed, time, settings);
                    Assert.AreEqual(r, HouseWeather.SkyRotation(seed, time, settings), "the same house, the same sky");
                    float elevation = Vector3.Angle(r * Vector3.forward, Vector3.ProjectOnPlane(r * Vector3.forward, Vector3.up)); // (the light shines down: forward dips)
                    var range = time == DayTime.Day ? settings.DayElevation : settings.NightElevation;
                    Assert.That(elevation, Is.InRange(range.x - 0.01f, range.y + 0.01f));
                    Assert.Less((r * Vector3.forward).y, 0f, "it shines down");
                    yaws.Add(r.eulerAngles.y);
                }
            for (int quarter = 0; quarter < 4; quarter++)
                Assert.That(yaws.Count(y => y >= quarter * 90f && y < quarter * 90f + 90f), Is.GreaterThan(60), "every quarter of the compass comes");
        }

        [Test]
        public void TheChanceDecidesHowOftenItIsDay()
        {
            Assert.IsTrue(Enumerable.Range(1, 100).All(seed => HouseWeather.Of(seed, new WeatherSettings { DayChance = 0f }) == DayTime.Night));
            Assert.IsTrue(Enumerable.Range(1, 100).All(seed => HouseWeather.Of(seed, new WeatherSettings { DayChance = 1f }) == DayTime.Day));
            int few = Enumerable.Range(1, 400).Count(seed => HouseWeather.Of(seed, new WeatherSettings { DayChance = 0.2f }) == DayTime.Day);
            Assert.That(few, Is.InRange(40, 120));
        }

        [Test]
        public void TheWeatherHasAStreamOfItsOwn()
        {
            // (drawn from the house's seed without touching the level's streams: nothing else of the house moves with it)
            LevelRandom.Begin(77);
            int before = LevelRandom.Shared(RandomChannel.Loot).Next();
            LevelRandom.Begin(77);
            var time = HouseWeather.Of(77);
            Assert.AreEqual(before, LevelRandom.Shared(RandomChannel.Loot).Next(), "the roll takes nothing from the house's streams");
            LevelRandom.Begin(5);
            Assert.AreEqual(time, HouseWeather.Of(77), "…and does not depend on the house standing");
        }

        [Test]
        public void NightIsDarkAndColdAndDayIsBrightAndBothKeepTheGas()
        {
            var world = new StyleWorld();
            var night = VisualStyles.Under(world, DayTime.Night);
            var day = VisualStyles.Under(world, DayTime.Day);
            Assert.Greater(night.GasFog.maxColorComponent, 0f, "the gas is there at night");
            Assert.Greater(day.GasFog.maxColorComponent, night.GasFog.maxColorComponent * 4f, "…and lit by the day");
            Assert.Greater(night.GasFog.g, night.GasFog.r, "green at night");
            Assert.Greater(day.GasFog.g, day.GasFog.r, "green by day");
            Assert.AreEqual(world.GasDensity, night.GasDensity, "as thick at both");
            Assert.AreEqual(world.GasDensity, day.GasDensity);

            Assert.Greater(world.Night.SunColor.b, world.Night.SunColor.r, "a cold moon");
            Assert.Greater(world.Day.SunColor.r, world.Day.SunColor.b, "a warm sun");
            Assert.Greater(world.Day.SunShown, world.Night.SunShown * 3f);
            Assert.Greater(world.Day.WindowGlow.maxColorComponent, world.Night.WindowGlow.maxColorComponent * 3f, "daylight in the windows");
            Assert.AreNotSame(world, night, "the style's own air is not written to");
        }
    }
}
