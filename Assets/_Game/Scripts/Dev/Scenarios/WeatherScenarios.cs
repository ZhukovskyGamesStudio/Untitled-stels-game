using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using Stealth.Vehicles;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System;
using UnityEngine;
using static Stealth.Dev.DevAutomation;
using static Stealth.Dev.GpuScenarios;
using static Stealth.Dev.ThemedScenarios;
using static Stealth.Dev.AlbedoScenarios;
using static Stealth.Dev.BigSurfacesScenarios;
using static Stealth.Dev.CeilingScenarios;
using static Stealth.Dev.FixtureScenarios;
using static Stealth.Dev.GiScenarios;
using static Stealth.Dev.GlossScenarios;
using static Stealth.Dev.GridScenarios;
using static Stealth.Dev.LayoutsScenarios;
using static Stealth.Dev.MirrorsScenarios;
using static Stealth.Dev.RoomExportScenarios;
using static Stealth.Dev.SheensScenarios;
using static Stealth.Dev.SkyScenarios;
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WalkRecordScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): WeatherScenario.
    /// </summary>
    public sealed class WeatherScenarios : DevScenarioSet
    {
        internal WeatherScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "weather" (2026-12-11): the yard by the house's walls — where the gas is thin — along each side of
        /// the house, by night and by day in one run (<see cref="DevFlags.ForcedTime"/>), with what the style draws at each
        /// time in the log.
        /// </summary>
        internal IEnumerator WeatherScenario()
        {
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            yield return new WaitForSeconds(8f);
            var b = ActiveLevel.Layout.BuildingBounds;
            var mid = new Vector3(b.center.x, b.min.y, b.center.z);
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            int was = DevFlags.ForcedTime;
            foreach (var time in new[] { DayTime.Night, DayTime.Day })
            {
                DevFlags.ForcedTime = (int)time;
                Me.Cheats.RequestCheat(Cheat.Invulnerable, true); // (the gas of the yard; asked again: the first came before the house stood)
                Log($"weather: invulnerable {Me.Invulnerable}, cheats {BuildVariants.HasCheats}");
                VisualStyles.RefreshSky();
                yield return new WaitForSeconds(3f); // (the rooms' bounce light takes the new sky in)
                var air = VisualStyles.World;
                var sky = air.SkyAt(time);
                Log($"weather: {time} — sun {sky.SunColor} x{sky.SunShown:0.##}, gas {air.GasFog}, sky x{air.SkyExposure:0.##}, window glow {sky.WindowGlow}; by its seed this house is visited by {HouseWeather.Of(ActiveLevel.Layout.Seed, Stealth.Configs.Tuning.LevelOf(ActiveLevel.Layout.Kind).Weather)}");
                foreach (var side in sides)
                {
                    var along = new Vector3(side.z, 0f, -side.x);
                    float half = Mathf.Abs(side.x) > 0 ? b.extents.x : b.extents.z;
                    float length = Mathf.Abs(side.x) > 0 ? b.extents.z : b.extents.x;
                    var at = mid + side * (half + 5f) - along * length * 0.45f;
                    LookFrom(at, mid + side * (half + 2.5f) + along * length * 0.6f + Vector3.up * 2.5f);
                    // (asked every frame: something takes the cheat back when the house stands, and the gas tints the shot)
                    for (float t = 0f; t < 4f; t += Time.unscaledDeltaTime) { Me.Cheats.RequestCheat(Cheat.Invulnerable, true); yield return null; }
                    yield return Shot($"{time}_{side.x:0}_{side.z:0}".ToLowerInvariant());
                }
            }
            DevFlags.ForcedTime = was;
            VisualStyles.RefreshSky();
        }
    }
}
