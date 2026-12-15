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
using static Stealth.Dev.RoomExportScenarios;
using static Stealth.Dev.SkyScenarios;
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WalkRecordScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): SheensScenario.
    /// </summary>
    public sealed class SheensScenarios : DevScenarioSet
    {
        internal SheensScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "sheens" (2026-12-10): the rooms' finishes as glossy as their makers publish
        /// (<see cref="PhysicalMaterials.Sheen(string, float)"/>) — the game's walls were a flat ceiling paint (0.3) where a
        /// hospital's are eggshell (0.5–0.75), its painted steel and laminate 0.47–0.5 where the real are 0.65–0.9; the
        /// asset builder now makes them so, and this moves them within their ranges. One room
        /// (-kinds, -at), two corners: as now; every known finish at its matt end; at its middle; only walls and ceilings;
        /// only furniture; only the floor, buffed; the middle with window panes that mirror the room like glass.
        /// </summary>
        internal IEnumerator SheensScenario()
        {
            string[] rooms = { "wallpaint", "ceiling_paint", "plaster_ceiling", "block_painted" }, floors = { "vinyl", "tile_floor", "terrazzo" }, things = { "powdercoat", "laminate", "gloss", "wood", "oak" };
            var all = rooms.Concat(floors).Concat(things).ToArray();
            return Auto.RoomExport.RoomShots("sheens", false, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_matt_end", () => Sheens(0f, all)),
                ("c_middle", () => Sheens(0.5f, all)),
                ("d_walls_middle", () => Sheens(0.5f, rooms)),
                ("e_furniture_middle", () => Sheens(0.5f, things)),
                ("f_floor_buffed", () => Sheens(0.9f, floors)),
                ("g_middle_glass_windows", () => Both(Sheens(0.5f, all), GlassWindows())),
            }, null, 0, 2);
        }

        /// <summary>Our surfaces by their mask's average smoothness (Tools/Art: generate_surfaces, generate_finishes) — a kit material's name does not say what it is made of.</summary>
        internal static readonly (string finish, float mean)[] s_MaskMeans =
        {
            // (vinyl, laminate, wood and oak are one level now: a kit material of that level is taken for the floor's vinyl)
            ("wallpaint", 0.552f), ("block_painted", 0.578f), ("vinyl", 0.700f), ("tile_floor", 0.658f), ("terrazzo", 0.696f),
            ("powdercoat", 0.800f), ("laminate", 0.700f), ("gloss", 0.913f), ("wood", 0.700f), ("oak", 0.700f), ("plaster_ceiling", 0.420f),
        };

        /// <summary>What a material is made of: named in its name (PropBody_powdercoat_5A7183), or told by its mask.</summary>
        internal static string SheenFinishOf(Material m, float maskMean)
        {
            string name = m.name;
            foreach (var (finish, _) in s_MaskMeans.OrderByDescending(f => f.finish.Length))
                if (name.Contains("_" + finish)) return finish;
            if (name.Contains("_")) // (a thing's material names another surface: leather, leaf, plastic... not ours to change)
            {
                string tail = name.Substring(name.IndexOf('_') + 1);
                if (tail.Length > 0 && char.IsLower(tail[0])) return null;
            }
            // (several surfaces are made at one level: where the name says which, the name; else the nearest)
            if (name.Contains("Terrazzo")) return "terrazzo";
            if (name.Contains("Wood")) return "wood";
            var (near, off) = s_MaskMeans.Select(f => (f.finish, Mathf.Abs(f.mean - maskMean))).OrderBy(f => f.Item2).First();
            if (off >= 0.006f) return null;
            return near == "wallpaint" && name.Contains("Ceiling") ? "ceiling_paint" : near;
        }

        /// <summary>
        /// Every material of these finishes as smooth as the finish is measured, <paramref name="share"/> of the way from
        /// its matt end to its glossy end; what becomes glossy enough mirrors its room (<see cref="RoomProbes.Mirrors"/>).
        /// </summary>
        internal static Action Sheens(float share, string[] finishes)
        {
            var old = new Dictionary<Material, (float smoothness, bool off)>();
            var counts = new Dictionary<string, (int n, float was, float now)>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || m.shader == null || m.shader.name != MaterialGloss.SurfaceShader || !m.HasProperty("_Smoothness")) continue;
                    float own = m.GetFloat("_Smoothness");
                    var (smoothness, metal) = MaterialGloss.Of(m);
                    if (own < 1e-3f || metal >= RoomProbes.MirrorMetal) continue;
                    float mask = smoothness / own;
                    string finish = SheenFinishOf(m, mask);
                    if (finish == null || !finishes.Contains(finish)) continue;
                    float to = PhysicalMaterials.Sheen(finish, share);
                    if (to <= 0f) continue;
                    old[m] = (own, m.IsKeywordEnabled(MaterialGloss.NoMirrorKeyword));
                    m.SetFloat("_Smoothness", to / mask);
                    SetMirror(m, RoomProbes.Mirrors(to, metal));
                    counts.TryGetValue(finish, out var c);
                    counts[finish] = (c.n + 1, c.was + smoothness, c.now + to);
                }
            Debug.Log($"[AUTOTEST sheens] sheens at {share:0.##}: " + string.Join(", ", counts.OrderBy(c => c.Key).Select(c => $"{c.Key} x{c.Value.n} {c.Value.was / c.Value.n:0.00} to {c.Value.now / c.Value.n:0.00}")));
            return () =>
            {
                foreach (var (m, was) in old)
                    if (m != null) { m.SetFloat("_Smoothness", was.smoothness); SetMirror(m, !was.off); }
            };
        }

        internal static void SetMirror(Material m, bool mirrors)
        {
            if (mirrors) m.DisableKeyword(MaterialGloss.NoMirrorKeyword); else m.EnableKeyword(MaterialGloss.NoMirrorKeyword);
            if (m.HasProperty(MaterialGloss.MirrorProperty)) m.SetFloat(MaterialGloss.MirrorProperty, mirrors ? 1f : 0f);
        }

        /// <summary>
        /// The house's window panes as glass: what is behind them stays (the gas pressed to the pane, as a glow), and the
        /// pane mirrors the room the way glass does — 4 % head on, all of it at a grazing look. A lit room's windows at
        /// night are dark mirrors; ours are a flat card of one colour.
        /// </summary>
        internal static Action GlassWindows()
        {
            var lit = Shader.Find(MaterialGloss.LitShader);
            var old = new Dictionary<Material, Shader>();
            if (lit == null) return null;
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || !m.name.StartsWith("Window") || m.name.StartsWith("WindowFrame") || m.shader == null || !m.shader.name.EndsWith("Unlit")) continue;
                    var behind = m.GetColor("_BaseColor");
                    old[m] = m.shader;
                    m.shader = lit;
                    m.SetColor("_BaseColor", Color.black);
                    m.SetColor("_EmissionColor", behind);
                    m.EnableKeyword("_EMISSION");
                    m.SetFloat("_Smoothness", 0.96f);
                    m.SetFloat("_Metallic", 0f);
                    SetMirror(m, true);
                    Debug.Log($"[AUTOTEST sheens] glass window: {m.name}, behind it {behind}");
                }
            return () =>
            {
                foreach (var (m, shader) in old)
                    if (m != null) { var behind = m.GetColor("_EmissionColor"); m.shader = shader; m.SetColor("_BaseColor", behind); }
            };
        }
    }
}
