using System.Collections;
using Stealth.Level;
using UnityEngine;
using UnityEngine.Profiling;

namespace Stealth.Game
{
    public partial class DevAutomation
    {
        /// <summary>
        /// The scenario "houses" (P27): houses of several kinds one after another (the cheat's way in), and after each the
        /// furniture held loaded, the model maps' slots and the memory — what a house loads and what the one before lets go.
        /// </summary>
        IEnumerator HousesScenario()
        {
            Me.RequestCheat(Cheat.KillRobots, true);
            Me.RequestCheat(Cheat.Invulnerable, true);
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
