using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Loading;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Stealth.Game;
using static Stealth.Dev.DevAutomation;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): HousesScenario.
    /// </summary>
    public sealed class HousesScenarios : DevScenarioSet
    {
        internal HousesScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "houses" (P27): houses of several kinds one after another (the cheat's way in), and after each the
        /// furniture held loaded, the model maps' slots and the memory — what a house loads and what the one before lets go.
        /// </summary>
        internal IEnumerator HousesScenario()
        {
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            yield return new WaitForSeconds(6f);
            Report("start");
            foreach (var kind in new[] { HouseKind.Hospital, HouseKind.Garage, HouseKind.Apartments, HouseKind.Office })
            {
                GameManager.Instance.StartHouseServer(kind);
                float t0 = Time.realtimeSinceStartup;
                while ((ActiveLevel.Layout == null || ActiveLevel.Layout.Kind != kind) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                yield return new WaitForSeconds(8f); // (the maps loaded, the house before let go)
                Report($"{kind} (built in {Time.realtimeSinceStartup - t0 - 8f:0.0} s)");
            }
        }

        void Report(string at)
        {
            var art = GameManager.Instance != null ? GameManager.Instance.Art : null;
            var (used, ready, capacity) = ShapeLibrary.SlotStats();
            long gfx = 0;
            using (var r = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "Gfx Used Memory")) gfx = r.Valid ? r.CurrentValue : -1;
            Log($"houses: {at}: furniture kinds held {(art != null ? art.HeldCount : -1)}, looks/families/scans held {VisualStyles.HeldCount}, map slots {used} used / {capacity}, " +
                $"memory reserved {Profiler.GetTotalReservedMemoryLong() / 1048576} MB, gfx {gfx / 1048576} MB, objects {Resources.FindObjectsOfTypeAll<GameObject>().Length}");
        }
    }
}
