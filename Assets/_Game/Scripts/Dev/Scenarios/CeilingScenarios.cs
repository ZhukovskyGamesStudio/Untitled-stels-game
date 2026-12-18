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
using static Stealth.Dev.FixtureScenarios;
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
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): CeilingScenario.
    /// </summary>
    public sealed class CeilingScenarios : DevScenarioSet
    {
        internal CeilingScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "ceiling" (experiment 2026-12-08): the ceilings are near-white (0.83–0.88) yet render near-black,
        /// because the lamps hang right under them and nothing else lights them. What lights them best, without the uniform
        /// veil the user turned down (a stronger room fill)? The views of <see cref="PictureVariants"/>: as now; the solved
        /// bounce instead of the fill; both; a weak upward light where each lamp's light lands on the floor, without and
        /// with shadows; that with the lamps' colours by room and the floors at a used vinyl's brightness.
        /// Rendering only; everything is put back.
        /// </summary>
        internal IEnumerator CeilingScenario()
        {
            float fill = 0f;
            return Auto.Gi.PictureVariants("ceiling", () => fill = OldFill, 2.5f, new List<(string, Func<Action>)>
            {
                ("a_now", () => null),
                ("b_gi", () => Bounce(0f, 1f)),
                ("c_gi_fill", () => Bounce(fill, 1f)),
                ("d_up", () => UpLights(2f, 5f, false)),
                ("e_up_shadow", () => UpLights(2f, 5f, true)),
                ("f_up_lamps_floor", () => Both(LampsByKind(), UpLights(2f, 5f, true), FloorsAt(0.35f))),
            });
        }

        /// <summary>
        /// A weak upward light under every burning lamp within 30 m of the eye (experiment only: made here, destroyed by
        /// the undo): where the lamp's light lands on the floor, a wide spot aimed up, in the lamp's colour times a floor of
        /// 0.45 — the light the lit floor gives back to the ceiling and the undersides near the lamp, nothing far from it.
        /// </summary>
        internal Action UpLights(float k, float range, bool shadows)
        {
            const float FloorAlbedo = 0.45f; // (the drawn floor is the room's dress, not the slab the ray hits)
            var made = new List<GameObject>();
            var eye = Me != null && Me.Camera != null ? Me.Camera.transform.position : Vector3.zero;
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.Output.maxColorComponent < 0.01f) continue;
                var light = lamp.Lamp != null ? lamp.Lamp : lamp.GetComponentInChildren<Light>();
                if (light == null || !light.enabled || (light.transform.position - eye).sqrMagnitude > 30f * 30f) continue;
                if (!Physics.Raycast(light.transform.position + Vector3.down * 0.05f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                // (a copy of the lamp's own light, turned up; a picture only: robots do not count it)
                var b = Object.Instantiate(light, hit.point + Vector3.up * 0.08f, Quaternion.LookRotation(Vector3.up));
                if (b.TryGetComponent<LightSource>(out var counted)) counted.enabled = false;
                b.cookie = null;
                b.type = LightType.Spot;
                b.spotAngle = 165f;
                b.innerSpotAngle = 40f;
                b.range = range;
                // (the lamp's own colour now — Recolor reaches Output only on the lamp's next update — at Output's brightness)
                var hue = lamp.Colors.color.linear;
                var tint = hue * (Luma(lamp.Output) / Mathf.Max(Luma(hue), 1e-4f) * FloorAlbedo);
                float level = tint.maxColorComponent;
                b.color = level > 0f ? (tint / level).gamma : Color.white;
                b.intensity = level * k;
                b.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                made.Add(b.gameObject);
            }
            Debug.Log($"[AUTOTEST ceiling] up lights: {made.Count} (k {k}, range {range}, shadows {shadows})");
            return () => { foreach (var go in made) if (go != null) Object.Destroy(go); };
        }
    }
}
