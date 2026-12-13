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
    /// The scenario "look": the rendering benchmark. The house's staff kitchen (a hospital's: SEED / LEVEL pick the house),
    /// its cupboards opened, photographed from the same two places under one rendering variant after another — the lamps'
    /// pools, the room's fill, the bounced light, soft shadows, the materials' wear and gloss — so the variants can be set
    /// side by side. Rendering only; the variants are put back after their shots.
    /// </summary>
    public sealed class LookShotsScenarios : DevScenarioSet
    {
        internal LookShotsScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator LookScenario()
        {
            var l = ActiveLevel.Layout;
            GameSettings.ShowFps = true;   // (the frame time is read off the shots)
            GameSettings.VSync = false;    // (…and is the frame's own, not the screen's)
            // -texsize Quarter: the texture size switched once the house is up, as a player does in the settings (smaller:
            // the models' maps are cut on the card; bigger waits for a restart); not saved
            Log($"look: texture size {GameSettings.TextureSize} at the start");
            if (System.Enum.TryParse<TextureSize>(Arg("-texsize") ?? "", true, out var texSize) && texSize != GameSettings.TextureSize)
            {
                GameSettings.TextureSize = texSize;
                Log($"look: texture size switched to {texSize}");
                yield return new WaitForSeconds(4f);
            }
            // a lit kitchen first (the biggest), then a dark one; a lounge where there is no kitchen
            var room = l.Rooms.Where(r => r.Type == RoomType.Kitchen && !r.Flicker).OrderBy(r => r.Dark).ThenByDescending(r => r.Area).FirstOrDefault()
                ?? l.Rooms.Where(r => r.Type == RoomType.Lounge && !r.Flicker).OrderBy(r => r.Dark).ThenByDescending(r => r.Area).FirstOrDefault();
            if (room == null) { Log("look: no kitchen or lounge in this house"); yield break; }
            var props = ActiveLevel.Props.Where(p => p != null && l.RoomAt(p.transform.position + Vector3.up * 0.3f) == room).ToList();
            var anchor = props.FirstOrDefault(p => p.name.Contains("Stove")) ?? props.FirstOrDefault(p => p.name.Contains("KitchenSink")) ?? props.FirstOrDefault();
            Log($"look: room {room.Id} {room.Type} {room.Area:0} m2 on floor {room.Floor}{(room.Dark ? " (dark: its lights switched on)" : "")}, {props.Count} props, anchor {(anchor != null ? anchor.name : "none")}");
            if (room.Dark && Me.IsServer)
                GameManager.Instance?.Features.SwitchLightsServer(room.Id);
            Me.Cheats.RequestCheat(Cheat.KillRobots, true); // (no drone flies into the shot and raises the alarm)
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            yield return new WaitForSeconds(1f);

            // open every cupboard and drawer of the room (as a searching player leaves them)
            var toggle = typeof(GameLocks).GetMethod("ToggleStorageServer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (toggle == null) Log("look: FAIL — GameLocks.ToggleStorageServer is gone: the cupboards stay shut");
            foreach (var s in Items.Storage.All.ToList())
            {
                if (s == null || s.Index < 0 || l.RoomAt(s.transform.position + Vector3.up * 0.3f) != room) continue;
                Me.Placement.TeleportOwner(s.transform.position + s.transform.forward * 0.9f, Quaternion.LookRotation(-s.transform.forward));
                yield return null;
                for (int part = 0; part < s.PartCount; part++)
                    if (!s.IsOpen(part)) toggle?.Invoke(GameManager.Instance.Locks, new object[] { Me, s.Index, part });
                yield return null;
            }
            yield return new WaitForSeconds(7f); // (the house's entry banner, shown when the player first stands in the house, goes first)

            // the two places: across the room at the run (as the player's shots were), and close in front of it
            var front = anchor != null ? Flat(anchor.transform.forward).normalized : Vector3.forward;
            var at = anchor != null ? anchor.transform.position : room.Center;
            var side = Vector3.Cross(Vector3.up, front);
            var views = new List<(string name, Vector3 feet, Vector3 target)>
            {
                ("room", at + front * 3.4f + side * 1.6f, at + Vector3.up * 0.9f - side * 0.6f),
                ("close", at + front * 1.5f + side * 0.6f, at + Vector3.up * 0.7f + side * 0.4f),
            };
            // round nineteen (edges and stripes): the fridge's edge close, three-quarters on, and a nurse station's front
            var fridge = props.FirstOrDefault(p => p.name.Contains("Fridge"));
            if (fridge != null)
            {
                var f = Flat(fridge.transform.forward).normalized;
                var fs = Vector3.Cross(Vector3.up, f);
                views.Add(("fridge", fridge.transform.position + f * 1.3f + fs * 0.9f, fridge.transform.position + Vector3.up * 1.0f));
            }
            for (int i = 0; i < views.Count; i++)
            {
                // (in the room, on its floor)
                var v = views[i];
                var feet = v.feet;
                for (int k = 0; k < 10 && l.RoomAt(feet + Vector3.up * 0.3f) != room; k++) feet = Vector3.Lerp(feet, at + front * 1f, 0.2f);
                views[i] = (v.name, new Vector3(feet.x, room.Center.y + 0.05f, feet.z), v.target);
            }

            var desk = ActiveLevel.Props.FirstOrDefault(p => p != null && p.name.Contains("NurseStationDesk"));
            if (desk != null)
            {
                var f = Flat(desk.transform.forward).normalized;
                // both its faces (the corridor's and the staff's), the lights on where it stands and where the camera does
                // (the switch is a toggle: each dark room once, and not the kitchen, switched on above)
                var lit = new HashSet<int> { room.Id };
                foreach (var (tag, from) in new[] { ("desk", desk.transform.position + f * 2.4f), ("deskback", desk.transform.position - f * 2.4f) })
                {
                    foreach (var at2 in new[] { desk.transform.position, from })
                    {
                        var r2 = l.RoomAt(new Vector3(at2.x, desk.transform.position.y + 0.3f, at2.z));
                        if (r2 != null && r2.Dark && Me.IsServer && lit.Add(r2.Id)) GameManager.Instance?.Features.SwitchLightsServer(r2.Id);
                    }
                    views.Add((tag, from, desk.transform.position + Vector3.up * 0.55f));
                }
            }
            foreach (var (name, feet, target) in views) Log($"look: view {name} from {feet:0.00} to {target:0.00}");
            Log($"look: settings — smoothing {GameSettings.Smoothing}, texture size {GameSettings.TextureSize}, old lighting {DevFlags.OldLighting}, old textures {DevFlags.OldTextures}, fov {GameSettings.Fov:0}");
            // the room's reflection is a picture taken a while ago (RoomProbes.RefreshEvery): left to itself it is re-taken
            // once somewhere in the run, under whichever variant is on — so every variant takes its own, and waits for it
            IEnumerator FreshProbes()
            {
                var eye = Me.Camera.transform.position;
                foreach (var p in RoomProbe.All)
                    if (p != null && p.LampsThen >= 0f && p.Box.SqrDistance(eye) < 14f * 14f) p.Take(p.LampsThen, Time.time); // (by its room's box, as the game counts its reach)
                for (float until = Time.time + 4f; Time.time < until && RoomProbe.All.Any(p => p != null && p.Busy);) yield return null;
            }
            // (the first variant once more at the end, "…_again": what differs between its two shots is the run's own noise
            // and whatever leaked from the variants between — a change smaller than that is no finding)
            var variants = LookVariants().ToList();
            if (variants.Count > 1) variants.Add((variants[0].Item1 + "_again", variants[0].Item2));
            foreach (var (label, apply) in variants)
            {
                var undo = apply();
                yield return new WaitForSeconds(0.6f);
                yield return FreshProbes();
                foreach (var (name, feet, target) in views)
                {
                    LookAtFrom(new Pose(feet, Quaternion.LookRotation(Flat(target - feet))), target);
                    yield return new WaitForSeconds(0.8f); // (the temporal filter and the room's reflections settle; Surface Cache GI needs 4 s)
                    yield return Shot($"{name}_{label}");
                }
                undo?.Invoke();
                yield return null;
            }
            Log("look: done");
        }

        /// <summary>The rendering variants of the "look" scenario: a name and what to change (it returns how to put it back).</summary>
        static IEnumerable<(string, System.Func<System.Action>)> LookVariants()
        {
            var style = VisualStyles.Current;
            float bounce = style != null ? style.Grade.Bounce : 0f, reach = style != null ? style.Grade.BounceReach : 1.6f;
            System.Action Fill(float k)
            {
                float was = RoomFillField.Strength;
                RoomFillField.Strength = was * k;
                return () => RoomFillField.Strength = was;
            }
            System.Action Pool(float pool)
            {
                float was = LightSource.LampPool;
                LightSource.LampPool = pool;
                return () => LightSource.LampPool = was;
            }
            System.Action Bounce(float strength)
            {
                VisualStyles.Bounce(strength, reach);
                return () => VisualStyles.Bounce(bounce, reach);
            }
            System.Action Soft()
            {
                var changed = new List<(UniversalAdditionalLightData, SoftShadowQuality)>();
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional || !light.TryGetComponent<UniversalAdditionalLightData>(out var d)) continue;
                    changed.Add((d, d.softShadowQuality));
                    d.softShadowQuality = SoftShadowQuality.High;
                }
                return () => { foreach (var (d, q) in changed) if (d != null) d.softShadowQuality = q; };
            }
            System.Action Materials(float wear, float gloss)
            {
                var was = new List<(Material, string, float)>();
                var seen = new HashSet<Material>();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !seen.Add(m) || m.shader == null || m.shader.name != "Stealth/Surface") continue;
                        foreach (var p in new[] { "_EdgeWear", "_Smudges", "_Stains", "_Streaks", "_Scratches", "_Corners", "_FloorDirt" })
                            if (m.HasProperty(p)) { float v = m.GetFloat(p); was.Add((m, p, v)); m.SetFloat(p, v * wear); }
                        if (gloss > 0f && m.HasProperty("_Smoothness"))
                        {
                            float v = m.GetFloat("_Smoothness");
                            was.Add((m, "_Smoothness", v));
                            m.SetFloat("_Smoothness", Mathf.Min(0.85f, v + gloss));
                        }
                    }
                return () => { foreach (var (m, p, v) in was) if (m != null) m.SetFloat(p, v); };
            }
            System.Func<System.Action> All(params System.Func<System.Action>[] parts) => () =>
            {
                var undo = parts.Select(p => p()).ToList();
                return () => { for (int i = undo.Count - 1; i >= 0; i--) undo[i]?.Invoke(); };
            };
            // a "bounce light" under every burning lamp (experiment, not game code: built here, thrown away after the shots):
            // where the lamp's light lands on the floor, a weak shadowless spot aimed up, tinted by the floor — the light the
            // floor gives back to the ceiling, the undersides and the open doors near the lamp, and nothing far from it
            System.Action BounceLights(float k, float range, bool shadows)
            {
                var made = new List<GameObject>();
                var eye = Me != null && Me.Camera != null ? Me.Camera.transform.position : Vector3.zero; // (Camera.main is null in the game: the player's camera is untagged)
                foreach (var lamp in RoomLight.All)
                {
                    if (lamp == null || lamp.Output.maxColorComponent < 0.01f) continue;
                    var light = lamp.Lamp != null ? lamp.Lamp : lamp.GetComponentInChildren<Light>();
                    if (light == null || !light.enabled || (light.transform.position - eye).sqrMagnitude > 30f * 30f) continue;
                    var from = light.transform.position;
                    if (!Physics.Raycast(from + Vector3.down * 0.05f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var albedo = new Color(0.3f, 0.3f, 0.3f);
                    var mat = hit.collider.TryGetComponent<Renderer>(out var r) ? r.sharedMaterial : null;
                    if (mat != null && mat.HasProperty("_BaseColor")) albedo = Color.Lerp(albedo, mat.GetColor("_BaseColor").linear * 0.6f, 0.6f);
                    var go = new GameObject("LookBounce");
                    go.transform.SetPositionAndRotation(hit.point + Vector3.up * 0.08f, Quaternion.LookRotation(Vector3.up));
                    var b = go.AddComponent<Light>();
                    b.type = LightType.Spot;
                    b.spotAngle = 165f;
                    b.innerSpotAngle = 40f;
                    b.range = range;
                    var lin = lamp.Output; // linear colour × intensity
                    var tint = new Color(lin.r * albedo.r, lin.g * albedo.g, lin.b * albedo.b);
                    float level = tint.maxColorComponent;
                    b.color = level > 0f ? (tint / level).gamma : Color.white;
                    b.intensity = level * k;
                    b.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                    made.Add(go);
                }
                Debug.Log($"[AUTOTEST look] bounce lights: {made.Count} (k {k}, range {range}, shadows {shadows})");
                return () => { foreach (var go in made) if (go != null) Object.Destroy(go); };
            }
            // every Stealth/Surface material's properties scaled (name → factor); put back after
            System.Action Scale(params (string prop, float k)[] changes)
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
            System.Action Global(string name, float value)
            {
                float was = Shader.GetGlobalFloat(name);
                Shader.SetGlobalFloat(name, value);
                return () => Shader.SetGlobalFloat(name, was);
            }
            (string, float)[] Grime(float k) => new[] { ("_Smudges", k), ("_Scratches", k), ("_Stains", k), ("_Streaks", k), ("_Corners", k), ("_FloorDirt", k) };
            // the grade of the screen (the post-processing volume VisualStyles fills): change it, put it back
            System.Action Grade(System.Action<UnityEngine.Rendering.VolumeProfile> change)
            {
                var profile = Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None)
                    .Where(v => v.isGlobal && v.sharedProfile != null).Select(v => v.sharedProfile).FirstOrDefault();
                if (profile == null) return null;
                // (a copy of the profile alone still points at the same components: a change to them was a change to the
                // game's own grade, and stayed for every later variant — the components are copied too)
                var copy = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                foreach (var c in profile.components) if (c != null) copy.components.Add(Object.Instantiate(c));
                var volume = Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None).First(v => v.sharedProfile == profile);
                change(copy);
                volume.sharedProfile = copy;
                return () =>
                {
                    if (volume != null) volume.sharedProfile = profile;
                    foreach (var c in copy.components) if (c != null) Object.Destroy(c);
                    Object.Destroy(copy);
                };
            }
            void Natural(UnityEngine.Rendering.VolumeProfile p)
            {
                if (p.TryGet<ColorAdjustments>(out var c)) { c.saturation.Override(0f); c.contrast.Override(0f); }
            }
            void NoFilters(UnityEngine.Rendering.VolumeProfile p)
            {
                if (p.TryGet<SplitToning>(out var s)) s.active = false;
                if (p.TryGet<ChromaticAberration>(out var ca)) ca.active = false;
                if (p.TryGet<Vignette>(out var v)) v.active = false;
                if (p.TryGet<FilmGrain>(out var g)) g.active = false;
                if (p.TryGet<WhiteBalance>(out var w)) w.active = false;
            }
            void Neutral(UnityEngine.Rendering.VolumeProfile p)
            {
                // Neutral compresses less than ACES: the same picture needs less exposure
                if (p.TryGet<Tonemapping>(out var t)) t.mode.Override(TonemappingMode.Neutral);
                if (p.TryGet<ColorAdjustments>(out var c)) c.postExposure.Override(c.postExposure.value - 0.5f);
            }
            System.Action Fov(float fov)
            {
                float was = GameSettings.Fov;
                GameSettings.Fov = fov;
                return () => GameSettings.Fov = was;
            }
            // round six: our own shading (SurfaceLighting.hlsl) and the ceiling panels as rectangles, alone and with the
            // candidates (bounce ×2 shadowed, natural saturation, field of view 65)
            System.Action Lit() => BounceLights(2f, 5f, true);
            System.Action Brdf() => Global("_StealthBrdf", 1f);
            System.Action Panels() => Global("_StealthArea", 1f);
            System.Action Candidates() => All(Lit, () => Grade(Natural), () => Fov(65f))();
            // round seven: gloss. Every material in view logged once; the style kit's plain-Lit pieces (floors) moved onto
            // Stealth/Surface (else our shading and the panels never reach the floor); smoothness as the real things have it
            var surface = Shader.Find("Stealth/Surface");
            IEnumerable<Material> InView()
            {
                var seen = new HashSet<Material>();
                var eye = Me != null && Me.Camera != null ? Me.Camera.transform.position : Vector3.zero; // (Camera.main is null in the game: the player's camera is untagged)
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || (r.bounds.center - eye).sqrMagnitude > 20f * 20f) continue;
                    foreach (var m in r.sharedMaterials) if (m != null && seen.Add(m)) yield return m;
                }
            }
            foreach (var m in InView())
                Debug.Log($"[AUTOTEST look] material {m.name} | {m.shader.name} | smooth {(m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f):0.00} | smudges {(m.HasProperty("_Smudges") ? m.GetFloat("_Smudges") : -1f):0.00}");
            System.Action KitOnOurs()
            {
                var was = new List<(Material, Shader)>();
                // (no mask of its own: not metal, unoccluded, smoothness all from _Smoothness — the shader's default white would be metal)
                var mask = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
                mask.SetPixel(0, 0, new Color(0f, 1f, 1f, 1f));
                mask.Apply();
                foreach (var m in InView().ToList())
                {
                    if (m.shader == null || m.shader.name != "Universal Render Pipeline/Lit" || surface == null) continue;
                    if (m.GetFloat("_Surface") > 0.5f || m.IsKeywordEnabled("_EMISSION")) continue; // glass, glowing things stay
                    was.Add((m, m.shader));
                    m.shader = surface;
                    m.SetFloat("_Smudges", 0f);
                    m.SetFloat("_EdgeWear", 0f);
                    m.SetFloat("_FloorDirt", 0f);
                    m.SetTexture("_MetallicGlossMap", mask);
                }
                Debug.Log($"[AUTOTEST look] kit materials moved onto Stealth/Surface: {was.Count}");
                return () => { foreach (var (m, s) in was) if (m != null) m.shader = s; };
            }
            // what each kind of surface is in the real world (smoothness): from the surface named in the material's name
            float? RealGloss(Material m, float now)
            {
                string n = m.name.ToLowerInvariant();
                if (m.shader == surface && m.GetTexture("_MetallicGlossMap") == null || n.Contains("floor")) // (kit floors: sheet vinyl, polished)
                    return n.Contains("floor") ? 0.72f : (float?)null;
                (string key, float k)[] table =
                {
                    ("_stone", 2.7f), ("_laminate", 1.25f), ("_wallpaint", 1.35f), ("_plastic", 1.2f), ("_steel", 1.15f),
                    ("_leather", 1.3f), ("_wood", 1.2f), ("_oak", 1.2f), ("_gloss", 1.05f), ("_ceramic", 1.05f), ("_powdercoat", 1.15f),
                };
                foreach (var (key, k) in table) if (n.Contains(key)) return now * k;
                if (n.StartsWith("wall") || n.Contains("paint")) return now * 1.35f;
                return null;
            }
            System.Action Gloss(float smudges)
            {
                var was = new List<(Material, string, float)>();
                foreach (var m in InView().ToList())
                {
                    if (m.shader == null || !m.HasProperty("_Smoothness")) continue;
                    float now = m.GetFloat("_Smoothness");
                    var to = RealGloss(m, now);
                    if (to.HasValue) { was.Add((m, "_Smoothness", now)); m.SetFloat("_Smoothness", to.Value); }
                    if (m.shader == surface && m.HasProperty("_Smudges")) { was.Add((m, "_Smudges", m.GetFloat("_Smudges"))); m.SetFloat("_Smudges", m.GetFloat("_Smudges") * smudges); }
                }
                return () => { foreach (var (m, p, v) in was) if (m != null) m.SetFloat(p, v); };
            }
            System.Action Ours() => All(Brdf, Panels)();
            // round nine: the diffuse lit by the room's probe (SurfaceLighting.hlsl StealthProbeDiffuse), with the screen's room
            // fill off (it would count the same light twice) or kept
            System.Action Gi(float k) => All(Ours, () => Global("_StealthProbeGI", k))();
            // diagnostic: what the probes near the camera are doing (their strength is the style's StyleGrade.Probes)
            System.Action ProbeLog(string when)
            {
                var eye = Me != null && Me.Camera != null ? Me.Camera.transform.position : Vector3.zero; // (Camera.main is null in the game: the player's camera is untagged)
                Debug.Log($"[AUTOTEST look] probes {when}: field strength {RoomProbeField.Strength:0.00}");
                foreach (var p in RoomProbe.All)
                {
                    if (p == null || p.Box.SqrDistance(eye) > 15f * 15f) continue;
                    var tex = p.Probe.realtimeTexture != null ? (Texture)p.Probe.realtimeTexture : p.Probe.texture;
                    Debug.Log($"[AUTOTEST look] probe room {p.Room} enabled {p.Probe.enabled} intensity {p.Probe.intensity:0.00} taken {(p.LampsThen >= 0f)} lamps {p.LampsThen:0.00} age {Time.time - p.TakenAt:0.0} s box {p.Box.size} contains eye {p.Box.Contains(eye)} tex {(tex != null ? tex.name + " " + tex.width : "none")} mode {p.Probe.mode} hdr {p.Probe.hdr}");
                }
                return null;
            }
            System.Action ProbesFull()
            {
                float was = RoomProbeField.Strength;
                RoomProbeField.Strength = 1f;
                return () => RoomProbeField.Strength = was;
            }
            // round twelve: the lamps' glowing panels kept out of the probes' pictures (an empty layer the probes skip; the
            // camera still sees them) — the probe light no longer counts the lamp twice
            System.Action NoLampsInProbes()
            {
                const int layer = 13;
                var cam = PlayerController.Local != null && PlayerController.Local.Camera != null ? PlayerController.Local.Camera : Camera.main;
                var eye = cam != null ? cam.transform.position : Vector3.zero;
                var layers = new List<(GameObject, int)>();
                void Hide(Renderer r) { if (r == null) return; layers.Add((r.gameObject, r.gameObject.layer)); r.gameObject.layer = layer; }
                foreach (var lamp in RoomLight.All)
                {
                    if (lamp == null) continue;
                    if (lamp.Panels != null) foreach (var r in lamp.Panels) Hide(r);
                    if (lamp.Cores != null) foreach (var r in lamp.Cores) Hide(r);
                    Hide(lamp.Halo);
                }
                var masks = new List<(RoomProbe, int)>();
                void Retake() { foreach (var (p, _) in masks) if (p != null && p.LampsThen >= 0f) p.Take(p.LampsThen, Time.time); }
                foreach (var p in RoomProbe.All)
                {
                    if (p == null || p.Box.SqrDistance(eye) > 25f * 25f) continue;
                    masks.Add((p, p.Probe.cullingMask));
                    p.Probe.cullingMask &= ~(1 << layer);
                }
                Retake();
                Debug.Log($"[AUTOTEST look] lamp glow kept out of {masks.Count} probes ({layers.Count} renderers)");
                return () =>
                {
                    foreach (var (go, l) in layers) if (go != null) go.layer = l;
                    foreach (var (p, m) in masks) if (p != null) p.Probe.cullingMask = m;
                    Retake();
                };
            }
            System.Action Clean(float k) => All(() => Gi(k), () => Fill(0f), ProbesFull, NoLampsInProbes)();
#if SURFACE_CACHE
            // rounds 13-17, reverted (to try again: the "Surface Cache GI" note in the stealth-styles skill lists what it needs,
            // static batching off and the shader's debug globals among them): URP's Surface Cache GI, on by default once its
            // renderer feature is there, off by its volume override.
            System.Action SurfaceCache(bool on) => Grade(p =>
            {
                var o = p.TryGet<SurfaceCacheGIVolumeOverride>(out var have) ? have : p.Add<SurfaceCacheGIVolumeOverride>(true);
                o.enabled.Override(on);
            });
            // round fifteen: why the bounce is weak. Room fill off and our shading in all; "view" shows the light arriving
            // from all round alone (_StealthGiView), "x" multiplies it (_StealthGiScale).
            System.Action Base(bool on) => All(() => SurfaceCache(on), () => Fill(0f), Ours)();
            System.Action Small() => Grade(p =>
            {
                var o = p.TryGet<SurfaceCacheGIVolumeOverride>(out var have) ? have : p.Add<SurfaceCacheGIVolumeOverride>(true);
                o.volumeSize.Override(32f);
                o.volumeResolution.Override(64);
            });
            // round sixteen: the default volume (128 m at 32) gave a room nearly nothing; 32 m at 64 gave plenty. At real strength:
            yield return ("0_now", () => SurfaceCache(false));
            yield return ("1_off_ours", () => Base(false));
            yield return ("2_small", All(() => Base(true), Small));
            yield return ("3_small_x2", All(() => Base(true), Small, () => Global("_StealthGiScale", 2f)));
            yield return ("4_small_fill", All(() => SurfaceCache(true), Ours, Small));
            yield return ("5_small_view", All(() => Base(true), Small, () => Global("_StealthGiView", 1f)));
#else
            // round eighteen: three gaps of the physically based look, against our shading (Ours) each.
            // every Stealth/Surface material of the scene, once
            List<Material> Surfaces()
            {
                var seen = new HashSet<Material>();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.shader != null && m.shader.name == "Stealth/Surface") seen.Add(m);
                return seen.ToList();
            }
            // (a) the room's reflection on matte things too (the builder turns it off below smoothness 0.6 and metal 0.5)
            System.Action MirrorsAll()
            {
                var off = Surfaces().Where(m => m.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF")).ToList();
                foreach (var m in off) { m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_EnvironmentReflections", 1f); }
                Debug.Log($"[AUTOTEST look] reflections on {off.Count} matte materials");
                return () => { foreach (var m in off) if (m != null) { m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_EnvironmentReflections", 0f); } };
            }
            // the surface a material wears, from its name ("PropBody_powdercoat_8E9290")
            string SurfaceOf(Material m, IEnumerable<string> names) =>
                names.OrderByDescending(n => n.Length).FirstOrDefault(n => m.name.Contains("_" + n + "_") || m.name.EndsWith("_" + n) || m.name.Contains("_" + n + " "));
            // (b) the scans' own colour (Resources/LookTest, written by Tools/Art/lookdev_raw_albedo.py and not kept in the project — a Resources folder ships with the game; without them this variant changes nothing): natural things as scanned, painted
            // ones keep their colour but take the scan's hue and contrast (the tint times the neutral / raw mean)
            System.Action ScanColours()
            {
                var k = new Dictionary<string, Color>();
                var table = Resources.Load<TextAsset>("LookTest/means");
                foreach (var line in (table != null ? table.text : "").Split('\n'))
                {
                    var p = line.Trim().Split(' ');
                    if (p.Length == 4) k[p[0]] = new Color(float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture));
                }
                var natural = new HashSet<string> { "steel", "cardboard", "paper", "wood", "oak", "timber" };
                var was = new List<(Material, Texture, Color)>();
                foreach (var m in Surfaces())
                {
                    var s = SurfaceOf(m, k.Keys);
                    var raw = s != null ? Resources.Load<Texture2D>("LookTest/" + s) : null;
                    if (raw == null) continue;
                    var tint = m.GetColor("_BaseColor");
                    was.Add((m, m.GetTexture("_BaseMap"), tint));
                    m.SetTexture("_BaseMap", raw);
                    var lin = tint.linear;
                    m.SetColor("_BaseColor", natural.Contains(s) ? Color.white : new Color(lin.r * k[s].r, lin.g * k[s].g, lin.b * k[s].b).gamma);
                }
                Debug.Log($"[AUTOTEST look] scan colours on {was.Count} materials ({k.Count} surfaces): {string.Join(", ", was.Select(w => w.Item1.name))}");
                return () => { foreach (var (m, t, c) in was) if (m != null) { m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", c); } };
            }
            // (c) real metals: fully metal, and the colour a metal reflects (physicallybased.info, linear) over the neutral
            // steel scan (its albedo is about 0.86 bright: the colour makes up for it)
            System.Action RealMetals()
            {
                (string key, Color f0)[] metals =
                {
                    ("Gold", new Color(1.000f, 0.766f, 0.336f)), ("Brass", new Color(0.910f, 0.778f, 0.423f)),
                    ("Copper", new Color(0.955f, 0.638f, 0.538f)), ("Alu", new Color(0.913f, 0.922f, 0.924f)),
                    ("Chrome", new Color(0.550f, 0.556f, 0.554f)),
                };
                var stainless = new Color(0.672f, 0.637f, 0.585f);
                var was = new List<(Material, Color, float)>();
                foreach (var m in Surfaces())
                {
                    var metal = metals.FirstOrDefault(x => m.name.Contains(x.key));
                    bool steel = SurfaceOf(m, new[] { "steel" }) != null;
                    if (metal.key == null && !steel) continue;
                    var f0 = metal.key != null ? metal.f0 : stainless;
                    was.Add((m, m.GetColor("_BaseColor"), m.GetFloat("_Metallic")));
                    // (the colour makes up for the map under it — the neutral steel scan is about 0.73 bright, a raw scan
                    // that ScanColours has put there much less: over the wrong mean the metal came out three times too dark)
                    var map = m.GetTexture("_BaseMap");
                    // (MaterialGloss.Mean: in a player the map is drawn into a linear target — its mean is linear already;
                    // in the editor it is the file's bytes, sRGB)
                    var mean = map != null ? MaterialGloss.Mean(map) : Color.white;
                    var under = Application.isEditor ? mean.linear : mean;
                    m.SetColor("_BaseColor", new Color(f0.r / Mathf.Max(under.r, 0.05f), f0.g / Mathf.Max(under.g, 0.05f), f0.b / Mathf.Max(under.b, 0.05f)).gamma);
                    m.SetFloat("_Metallic", 1f);
                }
                Debug.Log($"[AUTOTEST look] real metals on {was.Count} materials: {string.Join(", ", was.Select(w => w.Item1.name))}");
                return () => { foreach (var (m, c, v) in was) if (m != null) { m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", v); } };
            }
            // round nineteen: what draws the ragged edges and the stripes the player sees — the smoothing, the models' baked
            // maps, the texture size, the specular anti-aliasing and the screen passes, one off at a time
            System.Action Smooth(Smoothing s)
            {
                var was = GameSettings.Smoothing;
                GameSettings.Smoothing = s;
                return () => GameSettings.Smoothing = was;
            }
            System.Action TexSize(TextureSize s)
            {
                var was = GameSettings.TextureSize;
                GameSettings.TextureSize = s;
                return () => GameSettings.TextureSize = was;
            }
            System.Action Contact(float k)
            {
                float was = ContactShadows.Strength;
                ContactShadows.Strength = k;
                return () => ContactShadows.Strength = was;
            }
            yield return ("0_now", () => null);
            yield return ("1_smooth_off", () => Smooth(Smoothing.Off));
            yield return ("2_smaa", () => Smooth(Smoothing.Smaa));
            System.Action OldTextures()
            {
                // (the game sets _ShapesOff every frame from this setting: the models' maps off, 2K scans read a level down)
                bool was = DevFlags.OldTextures;
                DevFlags.OldTextures = true;
                return () => DevFlags.OldTextures = was;
            }
            yield return ("3_no_shapes", OldTextures);
            yield return ("4_tex_full", () => TexSize(TextureSize.Full));
            yield return ("5_no_specaa", () => Global("_SpecularAAOff", 1f));
            yield return ("6_no_bounce", () => Bounce(0f));
            yield return ("7_no_contact", () => Contact(0f));
            yield return ("8_no_fill", () => Fill(0f));
            // (round eighteen's: Ours, All(Ours, MirrorsAll), All(Ours, RealMetals); ScanColours needs python Tools/Art/lookdev_raw_albedo.py)
#endif
        }
    }
}
