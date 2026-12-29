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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine;
using UnityEngine.AI;
using static Stealth.Dev.DevAutomation;
using static Stealth.Dev.GpuScenarios;
using static Stealth.Dev.ThemedScenarios;
using static Stealth.Dev.AlbedoScenarios;
using static Stealth.Dev.BigSurfacesScenarios;
using static Stealth.Dev.CeilingScenarios;
using static Stealth.Dev.FixtureScenarios;
using static Stealth.Dev.GiScenarios;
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
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): GlossScenario.
    /// </summary>
    public sealed class GlossScenarios : DevScenarioSet
    {
        internal GlossScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "gloss" (2026-12-10): why do glazed tile, enamel and paint read as flat colour? One room, the eye in
        /// front of a piece of furniture (-at Fridge, see <see cref="StandAt"/>), and the picture taken apart: as now; only
        /// what surfaces mirror (every colour black: highlights and reflections alone), that under the pipeline's shading,
        /// without the rooms' probes, without the screen's reflections, with the probes at full on everything; everything
        /// polished to a mirror (what there is to reflect at all); the relief three times as deep; no occlusion; nothing
        /// mirrored (what the diffuse light alone draws). Then the room is written out for the path tracer (roomexport).
        /// </summary>
        internal IEnumerator GlossScenario()
        {
            bool listed = false;
            return Auto.RoomExport.RoomShots("gloss", Opt("noexport") != "1", new (string, Func<Action>)[]
            {
                ("a_now", () => { if (!listed) { listed = true; Auto.Gi.LogMaterialsInView("gloss"); } return null; }),
                ("b_gloss_only", () => GlossOnly()),
                ("d_gloss_no_probes", () => Both(GlossOnly(), ProbesAt(0f))),
                ("e_gloss_no_screen_reflections", () => Both(GlossOnly(), ScreenReflections(0f))),
                ("f_gloss_probes_full", () => Both(GlossOnly(), ProbesAt(1f), MirrorsOnMatte())),
                ("g_all_polished", () => Both(Polished(0.95f), ProbesAt(1f), MirrorsOnMatte())),
                ("h_relief_x3", () => Relief(3f)),
                ("i_no_occlusion", () => SsaoParam("Intensity", 0f)),
                ("j_nothing_mirrored", () => Both(Polished(0f), ProbesAt(0f), ScreenReflections(0f))),
            });
        }

        /// <summary>
        /// The scenario "steel" (2026-12-28): how much light steel gets from the room's stored picture. One room (as in "gloss"):
        /// the picture's own brightness, level by level, beside the same six views drawn by the game's camera from the
        /// probe's eye (<see cref="MeasurePictures"/>); then the view as it is, without the screen's reflections, that with the
        /// pictures at full strength, the screen's alone, neither, and without the screen's at three smoothnesses.
        /// </summary>
        internal IEnumerator SteelScenario()
        {
            return Auto.RoomExport.RoomShots("steel", false, new (string, Func<Action>)[]
            {
                ("a_now", () => { MeasurePictures(); return null; }),
                ("b_no_screen", () => ScreenReflections(0f)),
                ("b2_no_screen_retaken", () => { TakeAgain(); return ScreenReflections(0f); }),
                ("b3_no_screen_retaken_later", () => { MeasurePictures(); return ScreenReflections(0f); }),
                ("b4_probes_off", () => Both(ScreenReflections(0f), ProbesAt(0f))), // (put out of sight for seconds, as when one walks away)
                ("b5_no_screen_on_again", () => ScreenReflections(0f)),
                ("b6_no_screen_measured", () => { MeasurePictures(); return ScreenReflections(0f); }),
                ("c_no_screen_full", () => Both(ScreenReflections(0f), ProbesAt(1f))),
                ("d_screen_only", () => ProbesAt(0f)),
                ("e_neither", () => Both(ScreenReflections(0f), ProbesAt(0f))),
                ("f_no_screen_full_s30", () => Both(ScreenReflections(0f), ProbesAt(1f), Polished(0.3f))),
                ("g_no_screen_full_s60", () => Both(ScreenReflections(0f), ProbesAt(1f), Polished(0.6f))),
                ("h_no_screen_full_s90", () => Both(ScreenReflections(0f), ProbesAt(1f), Polished(0.9f))),
            });
        }

        static readonly RobotKind[] s_Looked =
        {
            RobotKind.Worker, RobotKind.Drone, RobotKind.Spider, RobotKind.Listener, RobotKind.Salesman, RobotKind.Repairman,
            RobotKind.Exterminator, RobotKind.Driller, RobotKind.Banshee, RobotKind.Thumper, RobotKind.Guard, RobotKind.Nurse, RobotKind.Polluter, // (last: its puddle stays)
        };
        GameObject m_Bot;

        /// <summary>
        /// The scenario "botlooks" (2026-12-29): each robot (-bots Guard,Drone: only these) stands in a lit room (as in "steel":
        /// -kinds, -housekind), seen from near by: as it is, without the screen's reflections, that with its own materials taking
        /// nothing from the room's picture. The polluter stands in a puddle of its goo.
        /// </summary>
        internal IEnumerator BotLooksScenario()
        {
            var only = Opt("bots");
            var variants = new List<(string, Func<Action>)>();
            foreach (var kind in s_Looked)
            {
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), kind.ToString()) < 0) continue;
                variants.Add(($"{kind}_a_now", () => { StandBot(kind); return null; }));
                variants.Add(($"{kind}_b_no_screen", () => ScreenReflections(0f)));
                variants.Add(($"{kind}_c_no_screen_no_room", () => Both(ScreenReflections(0f), BotMirrors(false))));
            }
            return Auto.RoomExport.RoomShots("botlooks", false, variants.ToArray());
        }

        /// <summary>The robot looked at, in place of the one before, on the shown room's widest free floor, the player before it.</summary>
        void StandBot(RobotKind kind)
        {
            if (m_Bot != null) Session.Despawn(m_Bot);
            else foreach (var d in Detector.All.ToArray()) Session.Despawn(d.gameObject); // (the house's own would walk into the picture)
            var b = s_ShotRoom.Bounds;
            float floor = s_ShotRoom.Center.y, best = -1f;
            Vector3 stage = s_ShotRoom.Center, eye = stage;
            for (float x = b.xMin + 0.8f; x < b.xMax - 0.8f; x += 0.4f)
                for (float z = b.yMin + 0.8f; z < b.yMax - 0.8f; z += 0.4f)
                {
                    if (!NavMesh.SamplePosition(new Vector3(x, floor, z), out var at, 0.3f, NavMesh.AllAreas) || !NavMesh.FindClosestEdge(at.position, out var edge, NavMesh.AllAreas)) continue;
                    float free = Mathf.Min(edge.distance, 1.5f);
                    if (free <= best) continue;
                    for (int k = 0; k < 16; k++)
                    {
                        var from = at.position + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (k < 8 ? 2.3f : 1.7f);
                        if (!b.Contains(new Vector2(from.x, from.z)) || NavMesh.Raycast(at.position, from, out _, NavMesh.AllAreas)) continue;
                        (best, stage, eye) = (free, at.position, from);
                        break;
                    }
                }
            if (best < 0f) { m_Bot = null; Log($"botlooks: no free floor for {kind} in {s_ShotRoom.Type} {s_ShotRoom.Id}"); return; }
            m_Bot = GameManager.Instance.SpawnRobotServer(kind, stage, Quaternion.LookRotation(Flat(eye - stage)) * Quaternion.Euler(0f, 25f, 0f));
            Log($"botlooks: {kind} at {stage}, free {best:0.0} m, {(m_Bot == null ? "no prefab" : $"{m_Bot.GetComponentsInChildren<Renderer>().Count(r => r.enabled)} renderers")}");
            if (m_Bot == null) return;
            if (m_Bot.GetComponentInChildren<WasherBody>(true) is { } washer && washer.FloorPrefab != null)
                GooSheet.Pour(washer.FloorPrefab, stage, stage + Flat(eye - stage).normalized * 0.7f, GooFlow.Volume(1f), 120f);
            LookFrom(eye, stage + Vector3.up * 0.75f);
        }

        /// <summary>Whether the robot looked at takes anything from the room's picture (its shared materials: put back after).</summary>
        Action BotMirrors(bool on)
        {
            if (m_Bot == null) return null;
            var was = m_Bot.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null && MaterialGloss.Lit(m)).Distinct()
                .Select(m => (m, on: !m.IsKeywordEnabled(MaterialGloss.NoMirrorKeyword))).ToList();
            Log($"botlooks: {string.Join(", ", was.Select(w => $"{w.m.name} {(w.on ? "mirrors" : "matt")}"))}");
            foreach (var (m, _) in was) SheensScenarios.SetMirror(m, on);
            return () => { foreach (var (m, mirrored) in was) SheensScenarios.SetMirror(m, mirrored); };
        }

        /// <summary>The shown room's picture taken anew, all of it in this frame, its lamps as they were.</summary>
        void TakeAgain()
        {
            foreach (var p in RoomProbe.All.Where(p => p.Room == s_ShotRoom.Id)) p.Take(p.LampsThen, Time.time, atOnce: true);
        }

        static string Named(Texture t) => t == null ? "none" : (t == ReflectionProbe.defaultTexture ? "default" : $"{t.GetType().Name} '{t.name}' {t.width} px");

        /// <summary>
        /// Logs the mean light (linear, by solid angle) of every level of the shown room's pictures and of the six views from
        /// the same eye by the game's camera without its finishing (<see cref="SixViews"/>); writes both, and the pipeline's atlas, as pictures.
        /// </summary>
        void MeasurePictures()
        {
            var on = RoomProbe.All.Where(p => p.Shown).ToList();
            Log($"steel: {on.Count} probes on of {RoomProbe.All.Count}, with a picture {on.Count(p => p.Probe.texture is RenderTexture)}: " +
                string.Join(", ", on.Select(p => $"{p.Room} {Named(p.Probe.texture)} {Time.time - p.TakenAt:0} s")));
            foreach (var p in RoomProbe.All.Where(p => p.Room == s_ShotRoom.Id).ToList())
            {
                var tex = p.Probe.texture as RenderTexture;
                Log($"steel: probe of room {p.Room} at {p.transform.position}, box {p.Box}, on {p.Shown}, intensity {p.Probe.intensity:0.000}, decode {p.Probe.textureHDRDecodeValues:0.000}, " +
                    $"lamps then {p.LampsThen:0.0}, taken {Time.time - p.TakenAt:0} s ago, picture {(tex == null ? Named(p.Probe.texture) : $"{tex.width} px, {tex.mipmapCount} levels, {tex.graphicsFormat}")}");
                if (tex == null) continue;
                for (int mip = 0; mip < tex.mipmapCount; mip++)
                {
                    int size = Mathf.Max(1, tex.width >> mip);
                    var request = AsyncGPUReadback.Request(tex, mip, 0, size, 0, size, 0, 6, TextureFormat.RGBAFloat);
                    request.WaitForCompletion();
                    if (request.hasError) { Log($"steel: level {mip} not read"); continue; }
                    var faces = Enumerable.Range(0, 6).Select(f => request.GetData<Color>(f).ToArray()).ToArray();
                    Log($"steel: picture level {mip}: {Means(faces, size)}");
                    if (mip == 0 || mip == 4) WriteFaces(faces, size, $"probe{p.Room}_level{mip}.png");
                }
                const int Side = 128;
                var views = SixViews(p.Probe, Side);
                Log($"steel: the camera's six views: {Means(views, Side)}");
                WriteFaces(views, Side, $"camera{p.Room}.png");
            }
            if (Shader.GetGlobalTexture("urp_ReflProbes_Atlas") is RenderTexture atlas)
            {
                var request = AsyncGPUReadback.Request(atlas, 0, TextureFormat.RGBAFloat);
                request.WaitForCompletion();
                if (!request.hasError) WritePicture(request.GetData<Color>().ToArray(), atlas.width, atlas.height, $"atlas_{Time.frameCount}.png");
                Log($"steel: atlas {atlas.width} x {atlas.height}");
            }
        }

        /// <summary>
        /// What the player's camera draws from the probe's eye in the cube's six directions, linear: lent for this frame and put
        /// back. Without finishing, smoothing, the screen's reflections and occlusion and the glow at the eyes, none of which
        /// a room's picture has; what is left between the two is the light itself (and the lamps' and contact shadows).
        /// </summary>
        Color[][] SixViews(ReflectionProbe probe, int side)
        {
            var eye = Me.Camera;
            var data = eye.GetUniversalAdditionalCameraData();
            var target = new RenderTexture(side, side, 32, RenderTextureFormat.ARGBFloat);
            var (place, turn, field, near, far, mask, clear, back, into) = (eye.transform.position, eye.transform.rotation, eye.fieldOfView, eye.nearClipPlane, eye.farClipPlane, eye.cullingMask, eye.clearFlags, eye.backgroundColor, eye.targetTexture);
            var (finishing, smoothing) = (data.renderPostProcessing, data.antialiasing);
            bool glow = Me.EyeGlow != null && Me.EyeGlow.enabled;
            var undo = Both(ScreenReflections(0f), SsaoParam("Intensity", 0f));
            var views = new Color[6][];
            var turns = new[] { Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(0f, -90f, 0f), Quaternion.Euler(-90f, 0f, 0f), Quaternion.Euler(90f, 0f, 0f), Quaternion.identity, Quaternion.Euler(0f, 180f, 0f) };
            try
            {
                if (glow) Me.EyeGlow.enabled = false;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                eye.targetTexture = target;
                eye.aspect = 1f;
                eye.fieldOfView = 90f;
                eye.nearClipPlane = probe.nearClipPlane;
                eye.farClipPlane = probe.farClipPlane;
                eye.cullingMask = probe.cullingMask;
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = Color.black;
                for (int f = 0; f < 6; f++)
                {
                    eye.transform.SetPositionAndRotation(probe.transform.position, turns[f]);
                    eye.Render();
                    var request = AsyncGPUReadback.Request(target, 0, TextureFormat.RGBAFloat);
                    request.WaitForCompletion();
                    if (request.hasError) Log($"steel: view {f} not read");
                    views[f] = request.hasError ? new Color[side * side] : request.GetData<Color>().ToArray();
                }
            }
            finally
            {
                eye.targetTexture = into;
                (eye.fieldOfView, eye.nearClipPlane, eye.farClipPlane, eye.cullingMask, eye.clearFlags, eye.backgroundColor) = (field, near, far, mask, clear, back);
                eye.ResetAspect();
                eye.transform.SetPositionAndRotation(place, turn);
                (data.renderPostProcessing, data.antialiasing) = (finishing, smoothing);
                if (glow) Me.EyeGlow.enabled = true;
                undo();
                target.Release();
                Object.Destroy(target);
            }
            return views;
        }

        /// <summary>A cube's mean light by solid angle: all of it, each face's, and the brightest texel's.</summary>
        static string Means(Color[][] faces, int size)
        {
            float all = 0f, weights = 0f, most = 0f;
            var each = new List<string>();
            foreach (var face in faces)
            {
                float sum = 0f, weight = 0f;
                for (int i = 0; i < face.Length; i++)
                {
                    float u = ((i % size) + 0.5f) / size * 2f - 1f, v = ((i / size) + 0.5f) / size * 2f - 1f;
                    float w = Mathf.Pow(1f + u * u + v * v, -1.5f), light = 0.2126f * face[i].r + 0.7152f * face[i].g + 0.0722f * face[i].b;
                    sum += light * w;
                    weight += w;
                    most = Mathf.Max(most, light);
                }
                each.Add((sum / weight).ToString("0.0000"));
                all += sum;
                weights += weight;
            }
            return $"mean {all / weights:0.0000}, faces +x -x +y -y +z -z {string.Join(" ", each)}, brightest {most:0.00}";
        }

        void WriteFaces(Color[][] faces, int size, string name)
        {
            var row = new Color[size * 6 * size];
            for (int f = 0; f < 6; f++)
                for (int y = 0; y < size; y++)
                    Array.Copy(faces[f], y * size, row, y * size * 6 + f * size, size);
            WritePicture(row, size * 6, size, name);
        }

        /// <summary>Linear light as a picture (white at 1).</summary>
        void WritePicture(Color[] light, int width, int height, string name)
        {
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.SetPixels(light.Select(c => new Color(Mathf.LinearToGammaSpace(Mathf.Clamp01(c.r)), Mathf.LinearToGammaSpace(Mathf.Clamp01(c.g)), Mathf.LinearToGammaSpace(Mathf.Clamp01(c.b)))).ToArray());
            Directory.CreateDirectory(Auto.ShotDir);
            File.WriteAllBytes(Path.Combine(Auto.ShotDir, name), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        /// <summary>
        /// Where to stand to look at the piece of furniture of a room whose kind's name holds <paramref name="name"/>
        /// (the one nearest the room's middle): -atdist metres (2.4) from it on the side the room's middle is, turned
        /// -atside degrees round it (0), looking at it -atheight metres up (1.0).
        /// </summary>
        internal static bool StandAt(LevelLayout l, PlanRoom room, string name, out Vector3 from, out Vector3 target)
        {
            from = target = default;
            float Num(string key, float otherwise) => float.TryParse(Opt(key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : otherwise;
            var found = l.Props.Where(p => p.Kind.ToString().IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 && l.RoomAt(p.Position) == room)
                .OrderBy(p => Flat(p.Position - room.Center).sqrMagnitude).ToList();
            if (found.Count == 0) return false;
            var prop = found[0];
            var turn = Quaternion.Euler(0f, prop.RotationY, 0f);
            var toMiddle = Flat(room.Center - prop.Position);
            var side = new[] { turn * Vector3.forward, turn * Vector3.back, turn * Vector3.right, turn * Vector3.left }.OrderByDescending(d => Vector3.Dot(d, toMiddle)).First();
            side = Quaternion.Euler(0f, Num("atside", 0f), 0f) * side;
            from = prop.Position + side * Num("atdist", 2.4f);
            from.y = room.Center.y + 0.05f;
            target = new Vector3(prop.Position.x, room.Center.y + Num("atheight", 1.0f), prop.Position.z);
            Debug.Log($"[AUTOTEST] stand at {prop.Kind} {prop.Position} (of {found.Count}), from {from}");
            return true;
        }

        internal static bool s_Tweaked;

        /// <summary>
        /// Experiments without a rebuild, from the options (once, when the house stands; nothing is put back):
        /// -globals "_Name=1;_Other=0.5" (shader floats), -ssao "Radius=2;Intensity=1.5;Mode=GTAO" (URP's occlusion),
        /// -mats "Clinic_*._Smoothness=0.8;*._SheenVary=0;Fin_Tile*._BumpScale=x3;*Wall*._BaseColor=0.5,0.5,0.5"
        /// (material properties by name, * at either end; a number, xN — times N, or a colour), -probes 1 (the rooms'
        /// reflections' strength), -mirrorfrom 0.6 (only materials at least this smooth, or metal, mirror their room),
        /// and the trial's -moonbounce, -eyeadapt, -exposure, -gi.
        /// </summary>
        internal static void Tweaks()
        {
            if (s_Tweaked) return;
            s_Tweaked = true;
            Trial();
            LampTweaks();
            PhysicalTweak();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            const StringSplitOptions some = StringSplitOptions.RemoveEmptyEntries;
            foreach (string g in (Opt("globals") ?? "").Split(new[] { ';' }, some))
            {
                var kv = g.Split('=');
                Shader.SetGlobalFloat(kv[0].Trim(), float.Parse(kv[1], inv));
            }
            foreach (string g in (Opt("ssao") ?? "").Split(new[] { ';' }, some))
            {
                var kv = g.Split('=');
                if (SsaoParam(kv[0].Trim(), kv[1].Trim()) == null) Debug.Log($"[AUTOTEST tweak] no occlusion parameter {kv[0]}");
            }
            if (float.TryParse(Opt("probes"), System.Globalization.NumberStyles.Float, inv, out float probes)) RoomProbeField.Strength = probes;
            var materials = new HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m != null) materials.Add(m);
            if (float.TryParse(Opt("mirrorfrom"), System.Globalization.NumberStyles.Float, inv, out float from))
            {
                int on = 0, off = 0;
                foreach (var m in materials)
                {
                    if (!MaterialGloss.Lit(m) || m.name.StartsWith("CarGlass") || m.name.StartsWith("ClinicDoorBaked")) continue;
                    if (m.shader.name == MaterialGloss.RoomLitShader && m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) continue; // (told pixel from pixel by the shader)
                    var (smoothness, metal) = MaterialGloss.Of(m);
                    bool mirrors = smoothness >= from || metal >= RoomProbes.MirrorMetal;
                    if (mirrors) { m.DisableKeyword(MaterialGloss.NoMirrorKeyword); on++; } else { m.EnableKeyword(MaterialGloss.NoMirrorKeyword); off++; }
                    if (m.HasProperty(MaterialGloss.MirrorProperty)) m.SetFloat(MaterialGloss.MirrorProperty, mirrors ? 1f : 0f);
                }
                Debug.Log($"[AUTOTEST tweak] mirror from {from}: {on} materials mirror their room, {off} do not");
            }
            foreach (string rule in (Opt("mats") ?? "").Split(new[] { ';' }, some))
            {
                int eq = rule.IndexOf('='), dot = eq < 0 ? -1 : rule.LastIndexOf('.', eq);
                if (dot < 0) { Debug.Log($"[AUTOTEST tweak] not a rule: {rule}"); continue; }
                string pattern = rule.Substring(0, dot).Trim(), prop = rule.Substring(dot + 1, eq - dot - 1).Trim(), value = rule.Substring(eq + 1).Trim();
                string core = pattern.Trim('*');
                bool Fits(string name) => pattern == "*" || (pattern.StartsWith("*") && pattern.EndsWith("*") ? name.Contains(core)
                    : pattern.StartsWith("*") ? name.EndsWith(core) : pattern.EndsWith("*") ? name.StartsWith(core) : name == core);
                int count = 0;
                foreach (var m in materials)
                {
                    if (!Fits(m.name) || !m.HasProperty(prop)) continue;
                    if (value.Contains(","))
                    {
                        var c = value.Split(',').Select(x => float.Parse(x, inv)).ToArray();
                        m.SetColor(prop, new Color(c[0], c[1], c[2], c.Length > 3 ? c[3] : m.GetColor(prop).a));
                    }
                    else if (value.StartsWith("x")) m.SetFloat(prop, m.GetFloat(prop) * float.Parse(value.Substring(1), inv));
                    else m.SetFloat(prop, float.Parse(value, inv));
                    count++;
                }
                Debug.Log($"[AUTOTEST tweak] {rule}: {count} materials");
            }
            if (!string.IsNullOrEmpty(Opt("mats"))) { SurfaceAlbedo.Forget(); RoomGIField.RereadSurfaces(); }
        }

        /// <summary>Every opaque non-metal's colour black: what is left on the screen is what surfaces mirror — highlights and reflections. The bounce is not solved again.</summary>
        internal static Action GlossOnly()
        {
            var old = new Dictionary<Material, Color>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || !m.HasProperty("_BaseColor")) continue;
                    if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) continue; // (glass stays glass)
                    if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0.5f && !m.HasProperty("_WearMap")) continue;
                    var c = m.GetColor("_BaseColor");
                    old[m] = c;
                    m.SetColor("_BaseColor", new Color(0f, 0f, 0f, c.a));
                }
            Debug.Log($"[AUTOTEST gloss] {old.Count} materials black");
            return () => { foreach (var (m, c) in old) if (m != null) m.SetColor("_BaseColor", c); };
        }

        /// <summary>Every lit material at this smoothness (0 — nothing mirrors, 0.95 — everything is a mirror).</summary>
        internal static Action Polished(float smoothness)
        {
            var old = new Dictionary<Material, float>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m != null && !old.ContainsKey(m) && m.HasProperty("_Smoothness"))
                    {
                        old[m] = m.GetFloat("_Smoothness");
                        m.SetFloat("_Smoothness", smoothness);
                    }
            return () => { foreach (var (m, s) in old) if (m != null) m.SetFloat("_Smoothness", s); };
        }

        /// <summary>The relief of every material (its normal map's depth) this many times.</summary>
        internal static Action Relief(float times)
        {
            var old = new Dictionary<Material, float>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m != null && !old.ContainsKey(m) && m.HasProperty("_BumpScale"))
                    {
                        old[m] = m.GetFloat("_BumpScale");
                        m.SetFloat("_BumpScale", old[m] * times);
                    }
            return () => { foreach (var (m, s) in old) if (m != null) m.SetFloat("_BumpScale", s); };
        }

        /// <summary>The screen's reflections at this strength (the style's StyleGrade.Reflections), on the scene's volume.</summary>
        internal static Action ScreenReflections(float strength)
        {
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile == null) return null;
            float was = VisualStyles.ReflectionsShown;
            VisualStyles.Reflect(profile, strength);
            return () => VisualStyles.Reflect(profile, was); // (not the whole style again: that would undo the run's other switches)
        }
    }
}
