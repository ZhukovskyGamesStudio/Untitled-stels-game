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

        /// <summary>
        /// The scenario "terrace" (2026-12-26): every roof terrace of the house by day — from each way onto it, and from
        /// its far corner back at the house (HOUSEKIND=Hospital: the others have none).
        /// </summary>
        internal IEnumerator TerraceScenario()
        {
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            yield return new WaitForSeconds(8f);
            int was = DevFlags.ForcedTime;
            DevFlags.ForcedTime = (int)DayTime.Day;
            VisualStyles.RefreshSky();
            var plan = ActiveLevel.Layout.Plan;
            Log($"terrace: {plan.Terraces.Count} of them, {TerraceDressing.Of(plan, ActiveLevel.Layout.Seed).Count} pieces stand there");
            for (int i = 0; i < plan.Terraces.Count; i++)
            {
                var floor = TerraceDressing.Floor(plan.Terraces[i]);
                float y = LevelLayout.FloorY(plan.Terraces[i].Floor) + 0.05f;
                var middle = new Vector3(floor.center.x, y + 1f, floor.center.y);
                var from = TerraceDressing.Ways(plan, plan.Terraces[i]);
                foreach (var corner in new[] { floor.min + Vector2.one, floor.max - Vector2.one }) // (not from inside the plant)
                    if (TerraceDressing.Of(plan, ActiveLevel.Layout.Seed).All(p => !new Rect(p.Foot.position - Vector2.one * 0.5f, p.Foot.size + Vector2.one).Contains(corner))) from.Add(corner);
                for (int k = 0; k < from.Count; k++)
                {
                    LookFrom(new Vector3(from[k].x, y, from[k].y), middle);
                    // (asked every frame, as in "weather": the gas tints the shot)
                    for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) { Me.Cheats.RequestCheat(Cheat.Invulnerable, true); yield return null; }
                    yield return Shot($"t{i}_{k}");
                }
            }
            DevFlags.ForcedTime = was;
            VisualStyles.RefreshSky();
        }
    }
}
