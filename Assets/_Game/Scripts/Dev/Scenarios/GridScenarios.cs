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
using static Stealth.Dev.LayoutsScenarios;
using static Stealth.Dev.MirrorsScenarios;
using static Stealth.Dev.RoomExportScenarios;
using static Stealth.Dev.SheensScenarios;
using static Stealth.Dev.SkyScenarios;
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WalkRecordScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): GridScenario.
    /// </summary>
    public sealed class GridScenarios : DevScenarioSet
    {
        internal GridScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "grid" (2026-12-11): a room under the game's ceiling grid (CeilingGrid) — one room (-kinds), two
        /// corners: as the house starts (its night state); its switch flipped; every panel burning (what the switch of a
        /// dark room gives). The log has, for each, how many panels hang, how many are lights of their own, how many burn
        /// and how many the room's solved light carries, and the light robots count at five places of the room at chest
        /// height. With -nogrid the same room under the old lamps: the picture and the numbers to compare with.
        /// </summary>
        internal IEnumerator GridScenario() => Auto.RoomExport.RoomShots("grid", false, new (string, Func<Action>)[]
        {
            ("a_now", () => GridNote("as the house starts", null)),
            ("b_switched", GridSwitch),
            ("c_all_on", GridAllOn),
            // (to compare: the fixtures without their rectangles' highlight — only a light of its own has a round one)
            ("d_all_on_no_rects", () => Both(GridAllOn(), Global("_StealthRectsOff", 1f))),
            // (and with them, but nothing shaded by the furniture: FurnitureHeights)
            ("e_all_on_no_shade", () => Both(GridAllOn(), Global("_StealthShadeOff", 1f))),
            // (and the room's bounced light past the furniture as if it were not there)
            ("f_all_on_no_sky", () => Both(GridAllOn(), Global("_StealthSkyOff", 1f))),
            // (the bloom round faces as bright as their light: weaker, and held by its clamp)
            ("g_all_on_bloom_010", () => Both(GridAllOn(), BloomAt(0.1f, 1.2f))),
            ("h_all_on_bloom_005", () => Both(GridAllOn(), BloomAt(0.05f, 1.2f))),
            ("i_all_on_bloom_clamp4", () => Both(GridAllOn(), BloomAt(0.3f, 1.2f, 4f))),
        }, null, 0, 2);

        internal Action GridNote(string what, Action undo)
        {
            Auto.StartCoroutine(GridLog(what));
            return undo;
        }

        internal IEnumerator GridLog(string what)
        {
            yield return new WaitForSeconds(2.5f); // (the lamps have applied their state, the light budget has looked)
            var l = ActiveLevel.Layout;
            var room = s_ShotRoom;
            if (l == null || room == null) yield break;
            var lamps = RoomLight.All.Where(x => x != null && x.Room == room.Id).ToList();
            int burning = lamps.Count(x => x.Output.maxColorComponent > 1e-4f);
            var b = room.Bounds;
            float y = LevelLayout.FloorY(room.Floor) + 1.2f;
            var places = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.25f, 0.25f), new Vector2(0.75f, 0.25f), new Vector2(0.25f, 0.75f), new Vector2(0.75f, 0.75f) };
            var counted = places.Select(p => Perception.Illumination(new Vector3(b.xMin + b.width * p.x, y, b.yMin + b.height * p.y))).ToArray();
            Log($"grid: [{what}] {FurnitureHeights.Describe}, shade off {Shader.GetGlobalFloat("_StealthShadeOff")}");
            Log($"grid: [{what}] rectangles {PanelLights.Rects} ({PanelLights.RectKeys} lights of their own), shader count {Shader.GetGlobalFloat("_StealthRectCount")} area {Shader.GetGlobalFloat("_StealthArea")} off {Shader.GetGlobalFloat("_StealthRectsOff")}; first: {PanelLights.Describe(0)}; first carried: {PanelLights.Describe(PanelLights.RectKeys)}");
            string state = CeilingGrid.Hangs(l, room) ? CeilingGrid.StateOf(room.Type, l.ZoneOf(room.Id), l.Seed, room.Id, l.Ceiling).ToString() : "old lamps";
            Log($"grid: [{what}] room {room.Type} {room.Id} ({room.Area:0} m², {(room.Dark ? "dark" : "lit")}, {state}): {lamps.Count} lamps, {lamps.Count(x => x.IsPanel && !x.Carried)} panels with a light, "
                + $"{burning} burning, {lamps.Count(x => x.CarriedNow && x.Output.maxColorComponent > 1e-4f)} carried by the room's light; robots count {string.Join(" / ", counted.Select(c => c.ToString("0.00")))} "
                + $"(middle, four quarters; mean {counted.Average():0.00}); the house: {RoomLight.All.Count} lamps, {RoomLight.All.Count(x => x != null && x.IsPanel && !x.Carried)} panels with a light, {LightSource.All.Count} lights robots count");
        }

        internal Action GridSwitch()
        {
            var room = s_ShotRoom;
            var flip = typeof(GameManager).GetMethod("SwitchLightsServer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (room == null || flip == null || GameManager.Instance == null) return null;
            flip.Invoke(GameManager.Instance, new object[] { room.Id });
            return GridNote("its switch flipped", () => flip.Invoke(GameManager.Instance, new object[] { room.Id }));
        }

        internal Action GridAllOn()
        {
            var room = s_ShotRoom;
            if (room == null) return null;
            var lamps = RoomLight.All.Where(x => x != null && x.Room == room.Id).ToList();
            foreach (var lamp in lamps) lamp.Force(true);
            return GridNote("every panel burning", () => { foreach (var lamp in lamps) if (lamp != null) lamp.Force(false); });
        }
    }
}
