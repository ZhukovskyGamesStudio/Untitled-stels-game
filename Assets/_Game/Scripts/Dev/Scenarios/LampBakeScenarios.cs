using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using static Stealth.Dev.DevAutomation;

namespace Stealth.Dev
{
    /// <summary>
    /// The scenario "lampbake" (2026-12-24): the house's baked lamp shadows (<see cref="LampBake"/>, the switch -lampbake)
    /// against the game without them — run it twice on the same seed and house kind, once with the switch and once
    /// without, and compare the shots of the same name and the frame times of the same view. In the biggest rooms and
    /// the longest corridor: the room as the game lit it, then with every fixture burning, from two corners; each view's
    /// frame time over three seconds. With the bake on it logs what was baked (points, megabytes, what cast, what could
    /// not, how long) and, with "-show", adds shots of the share each surface reads (a second pass, after the pictures). "-rooms n" — how many rooms (6).
    /// "-housekind" — the house (a hospital). "-only id" — that room alone. "-lampstate" — with each view, how the lamps of
    /// the rooms around the eye are lit (drawn by a Light, with a shadow map or without, carried by the room's solved
    /// light, or dark) and what the probes carry on the floor just outside each side of the room.
    /// Rendering and timing only; nothing is kept.
    /// </summary>
    public sealed class LampBakeScenarios : DevScenarioSet
    {
        internal LampBakeScenarios(DevAutomation owner) : base(owner) { }

        static readonly int ShowId = Shader.PropertyToID("_LampBakeShow");

        internal IEnumerator LampBakeScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            var kind = Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Hospital;
            yield return new WaitForSeconds(6f);
            var before = ActiveLevel.Layout;
            GameManager.Instance.StartHouseServer(kind);
            float t0 = Time.realtimeSinceStartup;
            while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            t0 = Time.realtimeSinceStartup;
            // (the props and the decor are merged in budgeted steps after the house stands, its light is solved off the main thread, its lamp shadows baked a box a frame)
            while (!(ActiveLevel.Ready && PropBatches.Complete && ActiveLevel.Layout != null && RoomGIField.LightReady(ActiveLevel.Layout.Seed)) && Time.realtimeSinceStartup - t0 < 150f) yield return null;
            yield return new WaitForSeconds(6f); // (the pictures taken at load)
            var l = ActiveLevel.Layout;
            if (l == null) { Log("lampbake: FAILED - no house"); yield break; }
            Log($"lampbake: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, smoothing {GameSettings.Smoothing}, house seed {l.Seed} ({l.PlanKind}), {l.Rooms.Count} rooms");
            Log($"lampbake: switch {DevFlags.LampBake} (in this build: {LampBake.Compiled}), map ready {LampBake.Ready}{(LampBake.Failure != null ? $", FAILED: {LampBake.Failure}" : "")}; "
                + $"lamp shadow maps {(DevFlags.NoLampShadows ? "off" : "on")}, static batching {(MeshBatcher.RawBuffers ? "off" : "on")}");
            if (LampBake.Ready)
            {
                var b = LampBake.Last;
                Log($"lampbake: map {b.Size.x} x {b.Size.y} x {b.Size.z} points at {b.Cell:0.###} m = {b.Points / 1e6:0.0} M points, {b.Megabytes:0} MB; {b.Instances} submeshes of {b.Triangles} triangles cast; "
                    + $"{b.Fixtures} fixtures in {b.Rooms} rooms; casters gathered and their structure built in {b.GatherMs:0} ms, baked in {b.BakeMs:0} ms over {b.Frames} frames");
                Log($"lampbake: {b.Refused} submeshes of {b.RefusedMeshes} meshes cast nothing (a compute shader cannot read them){(b.RefusedNames != null && b.RefusedNames.Length > 0 ? ": " + string.Join(", ", b.RefusedNames) : "")}");
            }
            bool show = Arg("-show") != null && LampBake.Ready;
            int count = int.TryParse(Arg("-rooms"), out int n) ? Mathf.Clamp(n, 1, 40) : 6;
            var rooms = l.Rooms.Where(r => r.Levels == 1 && r.Type != RoomType.Corridor).OrderByDescending(r => r.Area).ThenBy(r => r.Id).Take(count).ToList();
            var corridor = l.Rooms.Where(r => r.Levels == 1 && r.Type == RoomType.Corridor).OrderByDescending(r => Mathf.Max(r.Bounds.width, r.Bounds.height)).ThenBy(r => r.Id).FirstOrDefault();
            if (corridor != null) rooms.Add(corridor);
            if (int.TryParse(Arg("-only"), out int only))
            {
                rooms = l.Rooms.Where(r => r.Id == only).ToList();
                if (rooms.Count == 0) Log($"lampbake: the house has no room {only}");
            }
            bool lampsLog = Arg("-lampstate") != null;
            using var profile = new PerfProfile(markers: false) { SpikeMs = 30f };

            // (the shots of the share are a pass of their own, after every picture: a room takes its reflection picture
            // as the eye stands in it, the debug view with the rest, and its gloss then mirrored a white room in the views after)
            IEnumerator View(PlanRoom r, string name, Vector3 from, Vector3 to, bool share)
            {
                LookFrom(from, to);
                if (share)
                {
                    yield return new WaitForSeconds(1.5f); // (a room baked anew as its lamps were forced)
                    yield return Shot($"room{r.Id}_{name}_share");
                    yield break;
                }
                yield return new WaitForSeconds(2.5f); // (the budget re-sorts the lamps every 0.2 s, a room baked anew takes a frame; the picture settles)
                profile.Begin();
                for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                Log($"lampbake: room {r.Id} {r.Type} floor {r.Floor}, {r.Area:0} m2 [{name}] {string.Join(", ", profile.Summary().Split(", ").Take(3))}");
                yield return Shot($"room{r.Id}_{name}");
                if (lampsLog) LogLamps(l, r, name, from);
            }

            // (the rooms lit as the house has them, told once: a lamp released from being forced shows it a frame later)
            var litRooms = new System.Collections.Generic.HashSet<int>(RoomLight.All.Where(lamp => lamp != null && lamp.Output.maxColorComponent > 1e-4f).Select(lamp => lamp.Room));
            IEnumerator Rooms(bool share)
            {
                foreach (var r in rooms)
                {
                    var box = r.Bounds;
                    float y = r.Center.y;
                    float inX = Mathf.Min(0.8f, box.width * 0.25f), inZ = Mathf.Min(0.8f, box.height * 0.25f);
                    Vector3 a = new(box.xMin + inX, y, box.yMin + inZ), b = new(box.xMax - inX, y, box.yMax - inZ);
                    if (litRooms.Contains(r.Id)) yield return View(r, "asis", a, new Vector3(box.xMax, y + 0.9f, box.yMax), share);
                    foreach (var lamp in RoomLight.All)
                        if (lamp != null && lamp.Room == r.Id) lamp.Force(true);
                    yield return View(r, "whole_a", a, new Vector3(box.xMax, y + 0.9f, box.yMax), share);
                    yield return View(r, "whole_b", b, new Vector3(box.xMin, y + 0.3f, box.yMin), share);
                    foreach (var lamp in RoomLight.All)
                        if (lamp != null && lamp.Room == r.Id) lamp.Force(false);
                }
            }

            yield return Rooms(false);
            if (show)
            {
                Shader.SetGlobalFloat(ShowId, 1f);
                yield return Rooms(true);
                Shader.SetGlobalFloat(ShowId, 0f);
            }
            Log($"lampbake: {LampBake.Rebakes} rooms were baked anew as their lamps changed");
            Log("lampbake: done");
        }

        /// <summary>
        /// How the lamps of each room with a lamp within 16 m of where the eye stands are lit now (all of the room's lamps),
        /// and the light the probes carry on the floor 1.5 m outside the middle of each side of the room looked at and at
        /// its box's middle (the whole and, of it, the fixtures' straight light).
        /// </summary>
        void LogLamps(LevelLayout l, PlanRoom looked, string name, Vector3 from)
        {
            var near = new System.Collections.Generic.HashSet<int>(RoomLight.All.Where(x => x != null && (x.transform.position - from).sqrMagnitude < 16f * 16f).Select(x => x.Room));
            foreach (var group in RoomLight.All.Where(x => x != null && x.Lamp != null && near.Contains(x.Room)).GroupBy(x => x.Room).OrderBy(g => g.Key))
            {
                var room = l.Rooms.FirstOrDefault(r => r.Id == group.Key);
                var lamps = group.ToList();
                var burning = lamps.Where(x => x.Output.maxColorComponent > 1e-4f).ToList();
                int drawn = burning.Count(x => x.Lamp.enabled && x.Lamp.cullingMask != 0);
                int mapped = burning.Count(x => x.Lamp.enabled && x.Lamp.cullingMask != 0 && x.Lamp.shadows != LightShadows.None);
                var colour = burning.Count > 0 ? burning[0].Output : Color.black;
                Log($"lampbake: [{name}] lamps of room {group.Key} {room?.Type}: {lamps.Count}, burning {burning.Count}, drawn by a Light {drawn} ({mapped} with a shadow map), "
                    + $"carried {burning.Count(x => x.CarriedNow)} ({burning.Count(x => x.Carried)} always), neither {burning.Count(x => !x.CarriedNow && !(x.Lamp.enabled && x.Lamp.cullingMask != 0))}; "
                    + $"the first burns ({colour.r:0.00}, {colour.g:0.00}, {colour.b:0.00})");
            }
            var box = looked.Bounds;
            float y = looked.Center.y;
            var outside = new[]
            {
                new Vector3(box.xMin - 1.5f, y, box.center.y), new Vector3(box.xMax + 1.5f, y, box.center.y),
                new Vector3(box.center.x, y, box.yMin - 1.5f), new Vector3(box.center.x, y, box.yMax + 1.5f), new Vector3(box.center.x, y, box.center.y),
            };
            foreach (var p in outside)
            {
                var at = l.RoomAt(p + Vector3.up * 0.3f);
                if (at == null || !RoomGIField.LightAt(p, Vector3.up, out var total, out var direct)) continue;
                Log($"lampbake: [{name}] the probes on the floor at ({p.x:0.0}, {p.y:0.00}, {p.z:0.0}), room {at.Id} {at.Type}: whole ({total.x:0.000}, {total.y:0.000}, {total.z:0.000}), "
                    + $"of it straight from fixtures ({direct.x:0.000}, {direct.y:0.000}, {direct.z:0.000})");
            }
        }
    }
}
