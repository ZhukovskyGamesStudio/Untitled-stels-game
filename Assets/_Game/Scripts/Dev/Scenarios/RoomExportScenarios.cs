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
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;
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
using static Stealth.Dev.SheensScenarios;
using static Stealth.Dev.SkyScenarios;
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WalkRecordScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): RoomExportScenario, ValueScenario, OcclusionScenario, GiSwitchScenario, TaskLightScenario, AreaScenario, CostScenario, NowScenario, RoomGlossScenario, AuditScenario, FinishScenario.
    /// </summary>
    public sealed class RoomExportScenarios : DevScenarioSet
    {
        internal RoomExportScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "roomexport" (2026-12-08): one lit room of a house as the game draws it, written out for a path
        /// tracer (Tools/Blender/room_reference.py renders it in Cycles — the ground truth our picture is set against):
        /// the meshes in and round the room in world space, their materials and textures, the lamps, the eye. Before that,
        /// the game's own pictures from the same eye: as now, with the solved bounce, and both under a neutral curve.
        /// → &lt;shots&gt;/room/scene.json, meshes.bin, tex_*.png.
        /// </summary>
        internal IEnumerator RoomExportScenario()
        {
            return RoomShots("roomexport", true, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_gi_060", () => Both(GIMode(0), Bounce(0.6f))),
                ("c_agx_direct", () => Both(NeutralGrade(), Bounce(0f))),
                ("e_agx_gi_100", () => Both(NeutralGrade(), GIMode(0), Bounce(1f))),
            });
        }

        /// <summary>
        /// What the hospital's finishes are multiplied by to be as they were before 2026-12-08, near white (the floor 0.66,
        /// the walls 0.8): they are now as bright as real ones (a vinyl floor ~0.28 since 2026-12-22, painted walls ~0.6) — the path traced
        /// room's "e_albedo".
        /// </summary>
        internal static readonly Dictionary<string, float> OldFinishes = new() { ["Clinic_Floor"] = 2.4f, ["Clinic_Wall"] = 1f / 0.7f, ["Clinic_WardWall"] = 1f / 0.7f, ["Theatre_Wall"] = 1f / 0.7f };

        /// <summary>
        /// The scenario "value": the path traced room (roomexport) said the picture was flat because the finishes were near
        /// white, not because light was missing. The same eye: as the game is now (real finishes, the solved bounce); the
        /// old finishes under the solved bounce; now with more contrast; now under
        /// the neutral curve (the path tracer's neighbour); now a third of a stop down.
        /// </summary>
        internal IEnumerator ValueScenario()
        {
            return RoomShots("value", false, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("c_white_finishes", () => Tint(OldFinishes)),
                ("d_contrast_10", () => Contrast(10f)),
                ("e_agx", () => NeutralGrade()),
                ("f_exposure_100", () => Exposure(1f)),
                ("i_gi_x4", () => Bounce(4f)),
            });
        }

        /// <summary>The named materials' colours multiplied (linear); the bounce is solved again with them. Gives back the old colours.</summary>
        internal static Action Tint(Dictionary<string, float> by)
        {
            var old = new Dictionary<Material, Color>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || !m.HasProperty("_BaseColor") || !by.TryGetValue(m.name, out float k)) continue;
                    var c = m.GetColor("_BaseColor");
                    var g = (c.linear * k).gamma;
                    old[m] = c;
                    m.SetColor("_BaseColor", new Color(g.r, g.g, g.b, c.a));
                }
            SurfaceAlbedo.Forget();
            RoomGIField.RereadSurfaces();
            return () =>
            {
                foreach (var (m, c) in old) if (m != null) m.SetColor("_BaseColor", c);
                SurfaceAlbedo.Forget();
                RoomGIField.RereadSurfaces();
            };
        }

        /// <summary>The grade's contrast (URP's Color Adjustments, −100…100) for a while.</summary>
        internal static Action Contrast(float value)
        {
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile == null || !profile.TryGet<ColorAdjustments>(out var color)) return null;
            float was = color.contrast.value;
            bool on = color.contrast.overrideState;
            color.contrast.Override(value);
            return () => { color.contrast.value = was; color.contrast.overrideState = on; };
        }

        /// <summary>
        /// The scenario "occl" (step 3 of the rendering report): what shades the bounce light at the scale of a pixel. The
        /// room's solved bounce is added to the indirect light, which the engine's ambient occlusion multiplies; the
        /// project had its SSAO small and weak (radius 0.38 m, intensity 0.5), set for the even fill. The same eye: as now;
        /// none; the engine's GTAO at the same numbers, then wider and at full strength, then on its compute path with the
        /// temporal filter; SSAO as wide, to tell the method from the numbers.
        /// </summary>
        internal IEnumerator OcclusionScenario()
        {
            Action Gtao(float radius, float intensity, float direct) => Both(SsaoParam("Mode", "GTAO"), SsaoParam("Radius", radius), SsaoParam("Intensity", intensity), SsaoParam("DirectLightingStrength", direct));
            return RoomShots("occl", false, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_none", () => SsaoParam("Intensity", 0f)),
                ("c_as_was", () => Both(SsaoParam("Mode", "SSAO"), SsaoParam("Radius", 0.38f), SsaoParam("Intensity", 0.5f), SsaoParam("DirectLightingStrength", 0.32f))),
                ("d_gtao_r08", () => Gtao(0.8f, 1f, 0.2f)),
                ("e_gtao_r15", () => Gtao(1.5f, 1f, 0.2f)),
                ("f_gtao_r15_strong", () => Gtao(1.5f, 2f, 0.2f)),
                ("g_gtao_r15_compute", () => Both(Gtao(1.5f, 1f, 0.2f), SsaoParam("UseComputeShader", true), SsaoParam("TemporalFilter", true), SsaoParam("DirectionCount", 4), SsaoParam("StepCount", 6))),
                ("h_ssao_r15", () => Both(SsaoParam("Mode", "SSAO"), SsaoParam("Radius", 1.5f), SsaoParam("Intensity", 1f), SsaoParam("DirectLightingStrength", 0.2f))),
            });
        }

        /// <summary>
        /// The scenario "giswitch" (step 4 of the rendering report): the room's bounce follows its switch at once. The room
        /// lit; a quarter of a second after its lights go off, and three seconds after (the same picture: nothing is
        /// solved again, the stored parts are multiplied by the lamps' new colours); the same for on.
        /// </summary>
        internal IEnumerator GiSwitchScenario() => RoomShots("giswitch", false, new (string, Func<Action>)[] { ("a_on", () => null) }, SwitchShots);

        internal IEnumerator SwitchShots(int room)
        {
            var switchLights = typeof(GameManager).GetMethod("SwitchLightsServer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            void Flip() => switchLights?.Invoke(GameManager.Instance, new object[] { room });
            int solves = RoomGIField.Solves;
            Log($"switch: solve {RoomGIField.LastSolveMs:0} ms ({RoomGIField.LastSolveInfo}); solves so far {solves}");
            foreach (string state in new[] { "off", "on" })
            {
                Flip();
                yield return new WaitForSeconds(0.25f);
                yield return Shot($"{state}_quarter_second");
                Log($"switch: {state}: busy {RoomGIField.GIBusy}, solves since the first shot {RoomGIField.Solves - solves}");
                yield return new WaitForSeconds(3f);
                yield return Shot($"{state}_3s");
                Log($"switch: {state} + 3 s: busy {RoomGIField.GIBusy}, solves since the first shot {RoomGIField.Solves - solves}");
            }
        }

        /// <summary>
        /// The scenario "tasklight" (2026-12-09): the equipment's working lights (EquipmentLight: bench strips, the lit
        /// fridge and fume hood) and the windows' night glow (RoomGIField.WindowGlow), each picture without and with
        /// them, from two corners. First the room lit as the house has it — the ceiling untouched, nothing robots see by
        /// changes; then with its switch off — the dark room the game already has.
        /// </summary>
        internal IEnumerator TaskLightScenario() => RoomShots("tasklight", false, new (string, Func<Action>)[]
        {
            ("a_lit_before", () => { Trial(); return Dressing(false); }),
            ("b_lit_after", () => null),
        }, DarkRoomShots, 0, 2);

        /// <summary>The trial's switches, from the options (once, before the first shot).</summary>
        internal static bool s_Trial;
        internal static void Trial()
        {
            if (s_Trial) return;
            s_Trial = true;
            // (trial switches: moon bounce times, eye adaptation stops, exposure offset stops, solved bounce times)
            float Num(string name, float otherwise) => float.TryParse(Opt(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : otherwise;
            RoomGIField.MoonBounce = Num("moonbounce", 1f);
            VisualStyles.EyeAdapt = Num("eyeadapt", VisualStyles.EyeAdapt);
            VisualStyles.ExposureOffset = Num("exposure", 0f);
            RoomGIField.GIStrength *= Num("gi", 1f);
            Debug.Log($"[AUTOTEST tasklight] trial moonbounce {RoomGIField.MoonBounce}, eyeadapt {VisualStyles.EyeAdapt}, exposure {VisualStyles.ExposureOffset}, gi {RoomGIField.GIStrength}");
        }

        /// <summary>The room's dressing — its equipment's lights and its windows' glow — off (and back on by what it returns).</summary>
        internal static Action Dressing(bool on)
        {
            bool wasOff = DevFlags.NoEquipmentLights;
            var wasGlow = RoomGIField.WindowGlow;
            var wasScreen = RoomGIField.ScreenGlow;
            if (!on) RoomGIField.ScreenGlow = Vector3.zero;
            DevFlags.NoEquipmentLights = !on;
            if (!on) RoomGIField.WindowGlow = Vector3.zero;
            return () => { DevFlags.NoEquipmentLights = wasOff; RoomGIField.WindowGlow = wasGlow; RoomGIField.ScreenGlow = wasScreen; };
        }

        /// <summary>A scenario's option: the argument -name, or the environment variable NAME (Tools/dev.sh run passes no arguments of its own on).</summary>
        internal static string Opt(string name) => Arg("-" + name) ?? Environment.GetEnvironmentVariable(name.ToUpperInvariant());

        internal IEnumerator DarkRoomShots(int id)
        {
            var l = ActiveLevel.Layout;
            var room = l.Rooms.First(r => r.Id == id);
            var switchLights = typeof(GameManager).GetMethod("SwitchLightsServer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            switchLights?.Invoke(GameManager.Instance, new object[] { id });
            int corner = int.TryParse(Arg("-corner"), out int cn) ? cn : 0;
            var from = CornersOf(l, room).Skip(corner).FirstOrDefault();
            if (from == default) from = CornersOf(l, room).FirstOrDefault();
            var other = CornersOf(l, room).FirstOrDefault(c => (c - from).sqrMagnitude >= 4f);
            foreach (var (name, on) in new[] { ("c_dark_before", false), ("d_dark_after", true) })
            {
                var undo = on ? null : Dressing(false);
                LookFrom(from, room.Center + Vector3.up * 0.9f);
                yield return new WaitForSeconds(2f);
                yield return Shot(name);
                Log($"tasklight: [{name}] light on me {Stealth.Enemies.Perception.IlluminationOf(Me):0.000}, equipment lights {EquipmentLight.All.Count}, solve: {RoomGIField.LastSolveInfo}");
                if (other != default)
                {
                    LookFrom(other, room.Center + Vector3.up * 0.9f);
                    yield return new WaitForSeconds(1.2f);
                    yield return Shot($"{name}_view2");
                }
                undo?.Invoke();
            }
            // the same dark room with the house's one shadowed outside light (the moon) as a street lamp: warm, stronger,
            // low and from the side, through the blinds of the wall with most of the room's windows
            var moon = Object.FindObjectsByType<Light>().FirstOrDefault(x => x.type == LightType.Directional);
            var yaws = LevelGeometry.WindowSpots(l).Where(w =>
            {
                var inside = w.pos + Quaternion.Euler(0f, w.yaw, 0f) * Vector3.forward * (HousePlan.Res * 0.5f);
                return l.Plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(w.pos.y), 0, l.Plan.Floors - 1), new Vector2(inside.x, inside.z)) == id;
            }).GroupBy(w => Mathf.RoundToInt(w.yaw)).OrderByDescending(g => g.Count()).Select(g => (float)g.Key).ToList();
            RoomGIField.NoMoonBounce = Opt("nomoonbounce") == "1";
            Log($"tasklight: moon {(moon != null ? $"{moon.intensity:0.00} {moon.color} {moon.transform.eulerAngles}" : "none")}, the room's window walls face {string.Join(", ", yaws)}");
            if (moon != null && yaws.Count > 0)
            {
                var (rotation, colour, intensity) = (moon.transform.rotation, moon.color, LightSource.IntensityOf(moon));
                float side = float.TryParse(Opt("streetside"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sd) ? sd : 25f;
                float pitch = float.TryParse(Opt("streetpitch"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sp) ? sp : 30f;
                moon.transform.rotation = Quaternion.Euler(pitch, yaws[0] + side, 0f);
                moon.color = new Color(1f, 0.77f, 0.5f);
                // (-streetpowers "1,2.5": the lamp's strengths, a shot each; -streetglow: the windows' glow, times this, with it —
                // the room's bounce does not know the moon, the glow stands for the light its patches send round the room)
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var powers = (Opt("streetpowers") ?? "1,2.5").Split(',').Select(x => float.Parse(x, inv)).ToList();
                float glowTimes = float.TryParse(Opt("streetglow"), System.Globalization.NumberStyles.Float, inv, out float sg) ? sg : 1f;
                var glow = RoomGIField.WindowGlow;
                RoomGIField.WindowGlow = glow * glowTimes;
                for (int k = 0; k < powers.Count; k++)
                {
                    string name = $"{(char)('e' + k)}_dark_street_{Mathf.RoundToInt(powers[k] * 100f)}";
                    LightSource.SetIntensity(moon, powers[k] / Mathf.Max(0.01f, LightSource.MoonShown * LightSource.MoonShare)); // (the strength drawn)
                    LookFrom(from, room.Center + Vector3.up * 0.9f);
                    yield return new WaitForSeconds(2f);
                    yield return Shot(name);
                    Log($"tasklight: [{name}] light on me {Stealth.Enemies.Perception.IlluminationOf(Me):0.000}");
                    if (other != default)
                    {
                        LookFrom(other, room.Center + Vector3.up * 0.9f);
                        yield return new WaitForSeconds(1.2f);
                        yield return Shot($"{name}_view2");
                    }
                }
                RoomGIField.WindowGlow = glow;
                moon.transform.rotation = rotation;
                moon.color = colour;
                LightSource.SetIntensity(moon, intensity);
            }
            switchLights?.Invoke(GameManager.Instance, new object[] { id });
        }

        /// <summary>
        /// The scenario "area" (step 5 of the rendering report): the ceiling lamps as the lit rectangles they are. The same
        /// eye: as before (the pipeline's size-aware shadows off); shadows that widen with the distance from what casts
        /// them, for a lamp taken as 0.3 m and 0.45 m across (half of its diffusers' width — and of the whole fixture);
        /// the highlight the shape of the panels alone; both.
        /// </summary>
        internal IEnumerator AreaScenario()
        {
            var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var pcss = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetProperty("additionalLightShadowsPCSS", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            Log($"area: the pipeline's size-aware lamp shadows: {(pcss != null && asset != null ? pcss.GetValue(asset) : "not found")}");
            Action Pcss(bool on)
            {
                if (pcss == null || asset == null) return null;
                object was = pcss.GetValue(asset);
                pcss.SetValue(asset, on);
                return () => pcss.SetValue(asset, was);
            }
            Action Size(float radius)
            {
                var was = new List<(Light, float)>();
                foreach (var lamp in RoomLight.All)
                {
                    if (lamp == null || lamp.Lamp == null) continue;
                    was.Add((lamp.Lamp, lamp.Lamp.shapeRadius));
                    lamp.Lamp.shapeRadius = radius;
                }
                Log($"area: {was.Count} lamps taken as {radius:0.00} m across (were {(was.Count > 0 ? was[0].Item2 : 0f):0.00})");
                return () => { foreach (var (light, r) in was) if (light != null) light.shapeRadius = r; };
            }
            Action Highlight() => Both(Global("_StealthBrdf", 1f), Global("_StealthArea", 1f));
            return RoomShots("area", false, new (string, Func<Action>)[]
            {
                ("a_before", () => Pcss(false)),
                ("b_shadow_030", () => Both(Pcss(true), Size(0.3f))),
                ("c_shadow_045", () => Both(Pcss(true), Size(0.45f))),
                ("d_highlight", () => Both(Pcss(false), Highlight())),
                ("e_both", () => Both(Pcss(true), Size(0.45f), Highlight())),
                ("f_shadow_small", () => Both(Pcss(true), Size(0.025f))), // (what a light nobody gave a size gets: the prefab's)
            }, null, 3);
        }

        /// <summary>
        /// The scenario "cost": what each part of the picture built in this trial takes of the frame, the same view, one
        /// part off at a time (median frames, three rounds): as now; the occlusion as it was (SSAO 0.38 m) and none;
        /// lamp shadows of a fixed width; no bounce at all.
        /// </summary>
        internal IEnumerator CostScenario()
        {
            var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var pcss = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetProperty("additionalLightShadowsPCSS", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            Action NoPcss()
            {
                if (pcss == null || asset == null) return null;
                object was = pcss.GetValue(asset);
                pcss.SetValue(asset, false);
                return () => pcss.SetValue(asset, was);
            }
            return RoomShots("cost", false, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_occlusion_as_was", () => Both(SsaoParam("Mode", "SSAO"), SsaoParam("Radius", 0.38f), SsaoParam("Intensity", 0.5f), SsaoParam("DirectLightingStrength", 0.32f))),
                ("c_occlusion_none", () => SsaoParam("Intensity", 0f)),
                ("d_shadows_fixed_width", NoPcss),
                ("f_no_bounce", () => Bounce(0f)),
            }, null, 3);
        }

        /// <summary>
        /// The scenario "routes" (2026-12-22, the picture test of reports/Own lamp lighting system.md): which of the causes
        /// the code audit names shows in a lamp-lit room. The same eye, one thing changed at a time: as now; matte things
        /// reflecting their room (reflections and SSR are off below smoothness 0.6), at the style's strength and in full;
        /// the neutral curve; the screen's occlusion off the lamps' own light; every occlusion off (the screen's, the
        /// models' baked shading in their colour, the contact band, the corner dirt); a grid fixture's light from a point
        /// instead of its face; none of the fixtures' own part (their faces' light and their highlights: with the one before, what the highlights are); the lamps' own light alone (no bounce); every lamp
        /// in view shadowed (the budget as "unlimited"), then all but one (the rest bare, carried or off). `-export` writes the room out for the path tracer as "roomexport" does.
        /// </summary>
        internal IEnumerator RoutesScenario()
        {
            string[] all = { "" };
            Action NoOcclusion() => Both(SsaoParam("Intensity", 0f), Mat(all, "_ShapeShade", v => 0f), Mat(all, "_Contact", v => 0f), Mat(all, "_Corners", v => 0f));
            Action Budget(float units)
            {
                float was = DevFlags.ShadowBudget;
                DevFlags.ShadowBudget = units;
                return () => DevFlags.ShadowBudget = was;
            }
            return RoomShots("routes", Arg("-export") != null, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_matte_reflects", () => MirrorsOnMatte()),
                ("c_matte_reflects_full", () => Both(MirrorsOnMatte(), ProbesAt(1f))),
                ("d_neutral_curve", () => NeutralGrade()),
                ("e_occlusion_off_direct", () => SsaoParam("DirectLightingStrength", 0f)),
                ("f_occlusion_none", NoOcclusion),
                ("g_fixture_as_point", () => Global("_StealthRectDiffuseOff", 1f)),
                ("h_no_fixture_part", () => Global("_StealthRectsOff", 1f)),
                // (the room's solved light off: in a room of carried fixtures that takes their own light with it, so only an
                // old-lamp room shows "the lamps' own light alone" here)
                ("i_room_field_off", () => Bounce(0f)),
                ("j_all_shadowed", () => Budget(55f)),
                ("k_few_shadowed", () => Budget(1.5f)),
            }, null, 0, 2);
        }

        /// <summary>
        /// The scenario "roomgloss" (2026-12-23): does the light a matt surface's gloss should turn back explain why floors,
        /// wall bases and furniture are darker than the traced room (the solver-brightness finding)? What does not mirror its
        /// room reflects nothing of the light from all round today. The same eye: as now; matt surfaces turning back the
        /// room's solved light (`_RoomGIGloss`, SurfaceLighting.hlsl); rough mirrors no darker than it too (`_RoomGIMetal`:
        /// the steel sink black in shade); that alone; the earlier try, the room's picture on matt surfaces; then under the
        /// neutral curve with the whole bounce — the traced picture's neighbours — as now, with both, and each of the two
        /// without any occlusion (what is left of the gap then is not the gloss). KINDS, AT (stand at such a piece),
        /// EXPORT=1 writes the room out for the path tracer as "roomexport" does.
        /// </summary>
        internal IEnumerator RoomGlossScenario()
        {
            string[] all = { "" };
            Action NoOcclusion() => Both(SsaoParam("Intensity", 0f), Mat(all, "_ShapeShade", v => 0f), Mat(all, "_Contact", v => 0f), Mat(all, "_Corners", v => 0f));
            Action Gloss(float matt, float metal) => Both(Global("_RoomGIGloss", matt), Global("_RoomGIMetal", metal));
            Action Traced() => Both(NeutralGrade(), GIMode(0), Bounce(1f));
            return RoomShots("roomgloss", !string.IsNullOrEmpty(Opt("export")), new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_gloss", () => Gloss(1f, 0f)),
                ("c_gloss_metal", () => Gloss(1f, 1f)),
                ("d_metal", () => Gloss(0f, 1f)),
                ("e_matte_mirrors", () => MirrorsOnMatte()),
                ("f_agx", Traced),
                ("g_agx_gloss", () => Both(Traced(), Gloss(1f, 1f))),
                ("h_agx_no_occlusion", () => Both(Traced(), NoOcclusion())),
                ("i_agx_gloss_no_occlusion", () => Both(Traced(), Gloss(1f, 1f), NoOcclusion())),
            }, null, 0, 2);
        }

        /// <summary>The scenario "now": the room as the game draws it, from three of its corners.</summary>
        internal IEnumerator NowScenario() => RoomShots("now", false, new (string, Func<Action>)[] { ("now", () => null) }, null, 0, 3);

        /// <summary>
        /// The scenario "audit" (what the review of the rendering report's steps asked): the size-aware shadows with the
        /// lamps' bias as it is, 3.5 and 7 times it (the pipeline takes the bias in texels of the filter, and gives a
        /// size-aware light a filter of one texel where the old one had 3.5), and the old filter with freshly drawn shadow
        /// maps; then the dirt the surfaces gather in corners (it reads the occlusion picture, which is now three times
        /// wider): off, and under the old occlusion with and without it.
        /// </summary>
        internal IEnumerator AuditScenario()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var pcss = typeof(UniversalRenderPipelineAsset).GetProperty("additionalLightShadowsPCSS", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            Action Filter(bool sizeAware)
            {
                if (pcss == null || asset == null) return null;
                object was = pcss.GetValue(asset);
                pcss.SetValue(asset, sizeAware);
                ShadowCache.Invalidate();
                return () => { pcss.SetValue(asset, was); ShadowCache.Invalidate(); };
            }
            Action Bias(float k)
            {
                var was = Object.FindObjectsByType<Light>().Where(x => x.type != LightType.Directional && x.shadows != LightShadows.None).Select(x => (x, x.shadowBias, x.shadowNormalBias)).ToList();
                foreach (var (x, b, n) in was) { x.shadowBias = b * k; x.shadowNormalBias = n * k; }
                ShadowCache.Invalidate();
                Log($"audit: bias ×{k:0.0} on {was.Count} lights");
                return () => { foreach (var (x, b, n) in was) if (x != null) { x.shadowBias = b; x.shadowNormalBias = n; } ShadowCache.Invalidate(); };
            }
            string[] all = { "" };
            Action OldOcclusion() => Both(SsaoParam("Mode", "SSAO"), SsaoParam("Radius", 0.38f), SsaoParam("Intensity", 0.5f), SsaoParam("DirectLightingStrength", 0.32f));
            return RoomShots("audit", false, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_bias_x35", () => Bias(3.5f)),
                ("c_bias_x7", () => Bias(7f)),
                ("d_old_filter_fresh", () => Both(Filter(false), Bias(1f / RoomLight.SizeAwareBias))), // (the lights' bias is scaled for the size-aware filter)
                ("e_corner_dirt_off", () => Mat(all, "_Corners", v => 0f)),
                ("f_old_occlusion", OldOcclusion),
                ("g_old_occlusion_dirt_off", () => Both(OldOcclusion(), Mat(all, "_Corners", v => 0f))),
            }, null, 0, 2);
        }

        /// <summary>A number of the materials whose names hold one of <paramref name="names"/>, for a while (shared materials: what the house wears).</summary>
        internal Action Mat(string[] names, string property, Func<float, float> change)
        {
            var old = new Dictionary<Material, float>();
            int id = Shader.PropertyToID(property);
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || !m.HasProperty(id) || !names.Any(n => m.name.Contains(n))) continue;
                    old[m] = m.GetFloat(id);
                    m.SetFloat(id, change(old[m]));
                }
            Log($"finish: {property} changed on {old.Count} materials ({string.Join(", ", old.Keys.Take(6).Select(m => $"{m.name} {old[m]:0.00}→{m.GetFloat(id):0.00}"))})");
            return () => { foreach (var (m, v) in old) if (m != null) m.SetFloat(id, v); };
        }

        /// <summary>The lens's defects (chromatic aberration, distortion) off for a while; with <paramref name="grain"/> the film grain too.</summary>
        internal static Action NoLens(bool grain)
        {
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile == null) return null;
            var undo = new List<Action>();
            void Zero(FloatParameter p) { float was = p.value; bool on = p.overrideState; p.Override(0f); undo.Add(() => { p.value = was; p.overrideState = on; }); }
            if (profile.TryGet<ChromaticAberration>(out var ca)) Zero(ca.intensity);
            if (profile.TryGet<LensDistortion>(out var ld)) Zero(ld.intensity);
            if (grain && profile.TryGet<FilmGrain>(out var fg)) Zero(fg.intensity);
            return () => { foreach (var u in undo) u(); };
        }

        /// <summary>The bloom's strength and threshold for a while.</summary>
        internal static Action BloomAt(float intensity, float threshold, float clamp = -1f)
        {
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile == null || !profile.TryGet<Bloom>(out var bloom)) return null;
            float wasI = bloom.intensity.value, wasT = bloom.threshold.value;
            bool onI = bloom.intensity.overrideState, onT = bloom.threshold.overrideState;
            bloom.intensity.Override(intensity);
            bloom.threshold.Override(threshold);
            float wasC = bloom.clamp.value;
            bool onC = bloom.clamp.overrideState;
            if (clamp > 0f) bloom.clamp.Override(clamp);
            return () =>
            {
                bloom.intensity.value = wasI; bloom.threshold.value = wasT; bloom.intensity.overrideState = onI; bloom.threshold.overrideState = onT;
                bloom.clamp.value = wasC; bloom.clamp.overrideState = onC;
            };
        }

        /// <summary>
        /// The scenario "finish" (steps 7–9 of the rendering report), the same room from two corners: as now; the floors
        /// polished as a hospital's are (the vinyl's smoothness 0.62 → 0.8) with more break-up of the gloss; the project's own
        /// shading (multi-scatter, specular anti-aliasing) and the lamps' highlights as rectangles; both; then the lens's
        /// defects off, and the bloom off and stronger.
        /// </summary>
        internal IEnumerator FinishScenario()
        {
            string[] floors = { "Floor", "Vinyl", "Terrazzo" };
            Action Gloss(float k, float relief) => Both(Mat(floors, "_Smoothness", v => v * k), Mat(floors, "_Relief", v => relief));
            Action Ours() => Both(Global("_StealthBrdf", 1f), Global("_StealthArea", 1f));
            return RoomShots("finish", false, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_floor_gloss", () => Gloss(1.3f, 0.35f)),
                ("c_own_shading", () => Global("_StealthBrdf", 1f)),
                ("d_own_shading_panels", Ours),
                ("e_gloss_and_panels", () => Both(Gloss(1.3f, 0.35f), Ours())),
                ("f_gloss_strong_and_panels", () => Both(Gloss(1.5f, 0.5f), Ours())),
                ("g_no_lens_defects", () => NoLens(false)),
                ("h_no_lens_no_grain", () => NoLens(true)),
                ("i_bloom_off", () => BloomAt(0f, 1.2f)),
                ("j_bloom_wide", () => BloomAt(0.5f, 1f)),
            }, null, 2, 2);
        }

        /// <summary>The grade's exposure (stops) for a while.</summary>
        internal static Action Exposure(float value)
        {
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile == null || !profile.TryGet<ColorAdjustments>(out var color)) return null;
            float was = color.postExposure.value;
            bool on = color.postExposure.overrideState;
            color.postExposure.Override(value);
            return () => { color.postExposure.value = was; color.postExposure.overrideState = on; };
        }

        /// <summary>One lit room of a new house from a corner, in each variant; then, with <paramref name="export"/>, written out.</summary>
        internal IEnumerator RoomShots(string tag, bool export, (string, Func<Action>)[] variants, Func<int, IEnumerator> then = null, int rounds = 0, int views = 1)
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            MeshBatcher.KeepReadable = export; // (the house built next keeps its merged meshes in system memory: the export reads them)
            // (PROBEBACK=0: the sideways light gathered at the probe itself, as until 2026-12-23; other metres — to compare)
            if (float.TryParse(Opt("probeback"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float probeBack)) RoomRadiosity.Back = probeBack;
            RoomRadiosity.NoTail = !string.IsNullOrEmpty(Opt("notail")); // (NOTAIL=1: the bounce as it was solved until 2026-12-22, to compare)
            // (GIMODE=1: the rooms solved without their furniture, 2: without their finishes' colours too; NODRESS=1: no light of
            // screens, equipment or windows — to see what each gives the room against a traced picture)
            if (int.TryParse(Opt("gimode"), out int giMode)) RoomGIField.GIMode = giMode;
            // (ROUNDS=n: the solve's rounds — 1 is the first bounce alone; with NOTAIL=1 the bounces one by one, beside a
            // picture traced with as many (ROOMREF_BOUNCES). WINDOWALBEDO=0..1: the grey of an outer window's part of its wall)
            if (int.TryParse(Opt("rounds"), out int giRounds)) RoomRadiosity.Rounds = giRounds;
            if (float.TryParse(Opt("windowalbedo"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float pane)) RoomGIField.WindowAlbedo = pane;
            RoomGIField.ShutGlassDoors = !string.IsNullOrEmpty(Opt("shutglass")); // (SHUTGLASS=1: no bounce through the doors of glass)
            var kind = Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Hospital;
            var want = (Arg("-kinds") ?? "Lab").Split(',');
            int corner = int.TryParse(Arg("-corner"), out int cn) ? cn : 0;
            yield return new WaitForSeconds(6f);
            var before = ActiveLevel.Layout;
            GameManager.Instance.StartHouseServer(kind);
            float t0 = Time.realtimeSinceStartup;
            while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            yield return new WaitForSeconds(8f);
            var l = ActiveLevel.Layout;
            if (l == null || l == before) { Log("roomexport: the house did not load"); yield break; }
            Tweaks();
            var lit = RoomGIField.Burning(l);
            // (with -at: a room that holds such a piece, if any of the kind does)
            string at = Opt("at");
            bool Holds(PlanRoom r) => !string.IsNullOrEmpty(at) && l.Props.Any(p => p.Kind.ToString().IndexOf(at, StringComparison.OrdinalIgnoreCase) >= 0 && l.RoomAt(p.Position) == r);
            bool dark = !string.IsNullOrEmpty(Opt("dark")); // (DARK=1: a room of the kind with its lamps off — what comes in from next door)
            var room = l.Rooms.Where(r => want.Contains(r.Type.ToString()) && r.Levels == 1 && r.Id < lit.Length && lit[r.Id] != dark)
                .OrderByDescending(Holds).ThenByDescending(r => r.Area).FirstOrDefault();
            if (room == null) { Log($"roomexport: no {(dark ? "dark" : "lit")} room of the kind; the house has {string.Join(", ", l.Rooms.GroupBy(r => r.Type).Select(g => $"{g.Key} x{g.Count()}"))}"); yield break; }
            var from = CornersOf(l, room).Skip(corner).FirstOrDefault();
            if (from == default) from = CornersOf(l, room).FirstOrDefault();
            var target = room.Center + Vector3.up * 0.9f;
            if (!string.IsNullOrEmpty(at))
            {
                if (StandAt(l, room, at, out var stand, out var look)) { from = stand; target = look; }
                else Log($"roomexport: no {at} in a lit room of the kind; its rooms hold {string.Join(", ", l.Props.Where(p => l.RoomAt(p.Position) is { } pr && want.Contains(pr.Type.ToString())).Select(p => p.Kind.ToString()).Distinct())}");
            }
            s_ShotRoom = room;
            LookFrom(from, target);
            Log($"roomexport: house seed {l.Seed}, room {room.Type} {room.Id}, {room.Area:0} m², bounds {room.Bounds}, floor {room.Floor}");
            yield return new WaitForSeconds(2.5f);
            // (after the eye has come up into the house: the style writes the screens' glow again while it does)
            if (!string.IsNullOrEmpty(Opt("nodress"))) { Dressing(false); yield return new WaitForSeconds(3f); }
            foreach (var (name, on) in variants)
            {
                var undo = on();
                yield return new WaitForSeconds(3.5f); // (changed surfaces are read a second later, then solved)
                for (float w = 0f; RoomGIField.GIBusy && w < 40f; w += Time.unscaledDeltaTime) yield return null;
                yield return new WaitForSeconds(0.5f);
                yield return Shot(name);
                // (the same variant from the room's other corners)
                int view = 1;
                foreach (var other in CornersOf(l, room))
                {
                    if (view >= views) break;
                    if ((other - from).sqrMagnitude < 4f) continue;
                    LookFrom(other, room.Center + Vector3.up * 0.9f);
                    yield return new WaitForSeconds(1.2f);
                    yield return Shot($"{name}_view{++view}");
                }
                if (view > 1) { LookFrom(from, target); yield return new WaitForSeconds(0.5f); }
                // what the variant costs: the frame's time over a second (the same view for every variant)
                float spent = 0f;
                int frames = 0;
                for (; spent < 1f; frames++) { spent += Time.unscaledDeltaTime; yield return null; }
                Log($"{tag}: [{name}] {spent / frames * 1000f:0.00} ms a frame");
                undo?.Invoke();
            }
            if (then != null) yield return then(room.Id);
            // what each variant costs: the median frame over 2.5 s of the same view, the variants in turn, several rounds
            // (one reading after a shot says nothing: the frame wanders by milliseconds with what else the machine does)
            var cost = variants.Select(_ => new List<float>()).ToArray();
            var times = new List<float>();
            for (int round = 0; round < rounds; round++)
                for (int v = 0; v < variants.Length; v++)
                {
                    var undo = variants[v].Item2();
                    yield return new WaitForSeconds(0.8f);
                    times.Clear();
                    for (float spent = 0f; spent < 2.5f; spent += Time.unscaledDeltaTime) { times.Add(Time.unscaledDeltaTime * 1000f); yield return null; }
                    times.Sort();
                    cost[v].Add(times[times.Count / 2]);
                    undo?.Invoke();
                }
            for (int v = 0; v < variants.Length && rounds > 0; v++)
                Log($"{tag}: cost [{variants[v].Item1}] median frame {string.Join(" / ", cost[v].Select(c => c.ToString("0.00")))} ms");

            if (!export) { MeshBatcher.KeepReadable = false; Log($"{tag}: done"); yield break; }
            string dir = Path.Combine(Auto.ShotDir, "room");
            Directory.CreateDirectory(dir);
            // the textures at their full size (the streamer keeps what the eye needs only)
            // (through the flag: ScreenSmoothing sets the streamer every frame)
            bool streamed = DevFlags.NoStreaming;
            DevFlags.NoStreaming = true;
            yield return new WaitForSeconds(3f);
            try { ExportRoom(l, room, dir); }
            catch (Exception e) { Log($"roomexport: FAIL — {e}"); }
            // (the solve's own account of the room: where its lamps' light lands, what its surfaces send on)
            var balance = RoomGIField.BalanceOf(room.Id, out int burning, out float given);
            if (balance != null)
            {
                float lands = 0f, sent = 0f;
                for (int b = 0; b < balance.GetLength(0); b++) { lands += balance[b, 1]; sent += balance[b, 2]; }
                Log(FormattableString.Invariant($"roomexport: solve, {burning} lamps giving {given:0.00}: {lands:0.00} lands, {sent:0.00} is sent on; gi mode {RoomGIField.GIMode}, tail {!RoomRadiosity.NoTail}, rounds {RoomRadiosity.Rounds}, window {RoomGIField.WindowAlbedo:0.##}, probes back {RoomRadiosity.Back:0.###}, glass door sides {RoomGIField.GlassDoorSides}"));
                for (int b = 0; b < balance.GetLength(0); b++)
                    Log(FormattableString.Invariant($"roomexport: solve, {RoomRadiosity.Room.BalanceKinds[b]}: {balance[b, 0]:0.0} m², {balance[b, 1]:0.000} lands, {balance[b, 2]:0.000} sent on"));
            }
            // (the same in finer bands, with what each sends in one bounce to the ceiling at five places off the lamp:
            // Logs/onelamp/landing.py casts the same at the exported meshes)
            var offsets = new[] { new Vector2(-0.6f, 0f), new Vector2(-1.2f, 0.6f), new Vector2(-2.2f, 0f), new Vector2(-3.5f, 1f), new Vector2(-4.5f, -2f) };
            var bands = RoomGIField.BandsOf(room.Id, offsets, out var lampAt);
            if (bands != null)
            {
                Log($"roomexport: read, {RoomGIField.LastSolveInfo}");
                Log(FormattableString.Invariant($"roomexport: bands, lamp at {lampAt.x:0.00}, {lampAt.y:0.00}, {lampAt.z:0.00}: area, lands, sent on, then to the ceiling at each place"));
                for (int b = 0; b < bands.GetLength(0); b++)
                    Log(FormattableString.Invariant($"roomexport: band {RoomRadiosity.Room.BandNames[b]}: {bands[b, 0]:0.0} m², {bands[b, 1]:0.000}, {bands[b, 2]:0.000} | {bands[b, 3]:0.0000} {bands[b, 4]:0.0000} {bands[b, 5]:0.0000} {bands[b, 6]:0.0000} {bands[b, 7]:0.0000}"));
            }
            DevFlags.NoStreaming = streamed;
            MeshBatcher.KeepReadable = false;
            Log("roomexport: done");
        }

        [Serializable] class ExMesh { public string name; public int vertices, indices; public long offset; public int[] materials, counts; public bool shadows, shadowOnly; }
        [Serializable] class ExMaterial
        {
            public string name, shader, baseMap, bumpMap, maskMap, emissionMap;
            public float[] baseColor, emission, tile;
            public float smoothness, metallic, bumpScale, queue;
            public bool surface, cutout, twoSided;
        }
        [Serializable] class ExLight
        {
            public string name, type, cookie;
            public float[] position, forward, color, panelCenter, panelSize;
            public float intensity, range, spotAngle, innerSpotAngle, up, shape;
            public bool shadows, roomLamp;
            public int room;
        }
        /// <summary>
        /// A point of the room seen through one pixel (from the top left), and the light the game puts on it there, linear, as
        /// lamps give it: <c>total</c> — what the room's probes carry (the bounce and the carried fixtures' own light),
        /// <c>direct</c> — the carried fixtures' part of it, <c>drawn</c> — the lights the engine draws (inverse square, range,
        /// cone or cookie, cosine; none through a collider between). The path tracer reads its own light at the same pixel.
        /// </summary>
        [Serializable] class ExSample { public int x, y; public float[] position, normal, total, direct, drawn; public string on; }
        [Serializable] class ExScene
        {
            public List<ExSample> samples = new();
            public int seed, room, width, height;
            public string roomType, tonemap;
            public float[] boundsMin, boundsMax, eye, forward, up, ambient;
            public float fov, postExposure, floorY, wallHeight;
            public List<ExMesh> meshes = new();
            public List<ExMaterial> materials = new();
            public List<ExLight> lights = new();
        }

        internal static float[] F(Vector3 v) => new[] { v.x, v.y, v.z };
        internal static float[] F(Color c) => new[] { c.r, c.g, c.b, c.a };

        internal void ExportRoom(LevelLayout l, PlanRoom room, string dir)
        {
            float y0 = LevelLayout.FloorY(room.Floor);
            const float Margin = 2.5f;
            var box = new Bounds();
            box.SetMinMax(new Vector3(room.Bounds.xMin - Margin, y0 - 0.6f, room.Bounds.yMin - Margin),
                new Vector3(room.Bounds.xMax + Margin, y0 + LevelMetrics.FloorHeight + 0.3f, room.Bounds.yMax + Margin));
            var cam = Me.Camera;
            var scene = new ExScene
            {
                seed = l.Seed, room = room.Id, roomType = room.Type.ToString(), width = Screen.width, height = Screen.height,
                boundsMin = F(box.min), boundsMax = F(box.max), eye = F(cam.transform.position), forward = F(cam.transform.forward), up = F(cam.transform.up),
                fov = cam.fieldOfView, ambient = F(RenderSettings.ambientLight.linear), floorY = y0, wallHeight = LevelMetrics.WallHeight,
            };
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile != null)
            {
                if (profile.TryGet<ColorAdjustments>(out var ca)) scene.postExposure = ca.postExposure.value;
                if (profile.TryGet<Tonemapping>(out var tm)) scene.tonemap = tm.mode.value.ToString();
            }

            var textures = new Dictionary<Texture, string>();
            string Tex(Material m, string property, bool normal)
            {
                if (!m.HasProperty(property)) return null;
                var t = m.GetTexture(property) as Texture2D;
                if (t == null || t.width <= 4) return null; // (the 1×1 defaults: white, bump, grey)
                if (textures.TryGetValue(t, out var file)) return file;
                file = $"tex_{textures.Count:000}_{new string(t.name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray())}.png";
                try { WriteTexture(t, Path.Combine(dir, file), normal); }
                catch (Exception e) { Log($"roomexport: texture {t.name}: {e.Message}"); file = null; }
                return textures[t] = file;
            }

            var materialIds = new Dictionary<(Material, Color, Color), int>();
            var block = new MaterialPropertyBlock();
            int IdOf(Renderer r, Material m)
            {
                if (m == null) return -1;
                Color baseOver = default, glowOver = default;
                if (r.HasPropertyBlock())
                {
                    r.GetPropertyBlock(block);
                    if (block.HasColor("_BaseColor")) { baseOver = block.GetColor("_BaseColor"); baseOver.a = Mathf.Max(baseOver.a, 1e-3f); }
                    if (block.HasColor("_EmissionColor")) { glowOver = block.GetColor("_EmissionColor"); glowOver.a = 1f; }
                }
                var key = (m, baseOver, glowOver);
                if (materialIds.TryGetValue(key, out int id)) return id;
                var e = new ExMaterial { name = m.name, shader = m.shader != null ? m.shader.name : "", queue = m.renderQueue, surface = m.shader != null && m.shader.name == "Stealth/Surface" };
                var c = baseOver.a > 0f ? baseOver : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                e.baseColor = F(c.linear);
                e.baseColor[3] = c.a;
                e.smoothness = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.5f;
                e.metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                e.bumpScale = m.HasProperty("_BumpScale") ? m.GetFloat("_BumpScale") : 1f;
                e.cutout = m.IsKeywordEnabled("_ALPHATEST_ON");
                e.twoSided = m.HasProperty("_Cull") && m.GetFloat("_Cull") < 1.5f;
                e.baseMap = Tex(m, "_BaseMap", false);
                e.bumpMap = Tex(m, "_BumpMap", true);
                e.maskMap = Tex(m, "_MetallicGlossMap", false);
                var st = m.HasProperty("_BaseMap") ? m.GetVector("_BaseMap_ST") : new Vector4(1f, 1f, 0f, 0f);
                e.tile = new[] { st.x, st.y, st.z, st.w };
                bool glows = glowOver.a > 0f || (m.HasProperty("_EmissionColor") && (m.IsKeywordEnabled("_EMISSION") || !e.surface && m.GetColor("_EmissionColor").maxColorComponent > 0f && !m.HasProperty("_Smoothness")));
                if (glows)
                {
                    var g = glowOver.a > 0f ? glowOver : m.GetColor("_EmissionColor");
                    e.emission = new[] { g.r, g.g, g.b }; // (an HDR colour is linear as it is)
                    e.emissionMap = Tex(m, "_EmissionMap", false);
                }
                materialIds[key] = id = scene.materials.Count;
                scene.materials.Add(e);
                return id;
            }

            int unread = 0, outside = 0;
            using (var bin = new BinaryWriter(File.Create(Path.Combine(dir, "meshes.bin"))))
            {
                foreach (var r in Object.FindObjectsByType<MeshRenderer>())
                {
                    if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || !r.bounds.Intersects(box)) continue;
                    string root = r.transform.root.name;
                    if (root.StartsWith("City") || root.StartsWith("Outside") || root.StartsWith("Basement") || root.StartsWith("Sewer")) continue;
                    if (r.GetComponentInParent<Stealth.Player.PlayerController>() != null) continue;
                    var mesh = r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                    if (mesh == null) continue;
                    if (!ReadMesh(mesh, out var v, out var n, out var uv, out var subs)) { unread++; Log($"roomexport: cannot read mesh '{mesh.name}' of {r.name} ({mesh.vertexCount} verts)"); continue; }
                    var world = r.localToWorldMatrix;
                    var normalWorld = world.inverse.transpose;
                    bool flip = world.determinant < 0f;
                    for (int i = 0; i < v.Length; i++)
                    {
                        v[i] = world.MultiplyPoint3x4(v[i]);
                        n[i] = normalWorld.MultiplyVector(n[i]).normalized;
                    }
                    // the triangles in the box only, their vertices renumbered
                    var map = new int[v.Length];
                    Array.Fill(map, -1);
                    var keptV = new List<int>();
                    var keptI = new List<int>();
                    var mats = r.sharedMaterials;
                    var em = new ExMesh { name = r.name, shadows = r.shadowCastingMode != ShadowCastingMode.Off, shadowOnly = r.shadowCastingMode == ShadowCastingMode.ShadowsOnly };
                    var matList = new List<int>();
                    var countList = new List<int>();
                    for (int s = 0; s < subs.Length; s++)
                    {
                        var t = subs[s];
                        int kept = 0;
                        for (int i = 0; i + 2 < t.Length; i += 3)
                        {
                            var tri = new Bounds(v[t[i]], Vector3.zero);
                            tri.Encapsulate(v[t[i + 1]]);
                            tri.Encapsulate(v[t[i + 2]]);
                            if (!tri.Intersects(box)) continue;
                            for (int c = 0; c < 3; c++)
                            {
                                int vi = t[i + (flip ? 2 - c : c)];
                                if (map[vi] < 0) { map[vi] = keptV.Count; keptV.Add(vi); }
                                keptI.Add(map[vi]);
                            }
                            kept += 3;
                        }
                        if (kept == 0) continue;
                        matList.Add(em.shadowOnly ? -1 : IdOf(r, mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null));
                        countList.Add(kept);
                    }
                    if (keptI.Count == 0) { outside++; continue; }
                    em.vertices = keptV.Count;
                    em.indices = keptI.Count;
                    em.offset = bin.BaseStream.Position;
                    em.materials = matList.ToArray();
                    em.counts = countList.ToArray();
                    foreach (int vi in keptV) { bin.Write(v[vi].x); bin.Write(v[vi].y); bin.Write(v[vi].z); }
                    foreach (int vi in keptV) { bin.Write(n[vi].x); bin.Write(n[vi].y); bin.Write(n[vi].z); }
                    foreach (int vi in keptV) { bin.Write(uv[vi].x); bin.Write(uv[vi].y); }
                    foreach (int i in keptI) bin.Write(i);
                    scene.meshes.Add(em);
                }
            }

            var lampOf = RoomLight.All.Where(x => x != null && x.Lamp != null).ToDictionary(x => x.Lamp, x => x);
            foreach (var light in Object.FindObjectsByType<Light>())
            {
                if (!light.enabled || !light.gameObject.activeInHierarchy || light.intensity <= 0f) continue;
                if (light.type != LightType.Point && light.type != LightType.Spot) continue;
                if (light.GetComponentInParent<Stealth.Player.PlayerController>() != null) continue;
                var at = light.transform.position;
                var reach = box;
                reach.Expand(2f * Mathf.Min(light.range, 6f));
                if (!reach.Contains(at)) continue;
                var c = light.color.linear;
                if (light.useColorTemperature) c *= Mathf.CorrelatedColorTemperatureToRGB(light.colorTemperature);
                var e = new ExLight
                {
                    name = light.name, type = light.type.ToString(), position = F(at), forward = F(light.transform.forward), color = new[] { c.r, c.g, c.b },
                    intensity = light.intensity, range = light.range, spotAngle = light.spotAngle, innerSpotAngle = light.innerSpotAngle,
                    shadows = light.shadows != LightShadows.None, room = -1,
                };
                if (lampOf.TryGetValue(light, out var lamp))
                {
                    e.roomLamp = true;
                    e.room = lamp.Room;
                    e.cookie = light.cookie == null ? "" : light.cookie == lamp.PoolCookie ? "pool" : light.cookie == lamp.SoftCookie ? "soft" : light.cookie == lamp.Cookie ? "hard" : light.cookie.name;
                    e.up = e.cookie == "hard" ? 0f : LightMath.SoftCeilingShare;
                    e.shape = e.cookie == "pool" ? LightMath.PanelShape : 0f; // (the trial's flat panel: the reference draws the same shape)
                    var panels = (lamp.Panels ?? Array.Empty<Renderer>()).Where(p => p != null).ToList();
                    if (panels.Count > 0)
                    {
                        var pb = panels[0].bounds;
                        foreach (var p in panels) pb.Encapsulate(p.bounds);
                        e.panelCenter = F(pb.center);
                        e.panelSize = F(pb.size);
                    }
                }
                else e.cookie = light.cookie != null ? light.cookie.name : "";
                scene.lights.Add(e);
            }
            // the fixtures the room's solved light carries (RoomLight.CarriedNow: no Light drawn for them) light the room all
            // the same: without them the path tracer lit a grid room with the one or two fixtures that had lights of their
            // own (found 2026-12-22: a lab of 12 fixtures rendered with 1)
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.Dead || lamp.Output.maxColorComponent <= 0f) continue;
                var own = lamp.Lamp != null ? lamp.Lamp : lamp.GetComponentInChildren<Light>(true);
                if (own != null && own.enabled && own.gameObject.activeInHierarchy && own.intensity > 0f && scene.lights.Any(x => x.roomLamp && (new Vector3(x.position[0], x.position[1], x.position[2]) - own.transform.position).sqrMagnitude < 1e-4f)) continue;
                var at = own != null ? own.transform.position : lamp.transform.position;
                float range = own != null ? own.range : 8f;
                var reach = box;
                reach.Expand(2f * Mathf.Min(range, 6f));
                if (!reach.Contains(at)) continue;
                // (as bright as a fixture drawn as a light: LightSource.Show gives that one the look's scale and the pool's
                // share over RoomLight.Output, as PanelLights.Write gives the carried ones in the game's own shading)
                var o = lamp.Output * (LightSource.VisualScale * (LightSource.LampPool > 0f ? LightMath.PoolGain(LightSource.LampPool) : 1f));
                float power = Mathf.Max(o.maxColorComponent, 1e-6f);
                var e = new ExLight
                {
                    name = lamp.name + " (carried)", type = LightType.Point.ToString(), position = F(at), forward = F(Vector3.right), color = new[] { o.r / power, o.g / power, o.b / power },
                    intensity = power, range = range, spotAngle = 30f, innerSpotAngle = 21.8f, shadows = true, roomLamp = true, room = lamp.Room,
                    cookie = "pool", up = LightMath.SoftCeilingShare, shape = LightMath.PanelShape,
                };
                var panels = (lamp.Panels ?? Array.Empty<Renderer>()).Where(p => p != null).ToList();
                if (panels.Count > 0)
                {
                    var pb = panels[0].bounds;
                    foreach (var p in panels) pb.Encapsulate(p.bounds);
                    e.panelCenter = F(pb.center);
                    e.panelSize = F(pb.size);
                }
                scene.lights.Add(e);
            }
            // the game's light at a grid of points the eye sees, to set beside the path tracer's at the same pixels
            const int Across = 48, Down = 27;
            // (a lamp the light budget has put out stays enabled with nothing to light: a panel's light is in the probes then)
            var drawnLights = Object.FindObjectsByType<Light>().Where(x => x != null && x.enabled && x.gameObject.activeInHierarchy && x.intensity > 0f && x.cullingMask != 0
                && (x.type == LightType.Point || x.type == LightType.Spot) && x.GetComponentInParent<Stealth.Player.PlayerController>() == null).ToList();
            int still = ~LevelMetrics.MovingMask; // (players, robots and loose things are not in the export)
            for (int sy = 0; sy < Down; sy++)
                for (int sx = 0; sx < Across; sx++)
                {
                    var pixel = new Vector3((sx + 0.5f) / Across * Screen.width, (sy + 0.5f) / Down * Screen.height, 0f);
                    if (!Physics.Raycast(cam.ScreenPointToRay(pixel), out var hit, 60f, still, QueryTriggerInteraction.Ignore)) continue;
                    if (!RoomGIField.LightAt(hit.point, hit.normal, out var total, out var direct)) continue;
                    var drawn = Vector3.zero;
                    var off = hit.point + hit.normal * 0.03f;
                    foreach (var light in drawnLights)
                    {
                        var to = light.transform.position - hit.point;
                        float dist = to.magnitude, facing = Vector3.Dot(hit.normal, to) / Mathf.Max(dist, 1e-4f);
                        if (facing <= 0f || dist >= light.range) continue;
                        float shape = light.type == LightType.Spot ? LightMath.SpotFactor(Vector3.Angle(-to, light.transform.forward), light.innerSpotAngle, light.spotAngle)
                            : !lampOf.TryGetValue(light, out var lamp) || light.cookie == null ? 1f
                            : light.cookie == lamp.PoolCookie ? LightMath.PoolCookie(-to.y / dist, LightMath.SoftCeilingShare)
                            : LightMath.Cookie(-to.y / dist, light.cookie == lamp.Cookie ? 0f : LightMath.SoftCeilingShare);
                        // (the engine's fade: inverse square, cut smoothly at the range — with no nearest distance)
                        float far = dist * dist / (light.range * light.range), window = Mathf.Clamp01(1f - far * far);
                        float e = light.intensity * window * window / Mathf.Max(dist * dist, 1e-4f) * shape * facing;
                        // (a lamp drawn without a shadow map is hidden by nothing; the line stops short of the lamp: its own fitting is no shadow)
                        if (e <= 1e-5f || (light.shadows != LightShadows.None
                            && Physics.Linecast(off, light.transform.position - to / dist * Mathf.Min(0.25f, dist * 0.5f), still, QueryTriggerInteraction.Ignore))) continue;
                        var c = light.color.linear;
                        if (light.useColorTemperature) c *= Mathf.CorrelatedColorTemperatureToRGB(light.colorTemperature);
                        drawn += new Vector3(c.r, c.g, c.b) * e;
                    }
                    scene.samples.Add(new ExSample
                    {
                        x = Mathf.FloorToInt(pixel.x), y = Screen.height - 1 - Mathf.FloorToInt(pixel.y), position = F(hit.point), normal = F(hit.normal),
                        total = F(total), direct = F(direct), drawn = F(drawn), on = hit.collider.transform.parent != null ? $"{hit.collider.transform.parent.name}/{hit.collider.name}" : hit.collider.name,
                    });
                }
            File.WriteAllText(Path.Combine(dir, "scene.json"), JsonUtility.ToJson(scene, true));
            Log($"roomexport: {scene.meshes.Count} meshes ({scene.meshes.Sum(m => m.indices / 3)} triangles), {scene.materials.Count} materials, {textures.Count} textures, {scene.lights.Count} lights ({scene.lights.Count(x => x.roomLamp && x.room == room.Id)} lamps of the room); {unread} meshes not read, {outside} with nothing in the box → {dir}");
        }

        /// <summary>A mesh's places, normals, first UVs and triangles per submesh: from its copy in system memory, else read back from the card.</summary>
        internal static bool ReadMesh(Mesh mesh, out Vector3[] v, out Vector3[] n, out Vector2[] uv, out int[][] subs)
        {
            v = null; n = null; uv = null; subs = null;
            if (mesh.isReadable)
            {
                v = mesh.vertices;
                n = mesh.normals;
                uv = mesh.uv;
                subs = new int[mesh.subMeshCount][];
                for (int s = 0; s < subs.Length; s++) subs[s] = mesh.GetTopology(s) == MeshTopology.Triangles ? mesh.GetTriangles(s) : Array.Empty<int>();
            }
            else
            {
                try
                {
                    int count = mesh.vertexCount;
                    v = new Vector3[count];
                    n = new Vector3[count];
                    uv = new Vector2[count];
                    var streams = new Dictionary<int, byte[]>();
                    byte[] Stream(int s)
                    {
                        if (streams.TryGetValue(s, out var data)) return data;
                        using var vb = mesh.GetVertexBuffer(s);
                        data = new byte[vb.count * vb.stride];
                        vb.GetData(data);
                        return streams[s] = data;
                    }
                    foreach (var a in mesh.GetVertexAttributes())
                    {
                        if (a.attribute != VertexAttribute.Position && a.attribute != VertexAttribute.Normal && a.attribute != VertexAttribute.TexCoord0) continue;
                        var data = Stream(a.stream);
                        int stride = mesh.GetVertexBufferStride(a.stream), offset = mesh.GetVertexAttributeOffset(a.attribute);
                        for (int i = 0; i < count; i++)
                        {
                            int at = i * stride + offset;
                            float x = Read(data, at, a.format, 0), y = Read(data, at, a.format, 1), z = a.dimension > 2 ? Read(data, at, a.format, 2) : 0f;
                            if (a.attribute == VertexAttribute.Position) v[i] = new Vector3(x, y, z);
                            else if (a.attribute == VertexAttribute.Normal) n[i] = new Vector3(x, y, z);
                            else uv[i] = new Vector2(x, y);
                        }
                    }
                    using var ib = mesh.GetIndexBuffer();
                    var all = new int[ib.count];
                    if (mesh.indexFormat == IndexFormat.UInt16)
                    {
                        var raw = new ushort[ib.count];
                        ib.GetData(raw);
                        for (int i = 0; i < raw.Length; i++) all[i] = raw[i];
                    }
                    else ib.GetData(all);
                    subs = new int[mesh.subMeshCount][];
                    for (int s = 0; s < subs.Length; s++)
                    {
                        var d = mesh.GetSubMesh(s);
                        if (d.topology != MeshTopology.Triangles) { subs[s] = Array.Empty<int>(); continue; }
                        subs[s] = new int[d.indexCount];
                        for (int i = 0; i < d.indexCount; i++) subs[s][i] = all[d.indexStart + i] + d.baseVertex;
                    }
                }
                catch (Exception) { return false; }
            }
            if (v == null || v.Length == 0) return false;
            if (n == null || n.Length != v.Length) n = new Vector3[v.Length];
            if (uv == null || uv.Length != v.Length) uv = new Vector2[v.Length];
            return true;
        }

        internal static float Read(byte[] data, int at, VertexAttributeFormat format, int component) => format switch
        {
            VertexAttributeFormat.Float32 => BitConverter.ToSingle(data, at + component * 4),
            VertexAttributeFormat.Float16 => Mathf.HalfToFloat(BitConverter.ToUInt16(data, at + component * 2)),
            VertexAttributeFormat.UNorm8 => data[at + component] / 255f,
            VertexAttributeFormat.SNorm8 => Mathf.Max((sbyte)data[at + component] / 127f, -1f),
            VertexAttributeFormat.UNorm16 => BitConverter.ToUInt16(data, at + component * 2) / 65535f,
            VertexAttributeFormat.SNorm16 => Mathf.Max(BitConverter.ToInt16(data, at + component * 2) / 32767f, -1f),
            _ => 0f,
        };

        /// <summary>A texture as a PNG (at most 2048 across): colours as they are stored, a normal map unpacked to plain x, y, z.</summary>
        internal static void WriteTexture(Texture2D t, string path, bool normal)
        {
            int w = Mathf.Min(t.width, 2048), h = Mathf.Max(1, t.height * w / t.width);
            bool srgb = !normal && GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(t, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            if (normal)
            {
                var px = copy.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    float x = px[i].r / 255f * (px[i].a / 255f) * 2f - 1f, y = px[i].g / 255f * 2f - 1f; // (x in red, or in alpha with red 1)
                    float z = Mathf.Sqrt(Mathf.Clamp01(1f - x * x - y * y));
                    px[i] = new Color32((byte)Mathf.RoundToInt((x * 0.5f + 0.5f) * 255f), px[i].g, (byte)Mathf.RoundToInt((z * 0.5f + 0.5f) * 255f), 255);
                }
                copy.SetPixels32(px);
            }
            File.WriteAllBytes(path, copy.EncodeToPNG());
            Object.Destroy(copy);
        }
    }
}
