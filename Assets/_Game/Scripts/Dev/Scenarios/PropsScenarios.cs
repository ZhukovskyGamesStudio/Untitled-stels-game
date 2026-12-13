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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): PropsScenario.
    /// </summary>
    public sealed class PropsScenarios : DevScenarioSet
    {
        internal PropsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "props" (P38, 2026-12-04: one material for a model against the many it is made of): what a model of each
        /// kind costs to draw, with nothing else on screen. In the house's biggest ground-floor room everything else is hidden
        /// (as "isolate" does) and one shadowed lamp is left; then, for each kind of door the house has, a grid of copies of one
        /// dressed door (its renderers and materials as the game shows them: the baked hospital door — one material — against
        /// the doors still made of many parts and materials) stands in front of the camera and the frame is measured: main,
        /// render thread, GPU, draws and set-pass. "-props N" copies (48). Rendering and perf only; the house is put back.
        /// </summary>
        internal IEnumerator PropsScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            Log($"props: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.renderingThreadingMode}, development {Debug.isDebugBuild}");
            yield return new WaitForSeconds(10f);
            var l = ActiveLevel.Layout;
            int copies = int.TryParse(Arg("-props"), out int n) && n > 0 ? n : 48;
            float phase = float.TryParse(Arg("-phase"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) ? p : 8f;
            var room = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1).OrderByDescending(r => r.Area).FirstOrDefault();
            if (room == null) { Log("props: no room"); yield break; }
            // one door of each kind (the prefab's name without "(Clone)" and numbers)
            var kinds = Object.FindObjectsByType<AutoDoor>()
                .GroupBy(d => d.name.Split('(')[0].Trim())
                .Select(g => g.First()).OrderBy(d => d.name).ToList();
            if (kinds.Count == 0) { Log("props: no doors"); yield break; }

            var renderers = Object.FindObjectsByType<Renderer>().Where(r => r.enabled).ToList();
            var lights = Object.FindObjectsByType<Light>().Where(x => x.enabled).ToList();
            var lamps = Object.FindObjectsByType<RoomLight>().Where(x => x.enabled).ToList();
            var c = room.Center;
            var lamp = lights.Where(x => x.type != LightType.Directional && x.shadows != LightShadows.None)
                .OrderBy(x => (x.transform.position - c).sqrMagnitude).FirstOrDefault();
            foreach (var r in renderers) if (r != null) r.enabled = false;
            foreach (var x in lamps) if (x != null) x.enabled = false;
            foreach (var x in lights) if (x != null) x.enabled = x == lamp;
            Log($"props: room {room.Id} {room.Type} {room.Area:0} m², {copies} copies a kind, lamp {(lamp != null ? lamp.name : "none")}");

            // the camera at one end of the room looking along it; the grid fills the view before it
            var b = room.Bounds;
            bool alongX = b.width >= b.height;
            var forward = alongX ? Vector3.right : Vector3.forward;
            var side = alongX ? Vector3.forward : Vector3.right;
            var start = new Vector3(c.x, c.y, c.z) - forward * ((alongX ? b.width : b.height) * 0.5f - 0.8f);
            int perRow = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(copies)));
            using var profile = new PerfProfile { SpikeMs = 30f };

            IEnumerator Measure(string name)
            {
                LookFrom(start, start + forward * 6f + Vector3.up * 1.2f); // (LookFrom takes the feet)
                yield return new WaitForSeconds(2f);
                profile.Begin();
                profile.ClearTop();
                profile.Tag = name;
                profile.Spikes.Clear();
                for (float t = 0f; t < phase; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                Log($"props: {name}: {profile.Spread()}");
                Log($"props: {name}: {profile.Summary()}; {profile.Counts()}");
            }

            yield return Measure("nothing");
            foreach (var door in kinds)
            {
                var all = door.GetComponentsInChildren<Renderer>(true);
                var on = all.Select(r => renderers.Contains(r)).ToArray(); // (what was drawn before everything was hidden)
                var parts = all.Where((r, k) => on[k]).ToList();
                int mats = parts.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count();
                int subs = parts.Sum(r => r.sharedMaterials.Length);
                long tris = 0;
                foreach (var r in parts)
                    if (r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null)
                        for (int s = 0; s < f.sharedMesh.subMeshCount; s++) tris += f.sharedMesh.GetIndexCount(s) / 3;
                // the door's height over its own floor: the grid stands on this room's floor
                float lift = door.transform.position.y - LevelLayout.FloorY(LevelLayout.FloorOf(door.transform.position.y));
                // copies made while the original is inactive, their scripts disabled before they are activated: Awake runs,
                // OnEnable does not — the doors register there, so no door logic, no registries
                bool was = door.gameObject.activeSelf;
                door.gameObject.SetActive(false);
                var made = new List<GameObject>();
                for (int i = 0; i < copies; i++)
                {
                    int row = i / perRow, col = i % perRow;
                    var at = start + forward * (3f + row * 1.2f) + side * ((col - (perRow - 1) * 0.5f) * 1.9f);
                    at.y = start.y + lift;
                    var copy = Object.Instantiate(door.gameObject, at, Quaternion.LookRotation(-forward), door.transform.parent);
                    foreach (var bh in copy.GetComponentsInChildren<Behaviour>(true)) bh.enabled = false;
                    foreach (var col2 in copy.GetComponentsInChildren<Collider>(true)) col2.enabled = false;
                    var mine = copy.GetComponentsInChildren<Renderer>(true); // (the same order as the original's)
                    for (int k = 0; k < mine.Length; k++)
                    {
                        mine[k].enabled = k < on.Length && on[k];
                        mine[k].forceRenderingOff = false; // (the original's room may be culled at this moment)
                        // a door at rest hands its parts to the shadow cache (ShadowRests: layer 20, which the lamps leave
                        // out); a copy is no cached caster — back on its own layer it casts a live shadow, as a door that moves
                        if (mine[k].gameObject.layer == ShadowCache.Layer) mine[k].gameObject.layer = 0;
                    }
                    made.Add(copy);
                }
                door.gameObject.SetActive(was);
                foreach (var copy in made)
                {
                    copy.SetActive(true);
                    if (VisualStyles.Config != null && VisualStyles.Config.Shapes != null) ShapeMaps.Tag(copy, VisualStyles.Config.Shapes); // (the renderer's number is not copied)
                }
                string kind = $"{door.name.Split('(')[0].Trim()} [{string.Join(",", parts.Select(r => r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null ? f.sharedMesh.name : r.name).Distinct().Take(4))}]";
                Log($"props: {kind}: {parts.Count} renderers, {subs} submeshes, {mats} materials, {tris} triangles a door");
                yield return Measure(kind);
                foreach (var copy in made) Object.Destroy(copy);
                yield return null;
            }

            foreach (var r in renderers) if (r != null) r.enabled = true;
            foreach (var x in lights) if (x != null) x.enabled = true;
            foreach (var x in lamps) if (x != null) x.enabled = true;
            Log("props: done");
        }
    }
}
