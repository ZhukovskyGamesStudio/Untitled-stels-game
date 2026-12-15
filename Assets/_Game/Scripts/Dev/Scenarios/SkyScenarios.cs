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
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WalkRecordScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): SkyScenario.
    /// </summary>
    public sealed class SkyScenarios : DevScenarioSet
    {
        internal SkyScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "sky" (2026-12-13): where the house's moon or sun stands (<see cref="HouseWeather.SkyRotation"/>) and
        /// what it does through the windows — up to four rooms whose windows face it (dark rooms first: the patch and any light
        /// through the walls show best there), each seen from its far corner looking at where the patch should lie on the floor,
        /// with the room's lamps on and off. `-time day|night` as usual.
        /// </summary>
        internal IEnumerator SkyScenario()
        {
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            yield return new WaitForSeconds(8f);
            var l = ActiveLevel.Layout;
            var sky = Object.FindObjectsByType<Light>().FirstOrDefault(x => x.type == LightType.Directional);
            if (l == null || sky == null) { Log("sky: no house or no sky light"); yield break; }
            var d = sky.transform.forward;
            float elevation = Mathf.Asin(Mathf.Clamp(-d.y, -1f, 1f)) * Mathf.Rad2Deg;
            Log($"sky: {VisualStyles.Daytime}, elevation {elevation:0.0}°, bearing {sky.transform.eulerAngles.y:0}°, drawn x{LightSource.MoonShown:0.##}");
            var flat = new Vector3(d.x, 0f, d.z).normalized;
            var windows = LevelGeometry.WindowSpots(l)
                .Select(w => (w, inward: Quaternion.Euler(0f, w.yaw, 0f) * Vector3.forward))
                .Where(x => Vector3.Dot(flat, x.inward) > 0.5f)
                .Select(x =>
                {
                    var inside = x.w.pos + x.inward * (HousePlan.Res * 0.5f);
                    int floor = Mathf.Clamp(LevelLayout.FloorOf(x.w.pos.y), 0, l.Plan.Floors - 1);
                    return (x.w, x.inward, room: l.Plan.SpaceAt(floor, new Vector2(inside.x, inside.z)));
                })
                .Where(x => x.room >= 0)
                .GroupBy(x => x.room)
                .Select(g => g.First())
                .Select(x => (x.w, x.inward, room: l.Rooms.FirstOrDefault(r => r.Id == x.room)))
                .Where(x => x.room != null)
                .OrderByDescending(x => x.room.Dark).ThenBy(x => x.room.Floor)
                .Take(4).ToList();
            Log($"sky: {windows.Count} rooms with windows facing it");
            var switchLights = typeof(GameManager).GetMethod("SwitchLightsServer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int shot = 0;
            foreach (var (w, inward, room) in windows)
            {
                // the patch: from the sill (0.9 m) to the head (2.1 m) over the floor, out from the wall by height / tan(elevation)
                float t = Mathf.Max(0.15f, Mathf.Tan(elevation * Mathf.Deg2Rad));
                float floorY = LevelLayout.FloorY(room.Floor);
                var patch = new Vector3(w.pos.x, floorY, w.pos.z) + flat * (1.5f / t);
                var from = CornersOf(l, room).OrderByDescending(c => (Flat(c - w.pos)).sqrMagnitude).FirstOrDefault();
                if (from == default) from = room.Center;
                foreach (bool lampsOn in new[] { !room.Dark, room.Dark })
                {
                    if (lampsOn != !room.Dark) switchLights?.Invoke(GameManager.Instance, new object[] { room.Id });
                    LookFrom(from, patch);
                    yield return new WaitForSeconds(2.5f);
                    yield return Shot($"r{room.Id}_{room.Type}_{(lampsOn ? "lit" : "dark")}");
                    shot++;
                }
                switchLights?.Invoke(GameManager.Instance, new object[] { room.Id }); // (back as it was)
                Log($"sky: room {room.Id} {room.Type} (floor {room.Floor}, {(room.Dark ? "dark" : "lit")}): patch about {1.5f / t:0.0} m in");
            }
            Log($"sky: {shot} shots");
        }
    }
}
