using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Loading;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Stealth.Game;
using static Stealth.Dev.DevAutomation;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// The scenario "closeups": what draws an odd pattern on a piece of furniture seen from a step away (play of
    /// 2026-12-22: blotched dark patches on a white worktop, speckles inside an open cupboard, a broken highlight on a
    /// black screen and in a locker). Each wanted piece (`-props`, names of furniture; a hospital after another is built
    /// until each is found) has its doors opened and is shot from three places a player stands at, under one change at a
    /// time: the smoothing, each screen pass, the lamps' shadows, the room's bounced light, the wear, the models' baked
    /// maps, the textures' bumps, the gloss. `-variants a,b` keeps only those. Rendering only; put back after each shot.
    /// </summary>
    public sealed class CloseupsScenarios : DevScenarioSet
    {
        internal CloseupsScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator CloseupsScenario()
        {
            DevFlags.FreezeRobots = true;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            var wanted = (Arg("-props") ?? "DentalCounter,Lockers,DrugDispenser").Split(',').Where(x => x.Length > 0).ToList();
            var kind = Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Hospital;
            int houses = int.TryParse(Arg("-houses"), out int n) ? n : 30;
            yield return new WaitForSeconds(8f);
            for (int h = 0; h < houses && wanted.Count > 0; h++)
            {
                var l = ActiveLevel.Layout;
                Log($"closeups: house {h} seed {l.Seed}, a {ClinicRooms.SpecialtyOf(l.Seed)} hospital if one, {ActiveLevel.Props.Count} props, of the wanted: {string.Join(", ", wanted.Select(w => w + " " + ActiveLevel.Props.Count(p => p != null && p.name.Contains(w))))}");
                foreach (var name in wanted.ToList())
                {
                    // one that stands under burning ceiling lamps (a room that started dark is switched on; a dead circuit stays dark)
                    GameObject prop = null;
                    foreach (var p in ActiveLevel.Props.Where(p => p != null && p.name.Contains(name)).Take(12))
                    {
                        var room = l.RoomAt(p.transform.position + Vector3.up * 0.3f);
                        if (room == null || room.Flicker) continue;
                        if (room.Dark && Me.IsServer) { GameManager.Instance?.Features.SwitchLightsServer(room.Id); yield return new WaitForSeconds(0.6f); }
                        if (!RoomLight.All.Any(x => x != null && x.Room == room.Id && x.Output.maxColorComponent > 0.01f)) continue;
                        prop = p;
                        break;
                    }
                    if (prop == null) continue;
                    wanted.Remove(name);
                    yield return Shoot(l, prop, name);
                }
                if (wanted.Count == 0) break;
                var before = ActiveLevel.Layout;
                GameManager.Instance.StartHouseServer(kind);
                float t0 = Time.realtimeSinceStartup;
                while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                yield return new WaitForSeconds(8f); // (built, its maps loaded, the lamps settled)
                if (ActiveLevel.Layout == null || ActiveLevel.Layout == before) { Log("closeups: the next house did not load"); break; }
            }
            if (wanted.Count > 0) Log($"closeups: not found in {houses} houses: {string.Join(", ", wanted)}");
            Log("closeups: done");
        }

        IEnumerator Shoot(LevelLayout l, GameObject prop, string name)
        {
            var room = l.RoomAt(prop.transform.position + Vector3.up * 0.3f);
            var f = Flat(prop.transform.forward).normalized;
            var side = Vector3.Cross(Vector3.up, f);
            var at = prop.transform.position;
            Me.Placement.TeleportOwner(at + f * 1.2f, Quaternion.LookRotation(-f));
            yield return new WaitForSeconds(6f); // (the entry banner of a new house goes first)

            // its cupboards and drawers open, as a searching player leaves them
            var toggle = typeof(GameLocks).GetMethod("ToggleStorageServer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (toggle == null) Log("closeups: FAIL — GameLocks.ToggleStorageServer is gone: the cupboards stay shut");
            foreach (var s in Storage.All.ToList())
            {
                if (s == null || s.Index < 0 || !(s.gameObject == prop || s.transform.IsChildOf(prop.transform))) continue;
                for (int part = 0; part < s.PartCount; part++)
                    if (!s.IsOpen(part)) toggle?.Invoke(GameManager.Instance.Locks, new object[] { Me, s.Index, part });
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);

            float floor = room.Center.y + 0.05f;
            Vector3 Feet(Vector3 p) => new Vector3(p.x, floor, p.z);
            var views = new List<(string name, Vector3 feet, Vector3 target)>
            {
                ("front", Feet(at + f * 1.3f), at + Vector3.up * 1.45f),                        // the wall cupboards, at eye height
                ("top", Feet(at + f * 0.85f - side * 0.3f), at + Vector3.up * 0.9f + side * 0.2f), // down at the worktop
                ("in", Feet(at + f * 1.05f + side * 0.7f), at + Vector3.up * 0.45f + side * 0.3f), // into the open cupboard below
            };
            Log($"closeups: {name} is {prop.name} in room {room.Id} {room.Type} (seed {l.Seed}), front {f:0.00}");
            var only = Arg("-variants");
            var keep = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            foreach (var (label, apply) in Variants())
            {
                if (keep != null && !keep.Contains(label)) continue;
                var undo = apply();
                yield return new WaitForSeconds(0.5f);
                foreach (var (view, feet, target) in views)
                {
                    LookAtFrom(new Pose(feet, Quaternion.LookRotation(Flat(target - feet))), target);
                    yield return new WaitForSeconds(0.9f); // (the temporal filter and the room's reflections settle)
                    yield return Shot($"{name}_{view}_{label}");
                }
                undo?.Invoke();
                yield return null;
            }
        }

        /// <summary>The changes of the "closeups" scenario: a name and what to change (it returns how to put it back).</summary>
        static IEnumerable<(string, Func<Action>)> Variants()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var data = asset != null && field != null ? field.GetValue(asset) as ScriptableRendererData[] : null;
            Action Feature(string name)
            {
                var feature = data != null && data.Length > 0 ? data[0].rendererFeatures.FirstOrDefault(x => x != null && x.name == name) : null;
                if (feature == null || !feature.isActive) { Debug.Log($"[AUTOTEST closeups] no active renderer feature {name}"); return null; }
                bool pinned = DevFlags.PinnedPasses;
                DevFlags.PinnedPasses = true; // (the smoothing must not switch passes back while a variant runs)
                feature.SetActive(false);
                return () => { feature.SetActive(true); DevFlags.PinnedPasses = pinned; };
            }
            // every Stealth/Surface material's properties scaled (name → factor); put back after
            Action Scale(params (string prop, float k)[] changes)
            {
                var was = new List<(Material, string, float)>();
                var seen = new HashSet<Material>();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !seen.Add(m) || m.shader == null || m.shader.name != "Stealth/Surface") continue;
                        foreach (var (p, k) in changes)
                            if (m.HasProperty(p)) { float v = m.GetFloat(p); was.Add((m, p, v)); m.SetFloat(p, v * k); }
                    }
                return () => { foreach (var (m, p, v) in was) if (m != null) m.SetFloat(p, v); };
            }
            Action Global(string name, float value)
            {
                float was = Shader.GetGlobalFloat(name);
                Shader.SetGlobalFloat(name, value);
                return () => Shader.SetGlobalFloat(name, was);
            }
            yield return ("00_now", () => null);
            yield return ("01_no_smoothing", () =>
            {
                var was = GameSettings.Smoothing;
                GameSettings.Smoothing = Smoothing.Off;
                return () => GameSettings.Smoothing = was;
            });
            yield return ("02_no_ssao", () => Feature("ScreenSpaceAmbientOcclusion"));
            yield return ("03_no_ssr", () => Feature("ScreenSpaceReflection"));
            yield return ("04_no_contact", () =>
            {
                float was = ContactShadows.Strength;
                ContactShadows.Strength = 0f;
                return () => ContactShadows.Strength = was;
            });
            yield return ("05_no_wear", () => Scale(("_Smudges", 0f), ("_Scratches", 0f), ("_Stains", 0f), ("_Streaks", 0f), ("_Corners", 0f), ("_FloorDirt", 0f),
                ("_EdgeWear", 0f), ("_EdgePolish", 0f), ("_Dust", 0f), ("_SheenVary", 0f)));
            yield return ("06_no_corners", () => Scale(("_Corners", 0f)));
            yield return ("07_no_edges", () => Scale(("_EdgeWear", 0f), ("_EdgePolish", 0f)));
            yield return ("08_no_shapes", () =>
            {
                // (the game sets _ShapesOff every frame from this setting: the models' baked maps off)
                bool was = DevFlags.OldTextures;
                DevFlags.OldTextures = true;
                return () => DevFlags.OldTextures = was;
            });
            yield return ("09_no_lamp_shadows", () =>
            {
                bool was = DevFlags.NoLampShadows;
                DevFlags.NoLampShadows = true;
                return () => DevFlags.NoLampShadows = was;
            });
            yield return ("10_no_gi", () =>
            {
                float was = RoomGIField.GIStrength;
                RoomGIField.GIStrength = 0f;
                return () => RoomGIField.GIStrength = was;
            });
            yield return ("11_no_specaa", () => Global("_SpecularAAOff", 1f));
            yield return ("12_flat_normals", () => Scale(("_BumpScale", 0f), ("_Relief", 0f)));
            yield return ("13_matt", () => Scale(("_Smoothness", 0.5f), ("_SmoothLift", 0f)));
            yield return ("14_no_furniture_shade", () =>
            {
                var a = Global("_StealthShadeOff", 1f);
                var b = Global("_StealthSkyOff", 1f);
                return () => { a(); b(); };
            });
        }
    }
}
