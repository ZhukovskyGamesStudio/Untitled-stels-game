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
    /// "-housekind" — the house (a hospital; "asis": the run's own first one).
    /// "-crawls n" — n crawl ways between a dark room and a room with fixtures, from the dark side, the room behind lit;
    /// "-corridors n" — the n longest corridors as the house has them, from each end: along the ceiling, and level. "-only id" — that room alone. "-lampstate" — with each view, how the lamps of
    /// the rooms around the eye are lit (drawn by a Light, with a shadow map or without, carried by the room's solved
    /// light, or dark) and what the probes carry on the floor just outside each side of the room.
    /// Step 3 of the render plan: "-show 3" shows the light through the doorways alone in the second pass; "-doors n" — n
    /// doorways between a dark room and a room with fixtures, seen from the dark side with the room behind lit: the door
    /// shut, then open; "-movers n" — in the n rooms lit by the fewest fixtures a guard stood by one, for its shadow.
    /// Before every view it waits for the rooms baked anew as lamps were forced or let go, and tells how the frames went
    /// meanwhile (maps, frames, the longest frame); "-rebakerays n" — the rays a frame they are given ("all": a room at once).
    /// With every view: how often the lamps changed while it was timed (their state, what they show), the rooms baked
    /// anew and the frame events (shadow cache faces drawn, lamps in and out of the budget, probe faces). "-profile" — and
    /// where the frame went: the main thread's work and its biggest markers, the game's own scripts, the card's time by
    /// render pass (<see cref="GpuPassTimes"/>), what was drawn, the longest frames over 30 ms; reading the markers costs
    /// main thread time and timing the passes some of the card's — the plain timings are a run without it; "-profile all" —
    /// the markers summed over every thread instead (the render thread's and the jobs' work), and the lights drawn.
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
            bool asLoaded = Arg("-housekind") == "asis";
            if (asLoaded) before = null; // (the run's own first house: what a player who starts this seed walks into)
            else GameManager.Instance.StartHouseServer(kind);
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
            if (DevFlags.LampBake >= 5) Log($"lampbake: one light path {(LampBake.OnePathNow ? $"on, {LampFixtures.Count} fixtures in the list" : "OFF - the fixtures are engine lights")}");
            if (LampBake.Ready)
            {
                var b = LampBake.Last;
                Log($"lampbake: map {b.Size.x} x {b.Size.y} x {b.Size.z} points at {b.Cell:0.###} m = {b.Points / 1e6:0.0} M points, {b.Megabytes:0} MB; {b.Instances} submeshes of {b.Triangles} triangles cast; "
                    + $"{b.Fixtures} fixtures in {b.Rooms} rooms; casters gathered and their structure built in {b.GatherMs:0} ms, baked in {b.BakeMs:0} ms over {b.Frames} frames");
                Log($"lampbake: {b.Refused} submeshes of {b.RefusedMeshes} meshes cast nothing (a compute shader cannot read them){(b.RefusedNames != null && b.RefusedNames.Length > 0 ? ": " + string.Join(", ", b.RefusedNames) : "")}");
            }
            bool show = Arg("-show") != null && LampBake.Ready;
            float showAs = float.TryParse(Arg("-show"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sv) && sv >= 1f ? sv : 1f;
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
            bool deep = Arg("-profile") != null;
            // (-profile all: the markers summed over every thread — the render thread's and the jobs' work, of which the main
            // thread's own list says nothing)
            bool everyThread = Arg("-profile") == "all";
            using var profile = new PerfProfile(markers: deep, mainThread: deep && !everyThread) { SpikeMs = 30f };
            using var card = deep ? new GpuPassTimes() : null;
            if (deep) Log($"lampbake: profile — {card.Count} passes of the card read (the card can be timed: {SystemInfo.supportsGpuRecorder})");

            // (the shots of the share are a pass of their own, after every picture: a room takes its reflection picture
            // as the eye stands in it, the debug view with the rest, and its gloss then mirrored a white room in the views after)
            // (rooms baked anew as lamps were forced or let go — a part a frame: waits for the last of them and tells how the
            // frames went meanwhile, the hitch a room baked in one frame was)
            IEnumerator Anewed(string what)
            {
                int maps0 = LampBake.Rebakes, frames = 0;
                long rays0 = LampBake.AnewRays, points0 = LampBake.AnewPoints;
                float longest = 0f, sum = 0f, t0 = Time.realtimeSinceStartup;
                // (a forced lamp shows it on its next frame, the bake weighs it the frame after: four frames at the least)
                while ((frames < 4 || LampBake.Pending > 0) && Time.realtimeSinceStartup - t0 < 60f)
                {
                    yield return null;
                    float ms = Time.unscaledDeltaTime * 1000f;
                    frames++;
                    sum += ms;
                    longest = Mathf.Max(longest, ms);
                }
                if (LampBake.Rebakes == maps0 && LampBake.Pending == 0) yield break;
                Log($"lampbake: {what} baked anew: {LampBake.Rebakes - maps0} maps of {(LampBake.AnewRays - rays0) / 1e6:0.0}M rays in boxes of {(LampBake.AnewPoints - points0) / 1e6:0.0}M points over {frames} frames in {Time.realtimeSinceStartup - t0:0.00} s, "
                    + $"longest frame {longest:0.0} ms, mean {sum / Mathf.Max(1, frames):0.0} ms{(LampBake.Pending > 0 ? $" - {LampBake.Pending} still wait" : "")}");
            }

            IEnumerator View(PlanRoom r, string name, Vector3 from, Vector3 to, bool share)
            {
                LookFrom(from, to);
                yield return Anewed($"room {r.Id} [{name}]");
                if (share)
                {
                    yield return new WaitForSeconds(1.5f); // (the picture settles)
                    yield return Shot($"room{r.Id}_{name}_share");
                    yield break;
                }
                yield return new WaitForSeconds(2.5f); // (the budget re-sorts the lamps every 0.2 s; the picture settles)
                int state0 = RoomLight.StateVersion, shown0 = RoomLight.ShownVersion, rebakes0 = LampBake.Rebakes, spikes0 = profile.Spikes.Count;
                FrameEvents.ClearTotals();
                if (deep)
                {
                    profile.ClearTop();
                    profile.Tag = $"room{r.Id}_{name}";
                    card.TakeNew();
                    card.Begin();
                }
                profile.Begin();
                for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) { profile.Sample(); card?.Sample(); yield return null; }
                Log($"lampbake: room {r.Id} {r.Type} floor {r.Floor}, {r.Area:0} m2 [{name}] {string.Join(", ", profile.Summary().Split(", ").Take(3))}");
                Log($"lampbake: room {r.Id} [{name}] over {profile.Frames} frames the lamps' state changed {RoomLight.StateVersion - state0} times, what they show {RoomLight.ShownVersion - shown0}, "
                    + $"{LampBake.Rebakes - rebakes0} rooms baked anew; events: {FrameEvents.Totals()}");
                if (deep)
                {
                    if (!everyThread) Log($"lampbake: room {r.Id} [{name}] {profile.Work()}"); // (the main thread's list alone times its work and names the scripts)
                    Log($"lampbake: room {r.Id} [{name}] {(everyThread ? "every thread" : "main thread")}: {string.Join("; ", profile.Top(everyThread ? 60 : 36))}");
                    if (!everyThread) Log($"lampbake: room {r.Id} [{name}] scripts: {string.Join("; ", profile.Scripts(0.03f))}");
                    Log($"lampbake: room {r.Id} [{name}] card: {string.Join("; ", card.Top(18, 0.05))}");
                    Log($"lampbake: room {r.Id} [{name}] drawn: {profile.Counts()}");
                    int lights = 0, shadowed = 0;
                    foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (light.enabled && light.gameObject.activeInHierarchy && light.cullingMask != 0) { lights++; if (light.shadows != LightShadows.None) shadowed++; }
                    Log($"lampbake: room {r.Id} [{name}] lights: {lights} on, {shadowed} with shadows");
                    // (each starts with its length, "41 ms [...")
                    foreach (var spike in profile.Spikes.Skip(spikes0).OrderByDescending(x => float.TryParse(x.Substring(0, Mathf.Max(0, x.IndexOf(' '))), out float ms) ? ms : 0f).Take(3))
                        Log($"lampbake: room {r.Id} [{name}] long frame {spike}");
                }
                yield return Shot($"room{r.Id}_{name}");
                if (lampsLog) LogLamps(l, r, name, from);
            }

            // (the rooms lit as the house has them, told once: a lamp released from being forced shows it a frame later)
            var litRooms = new System.Collections.Generic.HashSet<int>(RoomLight.All.Where(lamp => lamp != null && lamp.Output.maxColorComponent > 1e-4f).Select(lamp => lamp.Room));
            // (the fixtures each room burns as the house has it, before anything here forces one)
            var burning = RoomLight.All.Where(lamp => lamp != null && lamp.Output.maxColorComponent > 1e-4f).GroupBy(lamp => lamp.Room).ToDictionary(g => g.Key, g => g.ToList());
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
                Shader.SetGlobalFloat(ShowId, showAs);
                yield return Rooms(true);
                Shader.SetGlobalFloat(ShowId, 0f);
            }

            // The doorways: a dark room, the room behind its door forced lit — the door shut (nothing may come through a
            // leaf without glass), then open (the fan of light on the dark room's floor and walls).
            IEnumerator Doors(int most)
            {
                int done = 0;
                foreach (var door in AutoDoor.All.Where(d => d != null && d.Spot >= 0 && d.Spot < l.AutoDoors.Count).OrderBy(d => d.Spot).ToList())
                {
                    if (done >= most) break;
                    if (door.Locked || RoomSight.ShutState(DoorRules.Of(l, door.Spot).Kind) == RoomSight.Open) continue;
                    int opening = LampBakeDoors.OpeningAt(l.Plan, door.transform.position);
                    if (opening < 0) continue;
                    var wall = l.Plan.Walls[l.Plan.Openings[opening].Wall];
                    if (wall.RoomA < 0 || wall.RoomB < 0) continue;
                    int dark = !litRooms.Contains(wall.RoomA) ? wall.RoomA : !litRooms.Contains(wall.RoomB) ? wall.RoomB : -1;
                    if (dark < 0) continue;
                    int bright = dark == wall.RoomA ? wall.RoomB : wall.RoomA;
                    var room = l.Rooms.FirstOrDefault(r => r.Id == dark);
                    var lamps = RoomLight.All.Where(x => x != null && x.Room == bright && !x.Dead).ToList();
                    if (room == null || room.Levels != 1 || room.Area < 9f || lamps.Count == 0) continue;
                    var at = door.transform.position;
                    var inward = new Vector3(-wall.Dir.y, 0f, wall.Dir.x);
                    if (Vector3.Dot(new Vector3(room.Center.x - at.x, 0f, room.Center.z - at.z), inward) < 0f) inward = -inward;
                    var along = new Vector3(wall.Dir.x, 0f, wall.Dir.y);
                    var eye = new Vector3(at.x, room.Center.y, at.z) + inward * 2.8f + along * 0.9f;
                    if (l.RoomAt(eye)?.Id != dark) eye -= along * 1.8f;
                    if (l.RoomAt(eye)?.Id != dark) continue;
                    foreach (var lamp in lamps) lamp.Force(true);
                    if (!door.Shut) { GameManager.Instance.Doors.ToggleDoorServer(Me, door); yield return new WaitForSeconds(2f); }
                    LookFrom(eye, at + inward * 0.7f + Vector3.up * 0.3f);
                    yield return Anewed($"door {door.Spot}");
                    yield return new WaitForSeconds(2.5f);
                    profile.Begin();
                    for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                    Log($"lampbake: door {door.Spot} between dark room {dark} {room.Type} and lit room {bright} [shut {door.Shut}] {string.Join(", ", profile.Summary().Split(", ").Take(3))}");
                    yield return Shot($"door{door.Spot}_shut");
                    GameManager.Instance.Doors.ToggleDoorServer(Me, door);
                    yield return new WaitForSeconds(3f);
                    profile.Begin();
                    for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                    Log($"lampbake: door {door.Spot} [open {door.OpenAmount:0.00}] {string.Join(", ", profile.Summary().Split(", ").Take(3))}");
                    yield return Shot($"door{door.Spot}_open");
                    if (!door.Shut) GameManager.Instance.Doors.ToggleDoorServer(Me, door);
                    foreach (var lamp in lamps) lamp.Force(false);
                    yield return new WaitForSeconds(1f);
                    done++;
                }
                Log($"lampbake: {done} doorways shot");
            }
            // The crawl ways: a dark room, the room behind the grille forced lit — the light through the slats.
            IEnumerator Crawls(int most)
            {
                int done = 0;
                foreach (var d in l.Doorways.Where(x => x.Kind == EdgeType.Vent && x.RoomA >= 0 && x.RoomB >= 0).ToList())
                {
                    if (done >= most) break;
                    int dark = !litRooms.Contains(d.RoomA) ? d.RoomA : !litRooms.Contains(d.RoomB) ? d.RoomB : -1;
                    if (dark < 0) continue;
                    int bright = dark == d.RoomA ? d.RoomB : d.RoomA;
                    var lamps = RoomLight.All.Where(x => x != null && x.Room == bright && !x.Dead).ToList();
                    var room = l.Rooms.FirstOrDefault(r => r.Id == dark);
                    if (room == null || room.Levels != 1 || lamps.Count == 0) continue;
                    var inward = d.Rotation * Vector3.forward;
                    if (l.RoomAt(d.Position + inward * 0.6f + Vector3.up)?.Id != dark) inward = -inward;
                    var eye = d.Position + inward * 3f + Vector3.Cross(Vector3.up, inward) * 0.8f;
                    eye.y = room.Center.y;
                    if (l.RoomAt(eye)?.Id != dark) { eye = d.Position + inward * 2f; eye.y = room.Center.y; }
                    if (l.RoomAt(eye)?.Id != dark) continue;
                    foreach (var lamp in lamps) lamp.Force(true);
                    LookFrom(eye, d.Position + inward * 0.5f + Vector3.up * 0.7f);
                    yield return Anewed($"crawl way {l.Doorways.IndexOf(d)}");
                    yield return new WaitForSeconds(6f); // (the eye gets used to the dark)
                    Log($"lampbake: crawl way {l.Doorways.IndexOf(d)}{(d.High ? " (high)" : "")} between dark room {dark} {room.Type} and lit room {bright}");
                    yield return Shot($"crawl{l.Doorways.IndexOf(d)}");
                    foreach (var lamp in lamps) lamp.Force(false);
                    yield return new WaitForSeconds(1f);
                    done++;
                }
                Log($"lampbake: {done} crawl ways shot");
            }
            if (int.TryParse(Arg("-crawls"), out int crawls) && crawls > 0) yield return Crawls(Mathf.Min(crawls, 12));

            // The corridors: nothing forced, from both ends of the longest arm — the fixtures' rows, and the far room.
            IEnumerator Corridors(int most)
            {
                foreach (var r in l.Rooms.Where(x => x.Levels == 1 && x.Type is RoomType.Corridor or RoomType.Hall && x.Rects.Count > 0).OrderByDescending(x => x.Rects.Max(c => Mathf.Max(c.width, c.height))).ThenBy(x => x.Id).Take(most).ToList())
                {
                    var c = r.Rects.OrderByDescending(x => Mathf.Max(x.width, x.height)).First();
                    bool alongX = c.width >= c.height;
                    var mid = new Vector3(c.center.x * HousePlan.Res, r.Center.y, c.center.y * HousePlan.Res);
                    var half = (alongX ? Vector3.right * c.width : Vector3.forward * c.height) * (HousePlan.Res * 0.5f) - (alongX ? Vector3.right : Vector3.forward) * 0.8f;
                    foreach (int end in new[] { -1, 1 })
                    {
                        Vector3 from = mid + half * end, to = mid - half * end;
                        LookFrom(from, to + Vector3.up * 1.5f);
                        yield return Anewed($"corridor {r.Id}");
                        yield return new WaitForSeconds(6f);
                        yield return Shot($"corridor{r.Id}_{(end < 0 ? "a" : "b")}");
                        LookFrom(from, from + (to - from).normalized * 4f + Vector3.up * 2.6f);
                        yield return new WaitForSeconds(1.5f);
                        yield return Shot($"corridor{r.Id}_{(end < 0 ? "a" : "b")}_ceiling");
                    }
                }
            }
            if (int.TryParse(Arg("-corridors"), out int corridors) && corridors > 0) yield return Corridors(Mathf.Min(corridors, 12));

            if (int.TryParse(Arg("-doors"), out int doors) && doors > 0) yield return Doors(Mathf.Min(doors, 12));

            // What moves: in the rooms the house lights with the fewest fixtures (one, where it has such rooms — an
            // unpowered room's panels are dead and cannot be lit), a guard (switched off, as every robot here) a step
            // from under a burning fixture — its shadow on the floor: by the fixture's own map of what moves, by the
            // bodies' capsules, or by the lamp's shadow map.
            IEnumerator Movers(int most)
            {
                int done = 0, dark = 0, bare = 0, tight = 0;
                foreach (var r in l.Rooms.Where(x => x.Levels == 1 && x.Area >= 12f && burning.ContainsKey(x.Id)).OrderBy(x => burning[x.Id].Count).ThenByDescending(x => x.Area).ThenBy(x => x.Id).ToList())
                {
                    if (done >= most) break;
                    dark++;
                    var lamp = burning[r.Id].FirstOrDefault(x => x != null && !x.Dead && !x.Carried && x.Lamp != null);
                    if (lamp == null) { bare++; continue; }
                    float floor = LevelLayout.FloorY(r.Floor);
                    var under = lamp.transform.position;
                    // (the guard a step from under the fixture; the eye beyond it, off to one side: the shadow falls toward it)
                    Vector3 feet = default, eye = default;
                    bool stands = false;
                    foreach (var step in new[] { new Vector2(0.9f, 0.5f), new Vector2(-0.9f, -0.5f), new Vector2(-0.5f, 0.9f), new Vector2(0.5f, -0.9f) })
                    {
                        feet = new Vector3(under.x + step.x, floor, under.z + step.y);
                        if (l.RoomAt(feet + Vector3.up * 0.3f)?.Id != r.Id) continue;
                        var away = new Vector3(step.x, 0f, step.y).normalized;
                        foreach (float turn in new[] { 40f, -40f, 80f, -80f, 120f, -120f })
                        {
                            eye = new Vector3(feet.x, r.Center.y + 0.2f, feet.z) + Quaternion.Euler(0f, turn, 0f) * away * 2.3f;
                            stands = l.RoomAt(eye)?.Id == r.Id;
                            if (stands) break;
                        }
                        if (stands) break;
                    }
                    if (!stands) { tight++; continue; }
                    lamp.Force(true);
                    GameManager.Instance.SpawnRobotServer(RobotKind.Guard, feet, Quaternion.LookRotation(Vector3.forward));
                    LookFrom(eye, feet + Vector3.up * 0.5f);
                    yield return Anewed($"room {r.Id} [mover]");
                    yield return new WaitForSeconds(3f);
                    profile.Begin();
                    for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                    Log($"lampbake: room {r.Id} {r.Type} [mover, {burning[r.Id].Count} fixtures burn] maps {MoverShadows.Tiles} of {MoverShadows.Renderers} renderers, {string.Join(", ", profile.Summary().Split(", ").Take(3))}");
                    yield return Shot($"room{r.Id}_mover");
                    lamp.Force(false);
                    done++;
                }
                Log($"lampbake: {done} movers shot ({dark} rooms tried: {bare} with no burning fixture of its own light, {tight} with no place for the guard and the eye)");
            }
            if (int.TryParse(Arg("-movers"), out int movers) && movers > 0) yield return Movers(Mathf.Min(movers, 12));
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
