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
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): LayoutsScenario, TroffersScenario, AoDirectScenario.
    /// </summary>
    public sealed class LayoutsScenarios : DevScenarioSet
    {
        internal LayoutsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "layouts" (2026-12-10): what a lit room looks like under other fixtures than one panel in its middle
        /// — the photographs the picture is held against have few small sources off the middle, pools of light and walls
        /// that fade. One room (-kinds), two corners; every variant sends the same light into the room as its panels do
        /// (their flux, shared among the test's lamps): as now (flat panels, bounce × 1, one neutral white — the game's
        /// own since 2026-12-10); the played build's pooled lamps and balance (bounce × 1.8, exposure −0.8; the lamps'
        /// colours stay white); small downlights on a grid; downlights along the two long walls; downlights at the two ends only; a panel at 40 % with downlights
        /// along the walls; the grid in a warm white; the walls' rows with half the light. Test lamps are the ceiling
        /// lamp's prefab made small, a spot straight down (-cone, 80° by default): they cast shadows and the room's
        /// bounce is solved with them. Pictures only: robots read these lamps too, and nothing here says what they should.
        /// </summary>
        internal IEnumerator LayoutsScenario()
        {
            Action Base() => null;
            return Auto.RoomExport.RoomShots("layouts", false, new (string, Func<Action>)[]
            {
                ("a_now", () => null),
                ("b_as_played", () => Both(Balance(1.8f, -0.8f), PanelLamps(0f))),
                ("c_downlights_grid", () => Both(Base(), Fixtures(Layout.Grid, 1f, NeutralLamp))),
                ("d_downlights_walls", () => Both(Base(), Fixtures(Layout.Walls, 1f, NeutralLamp))),
                ("e_downlights_ends", () => Both(Base(), Fixtures(Layout.Ends, 1f, NeutralLamp))),
                ("f_panel_and_walls", () => Both(Base(), Fixtures(Layout.PanelAndWalls, 1f, NeutralLamp))),
                ("g_downlights_grid_warm", () => Both(Base(), Fixtures(Layout.Grid, 1f, WarmLamp))),
                ("h_downlights_walls_half", () => Both(Base(), Fixtures(Layout.Walls, 0.5f, NeutralLamp))),
            }, null, 0, 2);
        }

        /// <summary>
        /// The scenario "troffers" (2026-12-10): a lit room under what real suspended ceilings carry — a grid of modest
        /// 600 × 600 panels 2.4 m apart (one per 5–8 m² where the game has one 1.2 m panel per 70 m²), each a flat
        /// diffuser like the game's own, together the same light. One room (-kinds), two corners: as now; the grid; the
        /// grid at night with every third panel burning (each as bright as in the full grid); one panel left on. The
        /// grid's own high-angle light draws the band on the walls under the ceiling that the downlights were hung for.
        /// Brute force: every test panel is a shadowed lamp. Pictures only — robots read these lamps.
        /// </summary>
        internal IEnumerator TroffersScenario() => Auto.RoomExport.RoomShots("troffers", false, new (string, Func<Action>)[]
        {
            ("a_one_panel", () => null),
            ("b_troffer_grid", () => Fixtures(Layout.Troffers, 1f, NeutralLamp)),
            ("c_grid_every_third_on", () => Fixtures(Layout.Troffers, 1f, NeutralLamp, 3)),
            ("d_grid_one_on", () => Fixtures(Layout.Troffers, 1f, NeutralLamp, 1000)),
        }, null, 0, 2);

        /// <summary>
        /// The scenario "aodirect" (2026-12-10; the method and its reach were tried in "occl"): what the screen's occlusion should darken. A lamp's direct light is
        /// shadowed by its shadow map; occlusion belongs to the bounce (GTAO's own shading equation) — the game takes half
        /// of it off direct light too. One room (-kinds, -at a piece of furniture), two corners: as now; off direct light;
        /// that with a wider reach; that stronger; on direct light in full (the old games' look); none.
        /// </summary>
        internal IEnumerator AoDirectScenario() => Auto.RoomExport.RoomShots("aodirect", false, new (string, Func<Action>)[]
        {
            ("a_now", () => null),
            ("b_bounce_only", () => SsaoParam("DirectLightingStrength", 0f)),
            ("c_bounce_only_wide", () => Both(SsaoParam("DirectLightingStrength", 0f), SsaoParam("Radius", 1.2f))),
            ("d_bounce_only_wide_strong", () => Both(SsaoParam("DirectLightingStrength", 0f), SsaoParam("Radius", 1.2f), SsaoParam("Intensity", 1.6f))),
            ("e_direct_in_full", () => SsaoParam("DirectLightingStrength", 1f)),
            ("f_none", () => SsaoParam("Intensity", 0f)),
        }, null, 0, 2);

        /// <summary>Where a test's lamps hang in the room.</summary>
        internal enum Layout { Grid, Walls, Ends, PanelAndWalls, Troffers }

        /// <summary>A troffer grid's pitch (m) and its panel against the game's 1.2 m one.</summary>
        internal const float TrofferPitch = 2.4f, TrofferScale = 0.5f;

        /// <summary>The room the shots are taken in (<see cref="RoomShots"/> sets it before the first variant).</summary>
        internal static PlanRoom s_ShotRoom;

        /// <summary>How far a downlight hangs from a wall it washes, and from the walls on a grid; the pitch of a row and of the grid (m).</summary>
        internal const float WashInset = 0.6f, GridInset = 0.9f, RowPitch = 1.8f, GridPitch = 2.2f;
        /// <summary>What of the room's light its panel keeps in <see cref="Layout.PanelAndWalls"/>.</summary>
        internal const float PanelKeeps = 0.4f;
        /// <summary>A downlight's fixture: the ceiling lamp's, this many times smaller (1.2 m → a hand's width and a half).</summary>
        internal const float DownlightScale = 0.22f;

        /// <summary>
        /// The shot room's ceiling lamps put out, and in their place downlights in <paramref name="layout"/> that send
        /// <paramref name="share"/> of the same light into the room, in <paramref name="colour"/> (the luminance kept).
        /// </summary>
        internal static Action Fixtures(Layout layout, float share, Color colour, int every = 1)
        {
            var l = ActiveLevel.Layout;
            var room = s_ShotRoom;
            var prefab = ActiveLevel.Art != null ? ActiveLevel.Art.RoomLight : null;
            if (l == null || room == null || prefab == null) { Debug.Log("[AUTOTEST layouts] no room or no lamp prefab"); return null; }
            // (not a test lamp of the variant before: put out this frame, it is destroyed at the frame's end)
            var own = RoomLight.All.Where(x => x != null && x.Lamp != null && !x.name.StartsWith("Test") && l.RoomAt(x.Lamp.transform.position + Vector3.down * 0.5f) == room).ToList();
            if (own.Count == 0) { Debug.Log("[AUTOTEST layouts] the room has no ceiling lamps"); return null; }
            float cone = float.TryParse(Opt("cone"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float c) ? c : 80f;
            // the light the room gets now: every lamp's intensity times what its shape sends over the sphere
            float shape = LampFlux(), spot = SpotFlux(cone, cone * 0.5f);
            // (as the game set it: what the light holds is that times the style's look — LightSource — and lags a frame behind a change)
            static float Raw(RoomLight x) => x.Lamp.TryGetComponent<LightSource>(out var source) ? source.RawIntensity : x.Lamp.intensity;
            float flux = own.Sum(Raw) * shape;
            float y = own[0].transform.position.y;
            var tint = KeepLuma(own[0].Colors.color, colour);
            var b = room.Bounds;
            bool alongX = b.width >= b.height;
            float lo = alongX ? b.xMin : b.yMin, hi = alongX ? b.xMax : b.yMax, sideLo = alongX ? b.yMin : b.xMin, sideHi = alongX ? b.yMax : b.xMax;
            Vector2 At(float along, float across) => alongX ? new Vector2(along, across) : new Vector2(across, along);
            var spots = new List<Vector2>();
            float mid = (sideLo + sideHi) * 0.5f;
            // (a room narrower than two rows clear of each other: one row down its middle)
            float[] rows = sideHi - sideLo > WashInset * 2f + 0.8f ? new[] { sideLo + WashInset, sideHi - WashInset } : new[] { mid };
            switch (layout)
            {
                case Layout.Grid:
                    foreach (float a in Line(lo, hi, GridInset, GridPitch))
                        foreach (float s in Line(sideLo, sideHi, GridInset, GridPitch)) spots.Add(At(a, s));
                    break;
                case Layout.Troffers:
                    // (half a pitch from the walls, as ceiling grids are set out)
                    foreach (float a in Line(lo, hi, TrofferPitch * 0.5f, TrofferPitch))
                        foreach (float s in Line(sideLo, sideHi, TrofferPitch * 0.5f, TrofferPitch)) spots.Add(At(a, s));
                    break;
                case Layout.Ends:
                    foreach (float a in new[] { lo + GridInset, hi - GridInset })
                        foreach (float s in sideHi - sideLo > 4f ? new[] { sideLo + GridInset, sideHi - GridInset } : new[] { mid }) spots.Add(At(a, s));
                    break;
                default:
                    foreach (float a in Line(lo, hi, GridInset, RowPitch))
                        foreach (float s in rows) spots.Add(At(a, s));
                    break;
            }
            spots = spots.Where(p => l.RoomAt(new Vector3(p.x, LevelLayout.FloorY(room.Floor) + 0.3f, p.y)) == room).ToList();
            if (spots.Count == 0) spots.Add(new Vector2(room.Center.x, room.Center.z));
            float panel = layout == Layout.PanelAndWalls ? PanelKeeps : 0f;
            bool troffers = layout == Layout.Troffers;
            // (a troffer is the game's own lamp made small: the same shape, so the same light at the same intensity in all)
            float each = troffers ? own.Sum(Raw) * share / spots.Count : flux * share * (1f - panel) / (spots.Count * spot);
            var made = new List<GameObject>();
            var parent = own[0].transform.parent;
            int k = 0;
            foreach (var p in spots)
            {
                if (troffers)
                {
                    var panelLamp = Hang(prefab, new Vector3(p.x, y, p.y), parent, $"TestTroffer_{k}", TrofferScale);
                    float i = k % Mathf.Max(1, every) == 0 ? each : 0f;
                    panelLamp.FaceArea = LightMath.LampArea * TrofferScale * TrofferScale; // (its light leaves a quarter of the area)
                    panelLamp.Init(tint, i, false, k * 1.9f, room.Id, false, tint, i);
                    panelLamp.Lamp.shapeRadius = RoomLight.PanelRadius * TrofferScale;
                    made.Add(panelLamp.gameObject);
                    k++;
                    continue;
                }
                var lamp = Hang(prefab, new Vector3(p.x, y, p.y), parent, $"TestDownlight_{k}", DownlightScale);
                lamp.Init(tint, each, false, k * 1.9f, room.Id, false, tint, each);
                lamp.Tall(0f, 1f, cone);
                lamp.Lamp.shapeRadius = 0.06f; // (a small source: its shadows are crisp where a panel's are wide)
                made.Add(lamp.gameObject);
                k++;
            }
            if (panel > 0f)
                foreach (var x in own)
                {
                    // (a new panel in the old one's place: the old one's light is set from its own fields each frame)
                    var lamp = Hang(prefab, x.transform.position, parent, $"TestPanel_{k++}", 1f);
                    float i = Raw(x) * panel * share;
                    lamp.Init(tint, i, false, k * 1.9f, room.Id, false, tint, i);
                    made.Add(lamp.gameObject);
                }
            float was = Raw(own[0]);
            foreach (var x in own) x.gameObject.SetActive(false);
            RoomFillField.RereadSurfaces(); // (the bounce is solved again for a changed count of lamps only: as many test lamps as before would leave it without any)
            Debug.Log($"[AUTOTEST layouts] {layout}: {own.Count} panels of {was:0.00} (flux {flux:0.0}) out, {spots.Count} {(troffers ? $"troffers, every {every} burning" : "downlights")} of {each:0.00} in a cone of {cone:0}°"
                + $"{(panel > 0f ? $", panels at {panel:0.0}" : "")}, light x{share:0.0#}; a lamp's shape sends {shape:0.00}, a downlight's {spot:0.00}; room {b.width:0.0} x {b.height:0.0} m");
            return () =>
            {
                foreach (var go in made) if (go != null) { go.SetActive(false); Object.Destroy(go); }
                foreach (var x in own) if (x != null) x.gameObject.SetActive(true);
                RoomFillField.RereadSurfaces();
            };
        }

        /// <summary>
        /// The switch -physical 1 of <see cref="Tweaks"/>: the materials on the stage held to measured values, as the asset
        /// builder will make them (<see cref="PhysicalMaterials"/>) — bare steel all metal with its metal's reflectance,
        /// nothing else darker than coal or lighter than snow. A preview without the asset build, and a rough one: it
        /// knows steel by the material's name (the furniture's; an item's metal keeps its own name) and cannot tell a
        /// scan, whose colour the builder leaves alone, from our own surfaces.
        /// </summary>
        internal static void PhysicalTweak()
        {
            if (Opt("physical") != "1") return;
            float lit = Mathf.GammaToLinearSpace(PhysicalMaterials.NeutralTexture);
            var seen = new HashSet<Material>();
            int metals = 0, lifted = 0, lowered = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !seen.Add(m) || m.shader == null || m.shader.name != "Stealth/Surface" || !m.HasProperty("_BaseColor")) continue;
                    // (the builder divides a colour by the neutral grey of the textures: times it, the colour as it was picked)
                    var tint = m.GetColor("_BaseColor");
                    var picked = (tint.linear * lit).gamma;
                    picked.a = tint.a;
                    Color to;
                    if (m.name.Contains("_steel"))
                    {
                        to = PhysicalMaterials.Metal(picked);
                        m.SetFloat("_Metallic", 1f);
                        m.SetFloat("_WearMetal", 1f);
                        metals++;
                    }
                    else
                    {
                        to = PhysicalMaterials.Albedo(picked);
                        if (to == picked) continue;
                        if (PhysicalMaterials.Luminance(picked.linear) < PhysicalMaterials.DarkestAlbedo) lifted++; else lowered++;
                    }
                    var set = (to.linear / lit).gamma;
                    set.a = tint.a;
                    m.SetColor("_BaseColor", set);
                }
            SurfaceAlbedo.Forget(); // (the bounce reads the colours again)
            RoomFillField.RereadSurfaces();
            Debug.Log($"[AUTOTEST tweak] physical: {metals} steel materials all metal with their metal's reflectance, {lifted} too dark lifted, {lowered} too light lowered (of {seen.Count} surface materials)");
        }

        /// <summary>A ceiling lamp from the prefab, made <paramref name="scale"/> of its size (dev tooling: the game hangs its lamps in LevelBuilder).</summary>
        internal static RoomLight Hang(GameObject prefab, Vector3 at, Transform parent, string name, float scale)
        {
            var go = Object.Instantiate(prefab, at, Quaternion.identity, parent);
            go.name = name;
            go.transform.localScale = Vector3.one * scale;
            return go.GetComponent<RoomLight>();
        }

        /// <summary>Places along a side from <paramref name="min"/> to <paramref name="max"/>: <paramref name="inset"/> from its ends, about <paramref name="pitch"/> apart; its middle if it is shorter than that.</summary>
        internal static IEnumerable<float> Line(float min, float max, float inset, float pitch)
        {
            float span = max - min - inset * 2f;
            if (span <= 0.2f) { yield return (min + max) * 0.5f; yield break; }
            int n = Mathf.Max(1, Mathf.RoundToInt(span / pitch));
            for (int i = 0; i <= n; i++) yield return min + inset + span * i / n;
        }

        /// <summary>What a ceiling lamp of intensity 1 sends over the whole sphere as it is drawn now (its cookie times its gain under itself).</summary>
        internal static float LampFlux()
        {
            const int steps = 400;
            float sum = 0f;
            for (int i = 0; i < steps; i++)
            {
                float y = -1f + (i + 0.5f) * 2f / steps;
                sum += LightSource.LampPool > 0f ? LightMath.PoolCookie(y, LightMath.SoftCeilingShare) : LightMath.Cookie(y, LightSource.CeilingGlow > 0f ? LightMath.SoftCeilingShare : 0f);
            }
            return sum * (2f / steps) * 2f * Mathf.PI * (LightSource.LampPool > 0f ? LightMath.PoolGain(LightSource.LampPool) : 1f);
        }

        /// <summary>What a spot of intensity 1 sends into its cone (full angles, degrees).</summary>
        internal static float SpotFlux(float outer, float inner)
        {
            const int steps = 400;
            float half = outer * 0.5f * Mathf.Deg2Rad, sum = 0f;
            for (int i = 0; i < steps; i++)
            {
                float a = (i + 0.5f) * half / steps;
                sum += LightMath.SpotFactor(a * Mathf.Rad2Deg, inner, outer) * Mathf.Sin(a);
            }
            return sum * (half / steps) * 2f * Mathf.PI;
        }
    }
}
