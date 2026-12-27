using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Stealth.Dev.DevAutomation;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// The scenario "faults" (2026-12-24): four faults of the picture named in play, each shown so that it can be judged
    /// and its fix checked — the gas cloud's cost in the frame, a mirror in a room whose light is off, the floor's screen
    /// reflections under each smoothing, glass over frames that follow each other. "-part gas,mirrors,ssr,glass,lift,places,panes" picks
    /// them (gas to glass by default), "-housekind" the house (a hospital). Rendering and timing only; nothing is kept.
    /// </summary>
    public sealed class FaultsScenarios : DevScenarioSet
    {
        internal FaultsScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator FaultsScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            var kind = Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Hospital;
            var parts = (Arg("-part") ?? "gas,mirrors,ssr,glass").Split(',');
            yield return new WaitForSeconds(6f);
            var before = ActiveLevel.Layout;
            GameManager.Instance.StartHouseServer(kind);
            float t0 = Time.realtimeSinceStartup;
            while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            // (the props and the decor are merged in budgeted steps after the house stands, its light is solved off the main thread)
            t0 = Time.realtimeSinceStartup;
            while (!(ActiveLevel.Ready && PropBatches.Complete && ActiveLevel.Layout != null && RoomGIField.LightReady(ActiveLevel.Layout.Seed)) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
            yield return new WaitForSeconds(6f);
            Log($"faults: house ready {ActiveLevel.Ready}, props merged {PropBatches.Complete}, after {Time.realtimeSinceStartup - t0:0} s");
            Log($"faults: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, smoothing {GameSettings.Smoothing}, house {kind} seed {ActiveLevel.Layout?.Seed}");
            if (parts.Contains("gas")) yield return Gas();
            if (parts.Contains("mirrors")) yield return MirrorsUnlit();
            if (parts.Contains("ssr")) yield return FloorReflections();
            if (parts.Contains("glass")) yield return Glass();
            if (parts.Contains("lift")) yield return LiftFloor();
            if (parts.Contains("places")) yield return Places();
            if (parts.Contains("panes")) yield return Panes();
            Log("faults: done");
        }

        static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>What a room's ceiling lamps give now, summed (as the rooms' reflection pictures count it).</summary>
        static float Lamps(int room)
        {
            float sum = 0f;
            foreach (var lamp in RoomLight.All)
                if (lamp != null && lamp.Room == room) sum += Luma(lamp.Output);
            return sum;
        }

        /// <summary>The room's switch is flipped until its lamps burn (or do not); false if they would not.</summary>
        IEnumerator Light(PlanRoom room, bool on, Action<bool> done = null)
        {
            for (int tries = 0; tries < 2 && (Lamps(room.Id) > 0.001f) != on; tries++)
            {
                if (Me.IsServer) GameManager.Instance?.Features.SwitchLightsServer(room.Id);
                yield return new WaitForSeconds(1.2f);
            }
            done?.Invoke((Lamps(room.Id) > 0.001f) == on);
        }

        /// <summary>Every ceiling lamp of the room burns as its switch would light it (a dim or partly lit room whole); false — as the game has it again.</summary>
        static void Whole(PlanRoom room, bool on)
        {
            foreach (var lamp in RoomLight.All)
                if (lamp != null && lamp.Room == room.Id) lamp.Force(on);
        }

        // ---- a lift's floor (2026-12-27) ----

        /// <summary>What the lifts' floors are and how bright they are drawn, with one part of their light changed at a time.</summary>
        IEnumerator LiftFloor()
        {
            float t0 = Time.realtimeSinceStartup;
            while (!LampBake.Settled(ActiveLevel.Layout.Seed) && Time.realtimeSinceStartup - t0 < 240f) yield return null;
            foreach (var cab in LiftCab.All)
            {
                var feet = cab.Middle - Vector3.up * (cab.Half.y - 0.05f);
                var corner = cab.Car.right * (cab.Half.x - 0.45f) + cab.Car.forward * (cab.Half.z - 0.45f);
                LookFrom(feet + corner, feet - corner * 0.3f);
                yield return new WaitForSeconds(2.5f);
                var floor = cab.Car.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name.StartsWith("Floor", StringComparison.Ordinal) && r.GetComponent<LiftButton>() == null);
                if (floor == null) { Log("faults lift: no floor"); continue; }
                var m = floor.sharedMaterial;
                var light = Shader.GetGlobalVectorArray("_LiftCabLight");
                Log($"faults lift {cab.Lift}: floor {m.name} ({m.shader.name}) colour {(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : default)}, bounds {floor.bounds}, cab {cab.Middle} half {cab.Half}, cabs {Shader.GetGlobalFloat("_LiftCabCount")}, light up {string.Join(" ", light.Where((_, i) => i % 6 == 2))}, room {ActiveLevel.Layout.RoomAt(feet + Vector3.up)?.Id ?? -1}, grid {Shader.GetGlobalVector("_RoomGIGrid")}, bake {Shader.GetGlobalFloat("_LampBake")}, rects {Shader.GetGlobalFloat("_StealthRectCount")}");
                IEnumerator Read(string name, Action set)
                {
                    void Before(ScriptableRenderContext _, Camera __) => set?.Invoke();
                    RenderPipelineManager.beginCameraRendering += Before;
                    yield return new WaitForSeconds(0.6f);
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    RenderPipelineManager.beginCameraRendering -= Before;
                    var px = shot.GetPixels(shot.width * 4 / 10, shot.height * 45 / 100, shot.width / 20, shot.height / 20);
                    Object.Destroy(shot);
                    Log($"faults lift {cab.Lift}: [{name}] {px.Average(Luma) * 255f:0.0}");
                }
                yield return Shot($"lift{cab.Lift}_look");
                yield return Read("as it is", null);
                var grid = Shader.GetGlobalVector("_RoomGIGrid");
                yield return Read("no rooms' light grid", () => Shader.SetGlobalVector("_RoomGIGrid", new Vector4(grid.x, grid.y, 0f, grid.w)));
                Shader.SetGlobalVector("_RoomGIGrid", grid);
                yield return Shot($"lift{cab.Lift}_back");
                yield return Read("no bake", () => Shader.SetGlobalFloat("_LampBake", 0f));
                yield return Read("no bake, no rects", () => { Shader.SetGlobalFloat("_LampBake", 0f); Shader.SetGlobalFloat("_StealthRectsOff", 1f); });
                LampBake.Shown = LampBake.Shown; // (binds what is baked again)
                Shader.SetGlobalFloat("_StealthRectsOff", 0f);
                yield return Read("the cab's light at 9.5", () => { var a = Shader.GetGlobalVectorArray("_LiftCabLight"); for (int i = 0; i < a.Length; i++) if (a[i].x < 9f) a[i] = new Vector4(9.5f, 9.5f, 9.5f, a[i].w); Shader.SetGlobalVectorArray("_LiftCabLight", a); });
                yield return Read("as it is again", null);
            }
        }

        // ---- places named in play (2026-12-26) ----

        /// <summary>
        /// Each hatch shut and open from several distances (with the frame's time), a lift's cab inside, a glass-fronted
        /// fridge, a ward's window aslant, a corridor's window with its lamps on and off.
        /// </summary>
        IEnumerator Places()
        {
            var l = ActiveLevel.Layout;
            float t0 = Time.realtimeSinceStartup;
            while (!LampBake.Settled(l.Seed) && Time.realtimeSinceStartup - t0 < 240f) yield return null;
            Log($"faults places: the bake {(LampBake.Wanted ? "on" : "off")}, settled after {Time.realtimeSinceStartup - t0:0} s, {LiftCab.All.Count} lifts");

            var opened = GameManager.Instance.OpenedKeys;
            foreach (var hatch in Object.FindObjectsByType<ShaftHatch>())
            {
                if (hatch.Key == OpenKeys.ConspiracyShaft) continue;
                var middle = hatch.transform.position;
                string name = hatch.Exit ? "exit" : "entry";
                foreach (float far in new[] { 1.8f, 3.2f, 4.6f, 7f, 10f })
                {
                    if (!Clear(middle, far, out var stand)) { Log($"faults places: hatch {name}: no clear {far:0.0} m"); continue; }
                    foreach (bool open in new[] { false, true })
                    {
                        if (open && !opened.Contains(hatch.Key)) opened.Add(hatch.Key);
                        if (!open) opened.Remove(hatch.Key);
                        LookFrom(stand, middle);
                        yield return new WaitForSeconds(3f);
                        float from = Time.realtimeSinceStartup;
                        for (int i = 0; i < 120; i++) yield return null;
                        Log($"faults places: hatch {name} {far:0.0} m {(open ? "open" : "shut")}: {(Time.realtimeSinceStartup - from) / 120f * 1000f:0.0} ms a frame, underground drawn {RoomCulling.BelowShown}");
                        yield return Shot($"hatch_{name}_{far:0.0}_{(open ? "open" : "shut")}");
                    }
                }
                opened.Remove(hatch.Key);
            }

            foreach (var cab in LiftCab.All)
            {
                var feet = cab.Middle - Vector3.up * (cab.Half.y - 0.05f);
                var corner = cab.Car.right * (cab.Half.x - 0.45f) + cab.Car.forward * (cab.Half.z - 0.45f);
                LookFrom(feet + corner, feet - corner);
                yield return new WaitForSeconds(2.5f);
                yield return Shot($"lift{cab.Lift}_floor");
                LookFrom(feet + corner, feet - corner + Vector3.up * (cab.Half.y * 2f));
                yield return new WaitForSeconds(1.5f);
                yield return Shot($"lift{cab.Lift}_ceiling");
            }

            int shown = 0;
            foreach (var fridge in Object.FindObjectsByType<Transform>().Where(t => t.name.StartsWith("MedFridge", StringComparison.Ordinal) && t.parent != null && !t.parent.name.StartsWith("MedFridge", StringComparison.Ordinal)))
            {
                var room = l.RoomAt(fridge.position + Vector3.up);
                if (room == null || shown >= 3) continue;
                Whole(room, true);
                var target = fridge.position + Vector3.up * 1.1f;
                var pose = ViewPoint(target, 1.7f);
                var aside = Vector3.Cross(Vector3.up, pose.rotation * Vector3.forward).normalized * 0.6f;
                LookFrom(pose.position + aside, target);
                yield return new WaitForSeconds(3f);
                Log($"faults places: fridge {shown} in room {room.Id} {room.Type}");
                yield return Shot($"fridge{shown}_{room.Type}");
                LookFrom(room.Center + Vector3.up * 0.05f, room.Center + Flat(room.Center - target) + Vector3.up * 1.2f); // (what stands opposite: what the door should mirror)
                yield return new WaitForSeconds(2f);
                yield return Shot($"fridge{shown++}_opposite");
                Whole(room, false);
            }

            var moon = Object.FindObjectsByType<Light>().Where(x => x.type == LightType.Directional && x.isActiveAndEnabled).OrderByDescending(x => x.intensity).FirstOrDefault();
            // (Moonlit: any room, where no corridor of this house has the moon in it)
            foreach (string type in new[] { "Ward", "Corridor", "Moonlit" })
            {
                int n = 0, away = 0, narrow = 0, shut = 0;
                string by = "";
                foreach (var cut in LevelGeometry.WindowCuts(l))
                {
                    if (n >= 3) break;
                    var way = Quaternion.Euler(0f, cut.yaw, 0f) * Vector3.forward;
                    var at = cut.pos;
                    at.y = LevelLayout.FloorY(Mathf.FloorToInt((cut.pos.y + 0.1f) / LevelMetrics.FloorHeight));
                    var room = l.RoomAt(at + way * 0.8f + Vector3.up);
                    if (room == null) { way = -way; room = l.RoomAt(at + way * 0.8f + Vector3.up); }
                    if (room == null || type != "Moonlit" && room.Type.ToString() != type || n > 0 && room.Id == s_LastWindowRoom) continue;
                    // (all but the wards': one the moon does shine through, down to the floor)
                    var spot = at + way * 1.2f;
                    if (type != "Ward")
                    {
                        if (moon == null) break;
                        var falls = moon.transform.forward;
                        var pane = at + Vector3.up * 1.5f;
                        if (falls.y > -0.1f || Vector3.Dot(falls, way) < 0.1f) { away++; continue; }
                        spot = pane + falls * (1.5f / -falls.y);
                        if (l.RoomAt(spot + Vector3.up) != room) { narrow++; continue; }
                        if (Physics.Raycast(pane - way * 0.6f, -falls, out var stop, 80f, LevelMetrics.SolidMask & ~LevelMetrics.PlayersMask, QueryTriggerInteraction.Ignore)) { shut++; by = stop.collider.name; continue; }
                    }
                    s_LastWindowRoom = room.Id;
                    var side = Vector3.Cross(Vector3.up, way);
                    var stand = at + way * 1.6f + side * 1.2f + Vector3.up * 0.05f;
                    if (l.RoomAt(stand + Vector3.up) != room) stand = at + way * 1.6f - side * 1.2f + Vector3.up * 0.05f;
                    if (l.RoomAt(stand + Vector3.up) != room) continue;
                    foreach (bool lit in new[] { true, false })
                    {
                        yield return Light(room, lit);
                        Whole(room, lit);
                        LookFrom(stand, at + Vector3.up * 1.4f);
                        yield return new WaitForSeconds(5f); // (the eye and the moon settle)
                        yield return Shot($"window_{type}{n}_{(lit ? "lit" : "dark")}");
                        LookFrom(stand, type != "Ward" ? spot : at + way * 1.2f - (stand - at - way * 1.6f) * 0.5f); // (the floor the moon falls on)
                        yield return new WaitForSeconds(1.5f);
                        yield return Shot($"window_{type}{n}_{(lit ? "lit" : "dark")}_floor");
                        Log($"faults places: window {type}{n} room {room.Id} {(lit ? "lit" : "dark")}: lamps {Lamps(room.Id):0.0}, moon {(moon != null ? moon.intensity : 0f):0.000}");
                    }
                    n++;
                }
                Log($"faults places: {n} windows of {type}; moon {(moon != null ? moon.transform.forward.ToString("0.00") : "none")}, passed by: {away} away from it, {narrow} where it falls outside the room, {shut} behind something ({by})");
            }
        }

        static int s_LastWindowRoom = -1;

        /// <summary>A place to stand this far from a point on the floor with nothing solid between the eye and it.</summary>
        static bool Clear(Vector3 middle, float far, out Vector3 stand)
        {
            for (int k = 0; k < 24; k++)
            {
                stand = middle + Quaternion.Euler(0f, 15f * k, 0f) * Vector3.forward * far;
                stand.y = middle.y + 0.05f;
                if (ActiveLevel.Layout.RoomAt(stand + Vector3.up) == null) continue;
                if (Physics.CheckSphere(stand + Vector3.up * 0.9f, 0.4f, LevelMetrics.SolidMask & ~LevelMetrics.PlayersMask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Linecast(stand + Vector3.up * 1.6f, middle + Vector3.up * 0.9f, LevelMetrics.SolidMask & ~LevelMetrics.PlayersMask, QueryTriggerInteraction.Ignore)) return true;
            }
            stand = middle;
            return false;
        }

        // ---- the gas cloud ----

        /// <summary>
        /// The exterminator's cloud at the player's feet in the biggest room of the ground floor, fully lit: the frame
        /// before it, in it, without lamp shadows, with an unlit material, from the room's corner, and with a third of
        /// its puffs. (The patch itself costs the picture nothing: on the player it is sounds and a HUD mark.)
        /// </summary>
        IEnumerator Gas()
        {
            var l = ActiveLevel.Layout;
            var room = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1 && r.Type != RoomType.Corridor).OrderByDescending(r => r.Area).FirstOrDefault();
            var robot = Resources.FindObjectsOfTypeAll<RobotController>().FirstOrDefault(r => r.PatchPrefab != null && r.PatchPrefab.Kind == HazardKind.Gas);
            if (room == null || robot == null) { Log($"faults gas: skipped (room {(room != null)}, a robot with a gas patch {(robot != null)})"); yield break; }
            Whole(room, true);
            float radius = robot.Traits.RoleRadius;
            var at = new Vector3(room.Center.x, LevelLayout.FloorY(room.Floor) + 0.05f, room.Center.z);
            var corner = new Vector3(room.Bounds.xMax - 0.5f, at.y + 1.2f, room.Bounds.yMax - 0.5f);
            using var profile = new PerfProfile(markers: false) { SpikeMs = 30f };

            IEnumerator Measure(string name)
            {
                yield return new WaitForSeconds(1f);
                profile.Begin();
                for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                Log($"faults gas: [{name}] {string.Join(", ", profile.Summary().Split(", ").Take(3))}");
            }

            LookFrom(at, corner);
            yield return new WaitForSeconds(2f);
            yield return Measure("before the cloud");
            DevFlags.NoLampShadows = true;
            yield return Measure("before the cloud, no lamp shadows");
            DevFlags.NoLampShadows = false;
            yield return Shot("gas_before");

            double until = Session.ServerTime + 120.0;
            var view = Object.Instantiate(robot.PatchPrefab, at, Quaternion.identity);
            view.Show(radius, until);
            var cloud = view.GetComponentInChildren<ParticleSystem>();
            var drawn = cloud != null ? cloud.GetComponent<ParticleSystemRenderer>() : null;
            if (cloud == null || drawn == null) { Log("faults gas: the patch has no particles"); Object.Destroy(view.gameObject); Whole(room, false); yield break; }
            yield return new WaitForSeconds(8f); // (the longest puff's life: the cloud is whole)
            Log($"faults gas: radius {radius:0.0} m, {cloud.particleCount} puffs, material {drawn.sharedMaterial?.name} ({drawn.sharedMaterial?.shader?.name})");
            yield return Measure("in the cloud");
            yield return Shot("gas_in");
            DevFlags.NoLampShadows = true;
            yield return Measure("in the cloud, no lamp shadows");
            DevFlags.NoLampShadows = false;
            var lit = drawn.sharedMaterial;
            var unlit = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m != null && m.shader != null
                && m.shader.name.EndsWith("Particles/Unlit", StringComparison.Ordinal) && m.renderQueue >= (int)RenderQueue.Transparent);
            if (unlit != null)
            {
                drawn.sharedMaterial = unlit;
                yield return Measure($"in the cloud, unlit ({unlit.name})");
                drawn.sharedMaterial = lit;
            }
            else Log("faults gas: no unlit particle material is loaded (that variant skipped)");
            // from the room's corner: as far from the cloud's middle as the room lets one stand
            var away = new Vector3(room.Bounds.xMin + 0.6f, at.y, room.Bounds.yMin + 0.6f);
            LookFrom(away, at + Vector3.up * 0.8f);
            yield return Measure($"looking at the cloud from the corner, {Flat(away - at).magnitude:0.0} m from its middle");
            yield return Shot("gas_corner");
            // a third of the puffs
            LookFrom(at, corner);
            var emission = cloud.emission;
            var rate = emission.rateOverTime;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate.constant * 0.33f);
            yield return new WaitForSeconds(8f);
            Log($"faults gas: {cloud.particleCount} puffs at a third of the rate");
            yield return Measure("in the cloud, a third of the puffs");
            yield return Shot("gas_third");
            Object.Destroy(view.gameObject);
            yield return new WaitForSeconds(1f);
            yield return Measure("after the cloud");
            Whole(room, false);
        }

        // ---- a mirror in a room whose light is off ----

        /// <summary>
        /// Up to three mirrors, each with its room's light on and off: the live picture, the room's reflection picture in
        /// its place, and the room itself looked at from before the glass — the mirror must not show a brighter room than
        /// stands there.
        /// </summary>
        IEnumerator MirrorsUnlit()
        {
            var l = ActiveLevel.Layout;
            var live = Object.FindAnyObjectByType<LiveMirror>();
            Log($"faults mirrors: {LiveMirror.Mirrors.Count} mirrors, live mirror {(live != null ? "present" : "missing")}");
            int shown = 0;
            var rooms = new HashSet<int>();
            for (int i = 0; i < LiveMirror.Mirrors.Count && shown < 3; i++)
            {
                var glass = LiveMirror.Mirrors[i];
                if (glass == null || !glass.enabled || !glass.gameObject.activeInHierarchy || !glass.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var room = l.RoomAt(glass.transform.position);
                if (room == null || !rooms.Add(room.Id)) continue;
                var face = MirrorMath.FaceOf(mf.sharedMesh.bounds, glass.transform.localToWorldMatrix, room.Center + Vector3.up * 1.5f);
                var side = Vector3.Cross(Vector3.up, face.Normal).normalized;
                float floor = LevelLayout.FloorY(room.Floor) + 0.05f;
                var stand = face.Centre + face.Normal * 1.2f + side * 0.05f;
                stand.y = floor;
                var back = face.Centre + face.Normal * 0.35f;
                back.y = floor;
                var probe = RoomProbe.All.Where(p => p != null && p.Room == room.Id).OrderBy(p => p.Box.SqrDistance(face.Centre)).FirstOrDefault();

                IEnumerator Shots(string state)
                {
                    bool shadowsOff = DevFlags.NoLampShadows;
                    LookAtFrom(new Pose(stand, Quaternion.LookRotation(Flat(face.Centre - stand))), face.Centre);
                    yield return new WaitForSeconds(shown == 0 && state == "on" ? 6f : 3f); // (the eye adapts, the room's picture is taken again)
                    int near = RoomLight.All.Count(x => x != null && x.Room != room.Id && Luma(x.Output) > 0.001f && (x.transform.position - face.Centre).sqrMagnitude < 8f * 8f);
                    Log($"faults mirrors: m{i} room {room.Id} {room.Type} light {state}: its lamps {Lamps(room.Id):0.000}, other rooms' burning lamps within 8 m {near}, " +
                        $"its picture {(probe == null ? "none" : $"taken at {probe.LampsThen:0.000}, strength {probe.Probe.intensity:0.00}, {(probe.Probe.enabled ? "on" : "off")}")}");
                    yield return Shot($"m{i}_{state}_live");
                    if (state == "off")
                    {
                        // what lights the mirror's picture of a dark room: the lamps as its camera has them (read in a
                        // callback after the light budget's own), then the same view with the eye's own glow off in the
                        // player's view too (the budget keeps it out of the mirror's picture: the wall round the mirror
                        // darkens, the mirror's picture must not), and with no lamp casting shadows (the budget then shuts
                        // no lamp of another room for the mirror)
                        int lit = 0, shut = 0, mine = 0, seen = 0;
                        float nearest = float.MaxValue;
                        void Count(ScriptableRenderContext context, Camera camera)
                        {
                            if (!LiveMirror.Films(camera)) return;
                            lit = shut = mine = 0;
                            seen++;
                            nearest = float.MaxValue;
                            foreach (var x in RoomLight.All)
                            {
                                if (x == null || x.Lamp == null || !x.Lamp.isActiveAndEnabled) continue;
                                if (x.Room == room.Id) { mine++; continue; }
                                float away = (x.Lamp.transform.position - face.Centre).magnitude;
                                if (away > x.Lamp.range + 8f) continue;
                                if (x.Lamp.cullingMask == 0) { shut++; continue; }
                                lit++;
                                nearest = Mathf.Min(nearest, away);
                            }
                        }
                        RenderPipelineManager.beginCameraRendering += Count;
                        yield return new WaitForSeconds(0.5f);
                        RenderPipelineManager.beginCameraRendering -= Count;
                        Log($"faults mirrors: m{i} in the mirror's picture: the room's own lamp objects {mine}; of other rooms' within reach + 8 m — shut {shut}, lighting {lit} " +
                            $"(the mirror filmed {seen} times), the nearest lighting one {(lit > 0 ? $"{nearest:0.0} m from the glass" : "none")}; the mirror's room {LiveMirror.Room}");
                        var glow = Me.EyeGlow;
                        if (glow != null)
                        {
                            int mask = glow.cullingMask;
                            glow.cullingMask = 0;
                            yield return new WaitForSeconds(0.5f);
                            yield return Shot($"m{i}_off_live_noglow");
                            glow.cullingMask = mask;
                        }
                        DevFlags.NoLampShadows = true;
                        yield return new WaitForSeconds(1f);
                        yield return Shot($"m{i}_off_live_noshadows");
                        DevFlags.NoLampShadows = shadowsOff;
                        yield return new WaitForSeconds(1f);
                    }
                    if (live != null)
                    {
                        live.enabled = false;
                        live.Mirror.enabled = false;
                        live.View.GetComponent<MeshRenderer>().enabled = false;
                        yield return new WaitForSeconds(0.3f);
                        yield return Shot($"m{i}_{state}_picture");
                        live.enabled = true;
                    }
                    LookAtFrom(new Pose(back, Quaternion.LookRotation(Flat(face.Normal))), back + face.Normal * 4f + Vector3.up * 1.4f);
                    yield return new WaitForSeconds(1.5f);
                    yield return Shot($"m{i}_{state}_room");
                    if (state != "off") yield break;
                    // the room itself with no lamp casting shadows: as bright as its mirror showed it — light through the walls
                    DevFlags.NoLampShadows = true;
                    yield return new WaitForSeconds(1f);
                    yield return Shot($"m{i}_off_room_noshadows");
                    DevFlags.NoLampShadows = shadowsOff;
                    yield return new WaitForSeconds(1f);
                }

                bool ok = false;
                yield return Light(room, true, x => ok = x);
                if (!ok) { Log($"faults mirrors: m{i} room {room.Id}: its lamps would not light (skipped)"); continue; }
                yield return Shots("on");
                yield return Light(room, false, x => ok = x);
                if (!ok) { Log($"faults mirrors: m{i} room {room.Id}: its lamps would not go out (skipped)"); continue; }
                yield return Shots("off");
                yield return Light(room, true);
                shown++;
            }
            Log($"faults mirrors: {shown} mirrors shown");
        }

        // ---- the floor's screen reflections ----

        /// <summary>The longest straight run of a room's floor along x or z, sampled every metre: its two ends on the floor (false: none of 4 m).</summary>
        static bool LongRun(LevelLayout l, PlanRoom room, out Vector3 from, out Vector3 to)
        {
            float y = LevelLayout.FloorY(room.Floor);
            from = to = default;
            float best = 0f;
            bool In(float x, float z) => l.RoomAt(new Vector3(x, y + 1f, z)) == room;
            for (int pass = 0; pass < 2; pass++)
            {
                bool alongX = pass == 0;
                float a0 = alongX ? room.Bounds.yMin : room.Bounds.xMin, a1 = alongX ? room.Bounds.yMax : room.Bounds.xMax;
                float b0 = alongX ? room.Bounds.xMin : room.Bounds.yMin, b1 = alongX ? room.Bounds.xMax : room.Bounds.yMax;
                for (float a = a0 + 1f; a < a1; a += 1f)
                {
                    float start = float.NaN;
                    for (float b = b0 + 0.5f; ; b += 1f)
                    {
                        bool inside = b < b1 && (alongX ? In(b, a) : In(a, b));
                        if (inside && float.IsNaN(start)) start = b;
                        if (!inside && !float.IsNaN(start))
                        {
                            float end = b - 1f;
                            if (end - start > best)
                            {
                                best = end - start;
                                from = alongX ? new Vector3(start, y + 0.05f, a) : new Vector3(a, y + 0.05f, start);
                                to = alongX ? new Vector3(end, y + 0.05f, a) : new Vector3(a, y + 0.05f, end);
                            }
                            start = float.NaN;
                        }
                        if (b >= b1) break;
                    }
                }
            }
            return best >= 4f;
        }

        /// <summary>
        /// The three lit rooms of the ground floor with the longest straight floor, each looked along from one end (the eye
        /// over the floor, the far end's floor in the middle of the picture: the lamps and the far wall mirror in it): with
        /// the screen reflections and without, under the smoothing of the settings and under each other kind (temporal, DLSS,
        /// FSR 2, none), and in the first two the view in motion — the reflections are traced in the frame before and brought
        /// over, so a reflection that does not stand under what it mirrors shows against the same view at rest.
        /// </summary>
        IEnumerator FloorReflections()
        {
            var l = ActiveLevel.Layout;
            var views = new List<(PlanRoom room, Vector3 from, Vector3 to)>();
            foreach (var r in l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1))
            {
                if (!LongRun(l, r, out var from, out var to)) continue;
                Whole(r, true);
                views.Add((r, from, to));
            }
            yield return new WaitForSeconds(1f);
            foreach (var v in views.Where(v => Lamps(v.room.Id) <= 0.001f)) Whole(v.room, false); // (a room without power stays as it was)
            views = views.Where(v => Lamps(v.room.Id) > 0.001f).OrderByDescending(v => (v.to - v.from).sqrMagnitude).ToList();
            foreach (var v in views.Skip(3)) Whole(v.room, false);
            views = views.Take(3).ToList();
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var data = asset != null && asset.rendererDataList.Length > 0 ? asset.rendererDataList[0] as UniversalRendererData : null;
            var ssr = data != null ? data.rendererFeatures.FirstOrDefault(f => f != null && f.name == "ScreenSpaceReflection") : null;
            var volume = Object.FindObjectsByType<Volume>().Select(v => v.sharedProfile).Where(pr => pr != null)
                .Select(pr => pr.TryGet<ScreenSpaceReflectionVolumeSettings>(out var set) ? set : null).FirstOrDefault(set => set != null);
            Log($"faults ssr: views {string.Join(", ", views.Select(v => $"{v.room.Id} {v.room.Type} {(v.to - v.from).magnitude:0} m"))}; the feature {(ssr == null ? "missing" : ssr.isActive ? "on" : "off")}, " +
                $"the volume's mode {(volume != null ? volume.mode.value.ToString() : "none")}, strength {VisualStyles.ReflectionsShown:0.00}, render scale {(asset != null ? asset.renderScale : 0f):0.00}");
            if (ssr == null || !ssr.isActive) { foreach (var v in views) Whole(v.room, false); yield break; }
            var was = GameSettings.Smoothing;
            var kinds = new List<Smoothing> { was };
            foreach (var s in new[] { Smoothing.Taa, Smoothing.DlssQuality, Smoothing.Fsr2Quality, Smoothing.Off })
                if (!kinds.Contains(s)) kinds.Add(s);
            foreach (var smoothing in kinds)
            {
                GameSettings.Smoothing = smoothing;
                yield return new WaitForSeconds(2.5f); // (an upscaler makes the pipeline anew)
                var pipe = RenderPipelineManager.currentPipeline as UniversalRenderPipeline;
                Log($"faults ssr: smoothing {smoothing}: upscaler {(pipe != null ? pipe.activeUpscalerName : "?")}, render scale {(asset != null ? asset.renderScale : 0f):0.00}");
                for (int i = 0; i < views.Count; i++)
                {
                    var (r, from, to) = views[i];
                    var along = (to - from).normalized;
                    from += along * 0.5f;
                    LookFrom(from, to);
                    yield return new WaitForSeconds(2.5f); // (the body settles on the floor, the smoothing on the view)
                    yield return Shot($"ssr_r{i}_{smoothing}_on");
                    ssr.SetActive(false);
                    yield return new WaitForSeconds(1f);
                    yield return Shot($"ssr_r{i}_{smoothing}_off");
                    ssr.SetActive(true);
                    if (i > 1) continue;
                    // the view in motion: a frame taken while turning, then while stepping aside, each against the same view at rest
                    yield return new WaitForSeconds(1f);
                    var dir = to - from;
                    Vector3 Turned(int step) => from + Quaternion.AngleAxis(1.5f * step, Vector3.up) * dir;
                    for (int step = 0; step <= 10; step++) { LookFrom(from, Turned(step)); if (step < 10) yield return null; }
                    yield return Shot($"ssr_r{i}_{smoothing}_turning");
                    yield return new WaitForSeconds(1f);
                    yield return Shot($"ssr_r{i}_{smoothing}_turned_at_rest");
                    var aside = Vector3.Cross(Vector3.up, along);
                    if (l.RoomAt(from + aside * 0.5f + Vector3.up) != r) aside = -aside;
                    LookFrom(from, to);
                    yield return new WaitForSeconds(1.5f); // (back from the turned view: the history settles before the step)
                    for (int step = 0; step <= 10; step++) { LookFrom(from + aside * (0.04f * step), to + aside * (0.04f * step)); if (step < 10) yield return null; }
                    yield return Shot($"ssr_r{i}_{smoothing}_stepping");
                    yield return new WaitForSeconds(1f);
                    yield return Shot($"ssr_r{i}_{smoothing}_stepped_at_rest");
                }
            }
            GameSettings.Smoothing = was;
            yield return new WaitForSeconds(2.5f);
            foreach (var v in views) Whole(v.room, false);
        }

        // ---- furniture's glass (2026-12-27: nearly invisible in play) ----

        static readonly int GlassOldId = Shader.PropertyToID("_GlassOld");

        /// <summary>
        /// Up to two of each piece of furniture with a pane, its room lit, stood before and looked at from low down (the
        /// ceiling's lamps mirror in it): the glass as it was before 2026-12-27 and as it is.
        /// </summary>
        IEnumerator Panes()
        {
            var l = ActiveLevel.Layout;
            float t0 = Time.realtimeSinceStartup;
            while (!LampBake.Settled(l.Seed) && Time.realtimeSinceStartup - t0 < 240f) yield return null;
            var per = new Dictionary<string, int>();
            var panes = new List<(Vector3 at, string name, PlanRoom room)>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (r == null || !r.gameObject.activeInHierarchy || r.bounds.size.sqrMagnitude > 9f) continue;
                if (!r.sharedMaterials.Any(m => m != null && (m.name.StartsWith("StairGlass", StringComparison.Ordinal) || m.name.StartsWith("MachinePane", StringComparison.Ordinal)))) continue;
                string piece = r.transform.parent != null ? r.transform.parent.name.Replace("(Clone)", "") : r.name;
                var room = l.RoomAt(r.bounds.center);
                if (room == null || r.bounds.size.y < 0.3f) continue;
                per.TryGetValue(piece, out int had);
                if (had >= 2) continue;
                per[piece] = had + 1;
                panes.Add((r.bounds.center, piece, room));
            }
            Log($"faults panes: the bake {(LampBake.Wanted ? "on" : "off")}, {panes.Count} panes: {string.Join(", ", per.Select(p => $"{p.Key} {p.Value}"))}");
            int n = 0;
            foreach (var (at, name, room) in panes.Take(16))
            {
                Whole(room, true);
                var pose = ViewPoint(at, 1.8f);
                var aside = Vector3.Cross(Vector3.up, pose.rotation * Vector3.forward).normalized * 0.5f;
                Log($"faults panes: {n} {name} in room {room.Id} {room.Type}");
                foreach (bool low in new[] { false, true })
                {
                    Drive(Vector2.zero, crouch: low);
                    yield return new WaitForSeconds(0.5f);
                    LookFrom(pose.position + aside, at + (low ? Vector3.up * 1.1f : Vector3.zero)); // (the aim is reckoned from a standing head)
                    yield return new WaitForSeconds(2.5f);
                    foreach (bool old in new[] { true, false })
                    {
                        Shader.SetGlobalFloat(GlassOldId, old ? 1f : 0f);
                        yield return new WaitForSeconds(0.7f);
                        yield return Shot($"pane{n:00}_{name}_{(low ? "low" : "up")}_{(old ? "before" : "after")}");
                    }
                }
                Whole(room, false);
                n++;
            }
            DevFlags.Autopilot = null;
        }

        // ---- glass ----

        /// <summary>
        /// Panes of glass (materials named for glass or a window, see-through or not — a door's and a vending machine's
        /// are opaque —, up to two of each; not a car's, not a mirror's), each in its lit room from two metres at an angle: three frames one after another standing still, then a step aside of 3 cm and
        /// two more — what changes between frames nobody moved in is the shimmer.
        /// </summary>
        IEnumerator Glass()
        {
            var l = ActiveLevel.Layout;
            var per = new Dictionary<Material, int>();
            var panes = new List<(Renderer r, Material m, PlanRoom room)>();
            var merged = new HashSet<GameObject>(PropBatches.Batches); // (a room's merged mesh holds its opaque glass: no pane, whatever its size)
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || merged.Contains(r.gameObject)) continue;
                var m = r.sharedMaterials.FirstOrDefault(x => x != null
                    && (x.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 || x.name.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
                    && x.name.IndexOf("Car", StringComparison.OrdinalIgnoreCase) < 0 && x.name.IndexOf("Mirror", StringComparison.OrdinalIgnoreCase) < 0
                    && x.name.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) < 0);
                if (m == null || r.bounds.size.sqrMagnitude > 6f * 6f) continue; // (a room's merged mesh is no pane: its parts stand there themselves, hidden)
                if (r.bounds.center.y < -0.5f) continue; // (under the house: the basement, the sewer)
                var room = l.RoomAt(r.bounds.center);
                if (room == null || room.Floor != 0) continue;
                per.TryGetValue(m, out int had);
                if (had >= 2) continue;
                per[m] = had + 1;
                panes.Add((r, m, room));
            }
            Log($"faults glass: {panes.Count} panes of {per.Count} materials: {string.Join(", ", per.Keys.Select(m => $"{m.name} ({m.shader.name}, queue {m.renderQueue}, smoothness {(m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f):0.00})"))}");
            // (the screen reflections' own filter over time, off in the game: the same still frames with it — a pane that
            // flickers less with it flickers by the reflections' trace, not by the smoothing)
            var reflections = Object.FindObjectsByType<Volume>().Select(v => v.sharedProfile).Where(pr => pr != null)
                .Select(pr => pr.TryGet<ScreenSpaceReflectionVolumeSettings>(out var set) ? set : null).FirstOrDefault(set => set != null);
            Log($"faults glass: the screen reflections' filter over time {(reflections == null ? "(no reflections)" : reflections.temporalFiltering.value && reflections.temporalFiltering.overrideState ? "on" : "off")}");
            int n = 0;
            foreach (var (r, m, room) in panes.Take(12))
            {
                Whole(room, true);
                var target = r.bounds.center;
                var pose = ViewPoint(target, 2f);
                var aside = Vector3.Cross(Vector3.up, pose.rotation * Vector3.forward).normalized;
                var at = pose.position + aside * 0.9f; // (at an angle: a pane mirrors most seen aslant)
                if (l.RoomAt(at + Vector3.up) != l.RoomAt(pose.position + Vector3.up)) at = pose.position;
                LookFrom(at, target);
                yield return new WaitForSeconds(2.5f);
                string tag = $"glass{n++}_{m.name}";
                yield return Shot($"{tag}_a");
                yield return Shot($"{tag}_b");
                yield return Shot($"{tag}_c");
                LookFrom(at + aside * 0.03f, target);
                yield return Shot($"{tag}_d_moved");
                yield return Shot($"{tag}_e_moved");
                if (reflections != null)
                {
                    bool overridden = reflections.temporalFiltering.overrideState, was = reflections.temporalFiltering.value;
                    reflections.temporalFiltering.Override(true);
                    LookFrom(at, target);
                    yield return new WaitForSeconds(2.5f);
                    yield return Shot($"{tag}_ta");
                    yield return Shot($"{tag}_tb");
                    yield return Shot($"{tag}_tc");
                    reflections.temporalFiltering.value = was;
                    reflections.temporalFiltering.overrideState = overridden;
                }
                Log($"faults glass: {tag} in room {room.Id} {room.Type}{(r.forceRenderingOff ? " (its own renderer is off: merged into its room's mesh, or hidden)" : "")}");
                Whole(room, false);
            }
        }
    }
}
