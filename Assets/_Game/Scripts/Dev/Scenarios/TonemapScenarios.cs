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
using static Stealth.Dev.GiScenarios;
using static Stealth.Dev.GlossScenarios;
using static Stealth.Dev.GridScenarios;
using static Stealth.Dev.LayoutsScenarios;
using static Stealth.Dev.MirrorsScenarios;
using static Stealth.Dev.RoomExportScenarios;
using static Stealth.Dev.SheensScenarios;
using static Stealth.Dev.SkyScenarios;
using static Stealth.Dev.WalkRecordScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): TonemapScenario.
    /// </summary>
    public sealed class TonemapScenarios : DevScenarioSet
    {
        internal TonemapScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "tonemap" (2026-12-13, PhotorealismTodo section 4): AgX tested fairly against the style's curve (ACES until 2026-12-13, AgX at contrast 1.45 since), and
        /// bloom as veiling glare (no threshold, a few per cent, wide) — the same views (<see cref="PictureVariants"/>: a lit
        /// room from two corners, another, a corridor, a dark room) in each variant; only the curve and the bloom change.
        /// </summary>
        internal IEnumerator TonemapScenario() => Auto.Gi.PictureVariants("tonemap", null, 2f, new List<(string, Func<Action>)>
        {
            ("a_now", () => null),
            ("b_agx", () => Curve(TonemappingMode.AgX, 1.193f, 0.18f)),
            ("c_agx_firm", () => Curve(TonemappingMode.AgX, 1.45f, 0.16f)),
            ("d_agx_firmer", () => Curve(TonemappingMode.AgX, 1.7f, 0.15f)),
            ("e_now_veil", () => Veil(0.05f, 0.8f)),
            ("f_agx_firm_veil", () => Both(Curve(TonemappingMode.AgX, 1.45f, 0.16f), Veil(0.05f, 0.8f))),
        });

        internal static VolumeProfile TopProfile() =>
            Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();

        /// <summary>A parameter overridden; its undo is added to <paramref name="undo"/>.</summary>
        internal static void Put<T>(List<Action> undo, VolumeParameter<T> p, T value)
        {
            var was = p.value;
            bool on = p.overrideState;
            undo.Add(() => { p.value = was; p.overrideState = on; });
            p.Override(value);
        }

        /// <summary>The style volume's tone curve set; gives back what restores it.</summary>
        internal static Action Curve(TonemappingMode mode, float contrast, float midGrey)
        {
            var profile = TopProfile();
            if (profile == null || !profile.TryGet<Tonemapping>(out var tone)) return null;
            var undo = new List<Action>();
            Put(undo, tone.mode, mode);
            Put(undo, tone.agxContrast, contrast);
            Put(undo, tone.agxMidGrey, midGrey);
            return () => { for (int i = undo.Count - 1; i >= 0; i--) undo[i](); };
        }

        /// <summary>Bloom as the eye's veiling glare: no threshold, <paramref name="intensity"/>, wide scatter; gives back what restores it.</summary>
        internal static Action Veil(float intensity, float scatter)
        {
            var profile = TopProfile();
            if (profile == null || !profile.TryGet<Bloom>(out var bloom)) return null;
            var undo = new List<Action>();
            Put(undo, bloom.threshold, 0f);
            Put(undo, bloom.intensity, intensity);
            Put(undo, bloom.scatter, scatter);
            bool wasActive = bloom.active;
            undo.Add(() => bloom.active = wasActive);
            bloom.active = true;
            return () => { for (int i = undo.Count - 1; i >= 0; i--) undo[i](); };
        }
    }
}
