using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The room's solved bounce light (<see cref="RoomRadiosity"/>) on what the surface shader does not draw: scanned
    /// furniture, robots, players and whatever else is on the stock lit shader reads its indirect light from spherical
    /// harmonics, so each such renderer is given its own — the ambient light and the bounce at its place
    /// (<see cref="RoomFillField.GIAt"/>, <see cref="AmbientCube.ToSH"/>), looked at again a few a frame (it may move), and
    /// all of them within a few frames when the rooms' light has changed (<see cref="LightChanged"/>: a switch, a lamp
    /// gone out — a house holds thousands, and a few a frame was five seconds of furniture lighting up piece by piece). The even room fill before it lit every pixel of the screen; without this a robot in a lit room
    /// would be lit by the lamps alone. A picture only; main thread; ticked by the house's <see cref="RoomFillField"/>.
    /// </summary>
    public static class RoomGIObjects
    {
        /// <summary>Off: every renderer reads the ambient light alone, as the engine gives it (development: to compare).</summary>
        public static bool Enabled = true;

        /// <summary>The bounce these renderers get, multiplied (development: to see which ones it reaches).</summary>
        public static float Boost = 1f;

        /// <summary>How many renderers carry the bounce now.</summary>
        public static int Count => s_Things.Count;

        const int PerTick = 24;       // renderers looked at again per frame
        const double UrgentMs = 1.0;  // …and for this long a frame while the rooms' light has just changed
        const float ScanEvery = 3f;   // seconds between looks for new renderers
        const float Small = 1.5f;     // half a renderer's width up to which it is a thing (it may move: taken wherever it is)

        static readonly List<(Renderer renderer, LightProbeUsage was, bool bare)> s_Things = new(); // (bare: it had no property block of its own)
        static readonly HashSet<Renderer> s_Seen = new(); // (every renderer looked at once, taken or not)
        static readonly Dictionary<Shader, bool> s_Lit = new();
        static readonly List<Material> s_Materials = new();
        static readonly SphericalHarmonicsL2[] s_One = new SphericalHarmonicsL2[1];
        static MaterialPropertyBlock s_Block;
        static float s_NextScan;
        static int s_Cursor, s_SeenKey = int.MinValue, s_Urgent;
        static readonly System.Diagnostics.Stopwatch s_Watch = new();

        /// <summary>Development: which renderers carry the bounce and are drawn — the commonest materials and objects.</summary>
        public static string Describe()
        {
            var byMaterial = new Dictionary<string, int>();
            var byThing = new Dictionary<string, int>();
            int drawn = 0;
            foreach (var (r, _, _) in s_Things)
            {
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                drawn++;
                var m = r.sharedMaterial;
                string material = m != null ? m.name : "none", thing = r.transform.root == r.transform.parent || r.transform.parent == null ? r.name : r.transform.parent.name;
                byMaterial[material] = byMaterial.GetValueOrDefault(material) + 1;
                byThing[thing] = byThing.GetValueOrDefault(thing) + 1;
            }
            static string Top(Dictionary<string, int> d)
            {
                var list = new List<KeyValuePair<string, int>>(d);
                list.Sort((a, b) => b.Value.CompareTo(a.Value));
                var s = new System.Text.StringBuilder();
                for (int i = 0; i < list.Count && i < 25; i++) s.Append(list[i].Key).Append(' ').Append(list[i].Value).Append(", ");
                return s.ToString();
            }
            return $"{drawn} of {s_Things.Count} are drawn; materials: {Top(byMaterial)}; things: {Top(byThing)}";
        }

        /// <summary>The rooms' light has changed: every renderer is looked at again over the next frames, not in its turn.</summary>
        public static void LightChanged() => s_Urgent = s_Things.Count;

        /// <summary>The next few renderers get the light at their place; new ones are found now and then.</summary>
        public static void Tick(float now, float strength)
        {
            if (!Enabled || strength <= 0f) { Restore(); return; }
            // (a new house or style: the materials may be others)
            int key = StyleDecor.Version * 31 + (ActiveLevel.Layout != null ? ActiveLevel.Layout.GetHashCode() : 0);
            if (key != s_SeenKey) { s_SeenKey = key; s_Seen.Clear(); s_NextScan = 0f; }
            if (now >= s_NextScan) { s_NextScan = now + ScanEvery; Scan(); }
            s_Block ??= new MaterialPropertyBlock();
            Span<Vector3> six = stackalloc Vector3[RoomRadiosity.Axes];
            var ambient = RenderSettings.ambientProbe;
            bool urgent = s_Urgent > 0;
            if (urgent) s_Watch.Restart();
            for (int n = Mathf.Min(urgent ? s_Urgent : PerTick, s_Things.Count); n > 0 && s_Things.Count > 0; n--)
            {
                if (urgent && (s_Urgent-- & 31) == 0 && s_Watch.Elapsed.TotalMilliseconds > UrgentMs) { s_Urgent++; break; }
                if (s_Cursor >= s_Things.Count) s_Cursor = 0;
                var r = s_Things[s_Cursor].renderer;
                // (gone — or it wears the surface shader by now: the house's surfaces are put on after the first look, and
                // nearly every renderer was taken in its stock material and kept its block for good)
                if (r == null || !Stock(r))
                {
                    if (r != null) { r.lightProbeUsage = s_Things[s_Cursor].was; if (s_Things[s_Cursor].bare) r.SetPropertyBlock(null); }
                    s_Things[s_Cursor] = s_Things[^1];
                    s_Things.RemoveAt(s_Things.Count - 1);
                    continue;
                }
                s_Cursor++;
                if (!r.enabled || r.forceRenderingOff) continue;
                s_One[0] = RoomFillField.GIAt(r.bounds.center, six) ? ambient + AmbientCube.ToSH(six, strength * Boost) : ambient;
                r.GetPropertyBlock(s_Block); // (what others set on it stays)
                s_Block.CopySHCoefficientArraysFrom(s_One);
                r.SetPropertyBlock(s_Block);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Enabled = true;
            Boost = 1f;
            s_Things.Clear();
            s_Seen.Clear();
            s_Lit.Clear();
            s_Materials.Clear();
            s_Block = default;
            s_NextScan = default;
            s_Cursor = s_Urgent = default;
            s_SeenKey = int.MinValue;
        }

        /// <summary>Every renderer reads the engine's ambient light again (no house, or the style shows no bounce).</summary>
        public static void Restore()
        {
            foreach (var (r, was, bare) in s_Things)
            {
                if (r == null) continue;
                r.lightProbeUsage = was;
                // (a renderer with a property block is drawn on its own, outside the pipeline's batches)
                if (bare) r.SetPropertyBlock(null);
            }
            s_Things.Clear();
            s_Seen.Clear();
            s_SeenKey = int.MinValue;
            s_Cursor = s_Urgent = 0;
        }

        static void Scan()
        {
            foreach (var r in SceneQuery.AllRenderers())
            {
                if (!s_Seen.Add(r)) continue;
                if (r is not (MeshRenderer or SkinnedMeshRenderer) || r.lightProbeUsage == LightProbeUsage.CustomProvided) continue;
                // (a shadow's stand-in mesh is lit by nothing)
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                // (merged furniture is taken when it lies in one room: one light for it all; the house's merged shell spans
                // rooms and is left with the ambient light)
                var box = r.bounds;
                if ((box.extents.x > Small || box.extents.z > Small) && !InOneRoom(box)) continue;
                r.GetSharedMaterials(s_Materials);
                // Only what is on the stock shader through and through (scans, robots, players, items). A renderer with a
                // property block is drawn on its own, outside the pipeline's batches: taking every renderer with one stock
                // material among its own — a room's merged furniture has a screen or a bare part — put a block on
                // nearly everything drawn, and the frame's draw calls went from 400 to 3600–7900 (2026-12-11: the
                // hospital's views 13 → 30–40 ms). Such a part keeps the ambient light alone.
                bool lit = s_Materials.Count > 0;
                foreach (var m in s_Materials)
                    if (m == null || m.shader == null || !Lit(m.shader) || m.renderQueue >= (int)RenderQueue.Transparent) { lit = false; break; } // (glass shows no bounce worth its draw call)
                if (!lit) continue;
                s_Things.Add((r, r.lightProbeUsage, !r.HasPropertyBlock()));
                r.lightProbeUsage = LightProbeUsage.CustomProvided;
            }
            s_Materials.Clear();
        }

        static bool InOneRoom(Bounds box)
        {
            var plan = ActiveLevel.Layout?.Plan;
            if (plan == null) return false;
            int floor = Mathf.FloorToInt(box.center.y / LevelMetrics.FloorHeight);
            if (floor < 0 || floor >= plan.Floors) return false;
            int room = plan.SpaceAt(floor, new Vector2(box.center.x, box.center.z));
            if (room < 0) return false;
            float x = box.extents.x * 0.7f, z = box.extents.z * 0.7f;
            for (int i = 0; i < 4; i++)
                if (plan.SpaceAt(floor, new Vector2(box.center.x + (i % 2 == 0 ? -x : x), box.center.z + (i < 2 ? -z : z))) != room) return false;
            return true;
        }

        /// <summary>It still wears a stock lit material (its first: a look every tick has to be cheap).</summary>
        static bool Stock(Renderer r)
        {
            var m = r.sharedMaterial;
            return m != null && m.shader != null && Lit(m.shader);
        }

        /// <summary>The stock lit shaders: they read spherical harmonics (ours, Stealth/Surface, reads the probes itself).</summary>
        static bool Lit(Shader shader)
        {
            if (s_Lit.TryGetValue(shader, out bool lit)) return lit;
            return s_Lit[shader] = shader.name is "Universal Render Pipeline/Lit" or "Universal Render Pipeline/Simple Lit" or "Universal Render Pipeline/Complex Lit";
        }
    }
}
