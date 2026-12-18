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
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): BigSurfacesScenario.
    /// </summary>
    public sealed class BigSurfacesScenarios : DevScenarioSet
    {
        internal BigSurfacesScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "bigsurf" (2026-12-13): a room's large surfaces up close, every lamp of it burning — the wall
        /// where it meets the floor, a wall from a step away, along a wall, across the floor towards the far wall, the
        /// ceiling, an upper corner. One room (-kinds) of one house (-housekind): what its walls, floor and ceiling are
        /// made of and how the light lies on them.
        /// </summary>
        internal IEnumerator BigSurfacesScenario() => Auto.RoomExport.RoomShots("bigsurf", false, new (string, Func<Action>)[] { ("room", Auto.Grid.GridAllOn) }, BigSurfaceViews);

        internal IEnumerator BigSurfaceViews(int roomId)
        {
            var l = ActiveLevel.Layout;
            var room = s_ShotRoom;
            if (l == null || room == null) yield break;
            Auto.Grid.GridAllOn();
            yield return new WaitForSeconds(3.5f);
            for (float w = 0f; RoomFillField.GIBusy && w < 40f; w += Time.unscaledDeltaTime) yield return null;
            var b = room.Bounds;
            float y = LevelLayout.FloorY(room.Floor);
            var mid = new Vector3(b.center.x, y, b.center.y);
            bool wide = b.width >= b.height;
            // the long wall on the low side, and the room's long way
            var along = wide ? Vector3.right : Vector3.forward;
            var across = wide ? Vector3.forward : Vector3.right;
            float half = (wide ? b.height : b.width) * 0.5f, length = (wide ? b.width : b.height) * 0.5f;
            var wall = mid - across * half;
            var views = new (string, Vector3, Vector3)[]
            {
                ("wall_foot", wall + across * 1.6f, wall + Vector3.up * 0.1f),
                ("wall_close", wall + across * 0.9f + along * 0.8f, wall + along * 0.8f + Vector3.up * 1.5f),
                ("wall_along", wall + across * 0.45f - along * (length - 0.6f), wall + across * 0.2f + along * (length - 0.5f) + Vector3.up * 1.2f),
                ("floor_across", mid - along * (length - 0.5f), mid + along * (length - 0.3f)),
                ("floor_down", mid - along * 0.6f, mid + along * 0.6f),
                ("ceiling", mid - along * 1.2f, mid + along * 0.8f + Vector3.up * LevelMetrics.WallHeight),
                ("corner_up", mid, wall + along * length + Vector3.up * LevelMetrics.WallHeight),
                ("corner_down", mid, wall - along * length),
            };
            foreach (var (name, from, target) in views)
            {
                LookFrom(from, target);
                yield return new WaitForSeconds(1.5f);
                yield return Shot(name);
            }
        }
    }
}
