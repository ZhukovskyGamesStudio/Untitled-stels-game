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
using static Stealth.Dev.GiScenarios;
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
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): FixtureScenario.
    /// </summary>
    public sealed class FixtureScenarios : DevScenarioSet
    {
        internal FixtureScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "fixture" (2026-12-10): is a lit room flat because of how its ceiling lamps throw their light? A
        /// pooled lamp is a point under the ceiling that sends 0.42 of its light level with itself and a third of that up:
        /// the top of a wall comes out brighter than its foot, the ceiling evenly lit — the other way round from a real
        /// panel set in the ceiling, whose light falls off with the cosine. That, the balance of the build before (bounce
        /// × 1, no darker exposure) and one neutral white are the game's own since 2026-12-10; the scenario now shows
        /// them against what was. One room (-kinds), two corners: as now; pooled lamps (the bounce solved with the same
        /// shape); the played build's balance (bounce × 1.8, exposure −0.8); both; in a warm white; with an even sheen
        /// (no clouds in it); with nothing mirroring its room. (The lamps' old colours are not here: they are built.)
        /// </summary>
        internal IEnumerator FixtureScenario()
        {
            bool listed = false;
            Action Now()
            {
                if (listed) return null;
                listed = true;
                foreach (var g in RoomLight.All.Where(l => l != null).GroupBy(l => l.Colors.color))
                    Debug.Log($"[AUTOTEST fixture] {g.Count()} lamps of colour {g.Key}");
                return null;
            }
            return Auto.RoomExport.RoomShots("fixture", false, new (string, Func<Action>)[]
            {
                ("a_now", Now),
                ("b_pooled_lamps", () => PanelLamps(0f)),
                ("c_balance_played", () => Balance(1.8f, -0.8f)),
                ("d_as_played", () => Both(Balance(1.8f, -0.8f), PanelLamps(0f))),
                ("e_warm", () => LampColour(WarmLamp)),
                ("f_even_sheen", () => Both(EveryMaterial("_Clouds", 0f), EveryMaterial("_SheenVary", 0f))),
                ("g_no_mirrors", () => ProbesAt(0f)),
            }, null, 0, 2);
        }

        /// <summary>The solved bounce times <paramref name="gi"/> and the exposure <paramref name="stops"/> up.</summary>
        internal static Action Balance(float gi, float stops)
        {
            float was = RoomGIField.GIStrength, wasStops = VisualStyles.ExposureOffset;
            RoomGIField.GIStrength = was * gi;
            VisualStyles.ExposureOffset = wasStops + stops;
            return () => { RoomGIField.GIStrength = was; VisualStyles.ExposureOffset = wasStops; };
        }

        /// <summary>
        /// The pooled ceiling lamps as flat diffusers (<see cref="LightMath.PanelShape"/>): their cookie drawn again in
        /// that shape, and the rooms' bounce solved with it.
        /// </summary>
        internal static Action PanelLamps(float shape)
        {
            float was = LightMath.PanelShape;
            LightMath.PanelShape = shape;
            var cookie = PoolCookieNow();
            var old = new List<(RoomLight lamp, Texture cookie)>();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.PoolCookie == null) continue;
                old.Add((lamp, lamp.PoolCookie));
                lamp.PoolCookie = cookie;
                lamp.Refresh();
            }
            RoomGIField.RereadSurfaces();
            Debug.Log($"[AUTOTEST fixture] {old.Count} lamps of shape {shape}: straight down x{LightMath.PoolGain(LightSource.LampPool):0.00}, level {LightMath.PoolCookie(-0.03f, LightMath.SoftCeilingShare):0.00}, up {LightMath.PoolCookie(0.9f, LightMath.SoftCeilingShare):0.00}");
            return () =>
            {
                LightMath.PanelShape = was;
                foreach (var (lamp, tex) in old) if (lamp != null) { lamp.PoolCookie = tex; lamp.Refresh(); }
                RoomGIField.RereadSurfaces();
            };
        }

        /// <summary>The pooled lamp's cube cookie in the shape <see cref="LightMath.PoolCookie"/> gives now (as the asset builder draws it; dev tooling only).</summary>
        internal static Cubemap PoolCookieNow()
        {
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            foreach (var face in faces)
            {
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float s = (x + 0.5f) / size * 2f - 1f, t = (y + 0.5f) / size * 2f - 1f;
                        var dir = face switch
                        {
                            CubemapFace.PositiveX => new Vector3(1f, -t, -s),
                            CubemapFace.NegativeX => new Vector3(-1f, -t, s),
                            CubemapFace.PositiveY => new Vector3(s, 1f, t),
                            CubemapFace.NegativeY => new Vector3(s, -1f, -t),
                            CubemapFace.PositiveZ => new Vector3(s, -t, 1f),
                            _ => new Vector3(-s, -t, -1f),
                        };
                        float v = LightMath.PoolCookie(dir.normalized.y, LightMath.SoftCeilingShare);
                        px[y * size + x] = new Color(v, v, v, v);
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply();
            return cube;
        }

        /// <summary>Every ceiling lamp in one colour, its luminance kept.</summary>
        internal static Action LampColour(Color to)
        {
            var was = new List<(RoomLight lamp, Color color, Color lit)>();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null) continue;
                var (color, lit) = lamp.Colors;
                was.Add((lamp, color, lit));
                lamp.Recolor(KeepLuma(color, to), KeepLuma(lit, to));
            }
            return () => { foreach (var (lamp, color, lit) in was) if (lamp != null) lamp.Recolor(color, lit); };
        }

        /// <summary>One number in every material on the stage that has it.</summary>
        internal static Action EveryMaterial(string property, float value)
        {
            var old = new Dictionary<Material, float>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || !m.HasProperty(property)) continue;
                    old[m] = m.GetFloat(property);
                    m.SetFloat(property, value);
                }
            return () => { foreach (var (m, v) in old) if (m != null) m.SetFloat(property, v); };
        }

        /// <summary>
        /// The lamps' switches of <see cref="Tweaks"/>: every lamp steady unless -flicker 1 (a flickering lamp makes two
        /// shots of one room differ by itself); -lampshape (1 — flat panels, the game's own; 0 — pooled lamps) with -lampboost; -lampcolor r,g,b (every
        /// ceiling lamp, luminance kept); -equip (the furniture's own lights times this).
        /// </summary>
        internal static void LampTweaks()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (Opt("flicker") != "1")
                foreach (var lamp in RoomLight.All)
                    if (lamp != null && lamp.Flicker) { lamp.Flicker = false; lamp.Refresh(); }
            if (float.TryParse(Opt("lampboost"), System.Globalization.NumberStyles.Float, inv, out float boost)) LightMath.PanelBoost = boost;
            if (float.TryParse(Opt("lampshape"), System.Globalization.NumberStyles.Float, inv, out float shape) && shape != LightMath.PanelShape) PanelLamps(shape);
            var rgb = (Opt("lampcolor") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (rgb.Length == 3) LampColour(new Color(float.Parse(rgb[0], inv), float.Parse(rgb[1], inv), float.Parse(rgb[2], inv)));
            if (float.TryParse(Opt("equip"), System.Globalization.NumberStyles.Float, inv, out float equip))
            {
                int n = 0;
                foreach (var e in EquipmentLight.All)
                    foreach (var l in e.Lights)
                        if (l != null) { LightSource.SetIntensity(l, LightSource.IntensityOf(l) * equip); n++; }
                Debug.Log($"[AUTOTEST tweak] {n} furniture lights x{equip}");
            }
        }
    }
}
