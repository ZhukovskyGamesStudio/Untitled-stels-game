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
using UnityEngine;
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
                ("c_gloss_pipeline_shading", () => Both(GlossOnly(), Global("_StealthBrdf", 0f), Global("_StealthArea", 0f))),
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
            if (!string.IsNullOrEmpty(Opt("mats"))) { SurfaceAlbedo.Forget(); RoomFillField.RereadSurfaces(); }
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
