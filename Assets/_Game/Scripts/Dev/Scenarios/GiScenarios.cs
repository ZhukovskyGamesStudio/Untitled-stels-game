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
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): GiScenario, Gi2Scenario, GiStrengthScenario, GradeScenario, PanelsScenario.
    /// </summary>
    public sealed class GiScenarios : DevScenarioSet
    {
        internal GiScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "gi" (experiment 2026-12-08): does solved bounce light (RoomRadiosity) make a room read as lit? The
        /// views of <see cref="PictureVariants"/>, in every variant: as now (the screen's room fill), the solved bounce
        /// instead, twice as strong, neither. Rendering only; nothing is kept.
        /// </summary>
        internal IEnumerator GiScenario()
        {
            float fill = 0f;
            return PictureVariants("gi", () => fill = OldFill, 0.8f, new List<(string, Func<Action>)>
            {
                ("a_now", () => Bounce(fill, 0f)),
                ("b_gi", () => Bounce(0f, 1f)),
                ("c_gi2", () => Bounce(0f, 2f)),
                ("d_nofill", () => Bounce(0f, 0f)),
            });
        }

        /// <summary>
        /// The scenario "gi2" (experiment 2026-12-08): the solved bounce upgraded — the surfaces' real colours, the furniture
        /// as boxes that shade and reflect, light through open passages — against the plain solve (grey, empty rooms) and
        /// the room fill as now; then the upgrade with the lamps' colours by room. The views of <see cref="PictureVariants"/>.
        /// </summary>
        internal IEnumerator Gi2Scenario()
        {
            float fill = 0f;
            return PictureVariants("gi2", () => fill = OldFill, 2.5f, new List<(string, Func<Action>)>
            {
                ("a_now", () => Bounce(fill, 0f)),
                ("b_gi_plain", () => Both(GIMode(2), Bounce(0f, 1f))),
                ("c_gi_colours", () => Both(GIMode(1), Bounce(0f, 1f))),
                ("d_gi_new", () => Both(GIMode(0), Bounce(0f, 1f))),
                ("e_gi_new_lamps", () => Both(GIMode(0), Bounce(0f, 1f), LampsByKind())),
            });
        }

        /// <summary>
        /// The scenario "gistr" (experiment 2026-12-08): how strong should the upgraded room GI be? At ×1 it floods lit floors
        /// and the direct shadows fade. The views of <see cref="PictureVariants"/>: as now; the full GI at 0.4, 0.6, 0.8 and 1.
        /// </summary>
        internal IEnumerator GiStrengthScenario()
        {
            float fill = 0f;
            return PictureVariants("gistr", () => fill = OldFill, 2.5f, new List<(string, Func<Action>)>
            {
                ("a_now", () => Bounce(fill, 0f)),
                ("b_gi_040", () => Both(GIMode(0), Bounce(0f, 0.4f))),
                ("c_gi_060", () => Both(GIMode(0), Bounce(0f, 0.6f))),
                ("d_gi_080", () => Both(GIMode(0), Bounce(0f, 0.8f))),
                ("e_gi_100", () => Both(GIMode(0), Bounce(0f, 1f))),
            });
        }

        internal static Action GIMode(int mode)
        {
            int was = RoomFillField.GIMode;
            RoomFillField.GIMode = mode;
            return () => RoomFillField.GIMode = was;
        }

        /// <summary>
        /// The scenario "grade" (experiment 2026-12-08): is it the picture's grade and the lamps' colours that make it look
        /// cheap? The views of <see cref="PictureVariants"/>: as now; the lamps in the colours of real tubes and bulbs (cold in
        /// labs and theatres, neutral in corridors, warm where people sit) instead of the zones' cold and teal; a neutral
        /// filmic grade (AgX, white balance and saturation untouched, no split toning or lens effects); both; both with the
        /// solved bounce light. Rendering only; everything is put back.
        /// </summary>
        internal IEnumerator GradeScenario()
        {
            float fill = 0f;
            return PictureVariants("grade", () => fill = OldFill, 2.5f, new List<(string, Func<Action>)>
            {
                ("a_now", () => null),
                ("b_lamps", () => LampsByKind()),
                ("c_agx", () => NeutralGrade()),
                ("d_agx_lamps", () => Both(NeutralGrade(), LampsByKind())),
                ("e_agx_lamps_gi", () => Both(NeutralGrade(), LampsByKind(), Bounce(0f, 1f))),
            });
        }

        /// <summary>
        /// The scenario "panels" (experiment 2026-12-08): does the floor's gloss show once the lamps are panels? Our own
        /// shading (SurfaceLighting.hlsl, `_StealthBrdf`), the ceiling panels as rectangles (`_StealthArea`; only on or off —
        /// the shader does not scale by it), the rooms' reflections at full strength and on matte things too, then all of it
        /// with the lamp colours and the solved bounce. The views of <see cref="PictureVariants"/>.
        /// </summary>
        internal IEnumerator PanelsScenario()
        {
            float fill = 0f;
            bool listed = false;
            return PictureVariants("panels", () => fill = OldFill, 2.5f, new List<(string, Func<Action>)>
            {
                ("a_now", () => { if (!listed) { listed = true; LogMaterialsInView("panels"); } return null; }),
                ("b_ours", () => Global("_StealthBrdf", 1f)),
                ("c_panels", () => Both(Global("_StealthBrdf", 1f), Global("_StealthArea", 1f))),
                ("d_panels_refl", () => Both(Global("_StealthBrdf", 1f), Global("_StealthArea", 1f), ProbesAt(1f), MirrorsOnMatte())),
                ("e_all", () => Both(Global("_StealthBrdf", 1f), Global("_StealthArea", 1f), ProbesAt(1f), MirrorsOnMatte(), LampsByKind(), Bounce(0f, 1f))),
            });
        }

        internal static Action Both(params Action[] undo) => () => { foreach (var u in undo.Reverse()) u?.Invoke(); };

        /// <summary>A global shader float set; gives back what puts it as it was.</summary>
        internal static Action Global(string name, float value)
        {
            float was = Shader.GetGlobalFloat(name);
            Shader.SetGlobalFloat(name, value);
            return () => Shader.SetGlobalFloat(name, was);
        }

        /// <summary>The rooms' reflection probes at this strength (the style's StyleGrade.Probes is 0.6).</summary>
        internal static Action ProbesAt(float strength)
        {
            float was = RoomProbeField.Strength;
            RoomProbeField.Strength = strength;
            return () => RoomProbeField.Strength = was;
        }

        /// <summary>The rooms' reflections on matte things too (the builder turns them off below smoothness 0.6 and metal 0.5).</summary>
        internal static Action MirrorsOnMatte()
        {
            var off = new Dictionary<Material, float>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.shader != null && m.shader.name == "Stealth/Surface" && m.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF") && !off.ContainsKey(m))
                        off[m] = m.HasProperty("_EnvironmentReflections") ? m.GetFloat("_EnvironmentReflections") : 0f;
            foreach (var m in off.Keys) { m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_EnvironmentReflections", 1f); }
            Debug.Log($"[AUTOTEST panels] reflections on {off.Count} matte materials");
            return () => { foreach (var (m, was) in off) if (m != null) { m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_EnvironmentReflections", was); } };
        }

        /// <summary>Every material within 12 m of the eye, once: its shader, smoothness, metal, whether it mirrors the room.</summary>
        internal void LogMaterialsInView(string tag)
        {
            var eye = Me != null && Me.Camera != null ? Me.Camera.transform.position : Vector3.zero;
            var seen = new HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                if (!r.enabled || (r.bounds.ClosestPoint(eye) - eye).sqrMagnitude > 12f * 12f) continue;
                foreach (var m in r.sharedMaterials)
                    if (m != null && seen.Add(m))
                        Debug.Log($"[AUTOTEST {tag}] material {m.name} | {m.shader.name} | smooth {(m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f):0.00} | metal {(m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1f):0.00} | mirrors {!m.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF")}");
            }
        }

        /// <summary>The room fill and the solved bounce at these strengths; gives back what puts them as they were.</summary>
        internal static Action Bounce(float fill, float gi)
        {
            float wasFill = RoomFillField.Strength, wasGi = RoomFillField.GIStrength;
            RoomFillField.Strength = fill;
            RoomFillField.GIStrength = gi;
            return () => { RoomFillField.Strength = wasFill; RoomFillField.GIStrength = wasGi; };
        }

        /// <summary>
        /// A neutral filmic grade on the style's volume: AgX, no white balance, saturation or split toning, no chromatic
        /// aberration or lens distortion (exposure, bloom, vignette and grain stay). Gives back what restores the volume.
        /// </summary>
        internal static Action NeutralGrade()
        {
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile == null) { Debug.Log("[AUTOTEST grade] no global volume: the grade is as it was"); return null; }
            var undo = new List<Action>();
            void Set<T>(VolumeParameter<T> p, T value)
            {
                var was = p.value;
                bool on = p.overrideState;
                undo.Add(() => { p.value = was; p.overrideState = on; });
                p.Override(value);
            }
            if (profile.TryGet<Tonemapping>(out var tone)) Set(tone.mode, TonemappingMode.AgX);
            if (profile.TryGet<ColorAdjustments>(out var color)) { Set(color.saturation, 0f); Set(color.contrast, 0f); Set(color.colorFilter, Color.white); Set(color.hueShift, 0f); }
            if (profile.TryGet<SplitToning>(out var split)) { Set(split.shadows, Color.grey); Set(split.highlights, Color.grey); Set(split.balance, 0f); }
            if (profile.TryGet<WhiteBalance>(out var wb)) { Set(wb.temperature, 0f); Set(wb.tint, 0f); }
            if (profile.TryGet<ChromaticAberration>(out var ca)) Set(ca.intensity, 0f);
            if (profile.TryGet<LensDistortion>(out var lens)) Set(lens.intensity, 0f);
            return () => { for (int i = undo.Count - 1; i >= 0; i--) undo[i](); };
        }

        // The colours of real lamps to a camera balanced near 4500 K: daylight tubes in the labs and theatres, cool-white
        // tubes in corridors and halls, warm bulbs and tubes where people sit (offices, wards, lounges, kitchens).
        internal static readonly Color CoolLamp = new(0.9f, 0.96f, 1f), NeutralLamp = new(1f, 0.94f, 0.85f), WarmLamp = new(1f, 0.8f, 0.58f);

        /// <summary>The lamp colour of a room type in <see cref="LampsByKind"/>.</summary>
        internal static Color LampOf(RoomType type) => type switch
        {
            RoomType.Lab or RoomType.Operating or RoomType.Imaging or RoomType.Morgue or RoomType.Server or RoomType.Workshop
                or RoomType.PaintBooth or RoomType.Bathroom or RoomType.Restroom or RoomType.ControlRoom => CoolLamp,
            RoomType.Corridor or RoomType.Hall or RoomType.Lobby or RoomType.Storage or RoomType.Utility or RoomType.ChargingStation
                or RoomType.LockerRoom or RoomType.NurseStation or RoomType.CopyRoom => NeutralLamp,
            _ => WarmLamp,
        };

        /// <summary>Every lamp of the house in its room type's colour, its luminance kept; gives back what puts the old colours back.</summary>
        internal static Action LampsByKind()
        {
            var plan = ActiveLevel.Layout?.Plan;
            if (plan == null) return null;
            var was = new List<(RoomLight lamp, Color color, Color lit)>();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.Room < 0 || lamp.Room >= plan.Rooms.Count) continue;
                var (color, lit) = lamp.Colors;
                was.Add((lamp, color, lit));
                var to = LampOf(plan.Rooms[lamp.Room].Type);
                lamp.Recolor(KeepLuma(color, to), KeepLuma(lit, to));
            }
            return () => { foreach (var (lamp, color, lit) in was) if (lamp != null) lamp.Recolor(color, lit); };
        }

        internal static Color KeepLuma(Color from, Color to)
        {
            static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            float lf = Luma(from), lt = Luma(to);
            return lt > 1e-4f ? new Color(to.r * lf / lt, to.g * lf / lt, to.b * lf / lt, from.a) : to;
        }

        /// <summary>
        /// One hospital (<c>-housekind</c>), robots frozen; views: the biggest lit lab from two corners, the second lab, a lit
        /// corridor, a dark room (<c>-kinds</c> — the lit room types, Lab by default). From each view the same frame in every
        /// variant (each gives back its undo; <paramref name="settle"/> seconds before the shot), a shot and the frame times
        /// (<c>-phase</c> seconds, 3). <paramref name="ready"/> runs once the house stands.
        /// </summary>
        internal IEnumerator PictureVariants(string tag, Action ready, float settle, List<(string name, Func<Action> on)> variants)
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            var kind = Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Hospital;
            var want = (Arg("-kinds") ?? "Lab").Split(',');
            float phase = float.TryParse(Arg("-phase"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float ph) ? ph : 3f;
            yield return new WaitForSeconds(6f);
            var before = ActiveLevel.Layout;
            GameManager.Instance.StartHouseServer(kind);
            float t0 = Time.realtimeSinceStartup;
            while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            yield return new WaitForSeconds(8f);
            var l = ActiveLevel.Layout;
            if (l == null || l == before) { Log($"{tag}: the house did not load"); yield break; }
            ready?.Invoke();
            Log($"{tag}: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}; house seed {l.Seed}; solve {RoomFillField.LastSolveMs:0} ms, biggest room {RoomFillField.LastBiggestRoom} patches");

            // which rooms burn: the lamps' steady output summed per room
            var lit = new Color[l.Plan.Rooms.Count];
            RoomFillField.Sum(l, lit);
            bool Lit(PlanRoom r) => r.Id < lit.Length && lit[r.Id].r + lit[r.Id].g + lit[r.Id].b > 1e-4f;
            var views = new List<(string name, Vector3 from, Vector3 to)>();
            void AddView(string name, PlanRoom r, int skip)
            {
                if (r == null) { Log($"{tag}: no room for {name}"); return; }
                var corner = CornersOf(l, r).Skip(skip).FirstOrDefault();
                if (corner == default) corner = CornersOf(l, r).FirstOrDefault();
                if (corner == default) { Log($"{tag}: no corner in {name} (room {r.Id})"); return; }
                views.Add(($"{name}_{r.Type}_{r.Id}", corner, r.Center + Vector3.up * 0.9f));
            }
            var labs = l.Rooms.Where(r => want.Contains(r.Type.ToString()) && r.Levels == 1 && Lit(r)).OrderByDescending(r => r.Area).ToList();
            AddView("lab", labs.FirstOrDefault(), 0);
            AddView("lab", labs.FirstOrDefault(), 1);
            AddView("lab2", labs.Skip(1).FirstOrDefault(), 0);
            var corridor = l.Rooms.Where(r => r.Type == RoomType.Corridor && r.Levels == 1 && Lit(r)).OrderByDescending(r => r.Area).FirstOrDefault();
            AddView("corridor", corridor, 0);
            // a lamp's own reflection on the floor: the eye a few metres off a lamp of the room, looking at the floor point
            // the mirror puts it at (1.6 / (1.6 + the lamp's height) of the way from the feet to under the lamp)
            void AddMirrorView(string name, PlanRoom r)
            {
                if (r == null) return;
                foreach (var lamp in RoomLight.All)
                {
                    if (lamp == null || lamp.Room != r.Id) continue;
                    var at = lamp.Lamp != null ? lamp.Lamp.transform.position : lamp.transform.position;
                    float floor = LevelLayout.FloorY(r.Floor);
                    foreach (var dir in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                        for (float d = 5.5f; d >= 3.5f; d -= 0.5f)
                        {
                            var feet = new Vector3(at.x, floor, at.z) + dir * d;
                            bool inside = true;
                            for (float t = 0f; t <= d && inside; t += 0.5f) // (the floor between the eye and the lamp is the room's)
                                inside = l.Plan.SpaceAt(r.Floor, new Vector2(at.x + dir.x * t, at.z + dir.z * t)) == r.Id;
                            if (!inside) continue;
                            const float eye = 1.6f;
                            var spot = feet - dir * (d * eye / (eye + (at.y - floor)));
                            views.Add(($"{name}_{r.Type}_{r.Id}", feet, spot));
                            return;
                        }
                }
                Log($"{tag}: no place to see a lamp's reflection in {name} (room {r.Id})");
            }
            AddMirrorView("mirror_lab", labs.FirstOrDefault());
            AddMirrorView("mirror_corridor", corridor);
            AddView("dark", l.Rooms.Where(r => r.Levels == 1 && !Lit(r) && r.Area >= 12f && r.Type != RoomType.Corridor).OrderByDescending(r => r.Area).FirstOrDefault(), 0);
            Log($"{tag}: views {string.Join(", ", views.Select(v => v.name))}");

            using var profile = new PerfProfile { SpikeMs = 30f };
            int i = 0;
            foreach (var v in views)
            {
                LookFrom(v.from, v.to);
                yield return new WaitForSeconds(2f);
                foreach (var (name, on) in variants)
                {
                    Action undo = null;
                    try { undo = on(); }
                    catch (Exception e) { Log($"{tag}: FAIL — variant {name}: {e.Message}"); }
                    yield return new WaitForSeconds(settle); // (TAA's history settles; a new bounce is solved)
                    // (and the solve is done: a whole house takes seconds)
                    for (float w = 0f; RoomFillField.GIBusy && w < 40f; w += Time.unscaledDeltaTime) yield return null;
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot($"{++i:00}_{v.name}_{name}");
                    profile.Begin();
                    for (float t = 0f; t < phase; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                    var s = profile.Summary();
                    Log($"{tag}: {v.name} [{name}] {string.Join(",", s.Split(',').Take(3))}; light on me {Stealth.Enemies.Perception.IlluminationOf(Me):0.000}; grid {Shader.GetGlobalVector("_RoomFillGrid")}, fill {Shader.GetGlobalFloat("_RoomFillStrength"):0.00}, gi {Shader.GetGlobalFloat("_RoomGIStrength"):0.00}; solve {RoomFillField.LastSolveMs:0} ms ({RoomFillField.LastSolveInfo}), biggest room {RoomFillField.LastBiggestRoom} patches");
                    undo?.Invoke();
                }
            }
            Log($"{tag}: done");
        }
    }
}
