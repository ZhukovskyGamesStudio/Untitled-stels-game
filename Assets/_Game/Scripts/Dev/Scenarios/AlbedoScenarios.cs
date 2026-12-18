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
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WalkRecordScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): AlbedoScenario.
    /// </summary>
    public sealed class AlbedoScenarios : DevScenarioSet
    {
        internal AlbedoScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "albedo" (experiment 2026-12-08): are the materials' colours what makes the picture look cheap? In
        /// every view, the materials in sight are measured (its base colour times its texture's average, the share
        /// of the view's surface it covers); then the views of <see cref="PictureVariants"/>: as now; the colours' chroma
        /// halved (the same brightness); brought into the range real surfaces have; both; both with the lamp colours and the solved bounce;
        /// only the floors at a used vinyl's brightness. Rendering only; everything is put back.
        /// </summary>
        internal IEnumerator AlbedoScenario()
        {
            return Auto.Gi.PictureVariants("albedo", null, 2.5f, new List<(string, Func<Action>)>
            {
                ("a_now", () => { LogAlbedoInView("albedo"); return null; }),
                ("b_desat", () => Recolor(chroma: 0.5f, real: false)),
                ("c_range", () => Recolor(chroma: 1f, real: true)),
                ("d_both", () => Recolor(chroma: 0.5f, real: true)),
                ("e_both_lamps_gi", () => Both(Recolor(chroma: 0.5f, real: true), LampsByKind(), Bounce(0f, 1f))),
                ("f_floors_035", () => FloorsAt(0.35f)),
            });
        }

        internal static readonly Dictionary<Texture, Color> s_TexAverage = new();

        /// <summary>A texture's average colour, linear (sampled through a small render target: the player's textures are not readable).</summary>
        internal static Color AverageOf(Texture tex)
        {
            if (tex == null) return Color.white;
            if (s_TexAverage.TryGetValue(tex, out var c)) return c;
            const int size = 64;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active; // (before the blit: it leaves rt active)
            Graphics.Blit(tex, rt);
            var read = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
            RenderTexture.active = rt;
            read.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            read.Apply();
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = read.GetPixels();
            Object.Destroy(read);
            c = Color.black;
            foreach (var p in px) c += p;
            c /= px.Length;
            c.a = 1f;
            return s_TexAverage[tex] = c;
        }

        /// <summary>A material's surface colour as the lighting gets it, linear: base colour times the texture's average.</summary>
        internal static Color AlbedoOf(Material m)
        {
            var baseColor = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").linear : Color.white;
            var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            return baseColor * AverageOf(tex);
        }

        internal static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>Materials that light or print (screens, signs, labels, glass): their colour is a picture, not paint.</summary>
        internal static bool IsPicture(Material m) =>
            m.IsKeywordEnabled("_EMISSION") || m.renderQueue >= 3000
            || new[] { "Screen", "Glow", "Lit", "Print", "Label", "Cover", "Sign", "Glass", "Window", "Exit", "Sky", "Eye" }.Any(w => m.name.Contains(w));

        internal static readonly Dictionary<Mesh, float[]> s_SubmeshArea = new();

        /// <summary>The area of each submesh in the mesh's own units (null when the mesh cannot be read).</summary>
        internal static float[] AreasOf(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable) return null;
            if (s_SubmeshArea.TryGetValue(mesh, out var a)) return a;
            var v = mesh.vertices;
            a = new float[mesh.subMeshCount];
            for (int s = 0; s < a.Length; s++)
            {
                var t = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < t.Length; i += 3) a[s] += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude * 0.5f;
            }
            return s_SubmeshArea[mesh] = a;
        }

        /// <summary>
        /// Every material in the eye's view within 15 m, once: its surface colour (sRGB, linear brightness, saturation) and the
        /// surface it covers (m², from the mesh where it can be read, else the renderer's box), largest first; then the totals.
        /// </summary>
        internal void LogAlbedoInView(string tag)
        {
            var cam = Me != null ? Me.Camera : null;
            if (cam == null) { Log($"{tag}: no camera"); return; }
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var eye = cam.transform.position;
            var area = new Dictionary<Material, float>();
            int unread = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    || (r.bounds.ClosestPoint(eye) - eye).sqrMagnitude > 15f * 15f || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                var root = r.transform.root.name;
                if (root.StartsWith("City") || root.StartsWith("Outside")) continue; // (the town around: its big meshes swamp the room)
                var mats = r.sharedMaterials;
                var mesh = r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                var areas = AreasOf(mesh);
                var scale = r.transform.lossyScale;
                float k = Mathf.Abs(scale.x * scale.y * scale.z);
                k = Mathf.Pow(Mathf.Max(k, 1e-6f), 2f / 3f); // (an area grows with the scale squared)
                var e = r.bounds.size;
                float box = 2f * (e.x * e.y + e.y * e.z + e.z * e.x);
                for (int s = 0; s < mats.Length; s++)
                {
                    var m = mats[s];
                    if (m == null) continue;
                    if (m.name.StartsWith("ShadowCaster")) continue;
                    if (areas == null) unread++;
                    float a = areas != null && s < areas.Length ? areas[s] * k : Mathf.Min(box, 40f) / mats.Length;
                    area[m] = area.TryGetValue(m, out var was) ? was + a : a;
                }
            }
            float total = area.Values.Sum(), paint = 0f, sumY = 0f, sumS = 0f;
            int bright = 0, dark = 0;
            foreach (var (m, a) in area.OrderByDescending(p => p.Value))
            {
                var c = AlbedoOf(m);
                var g = c.gamma;
                Color.RGBToHSV(g, out _, out float sat, out _);
                float y = Luma(c);
                bool pic = IsPicture(m);
                if (!pic) { paint += a; sumY += y * a; sumS += sat * a; if (y > 0.8f) bright++; if (y < 0.03f) dark++; }
                if (a / total > 0.004f)
                    Log($"{tag}: material {m.name} | {m.shader.name} | {a / total * 100f:0.0}% | sRGB {g.r:0.00} {g.g:0.00} {g.b:0.00} | Y {y:0.000} | sat {sat:0.00}{(pic ? " | picture" : "")}");
            }
            Log($"{tag}: {area.Count} materials ({unread} parts of meshes that cannot be read: their area is a share of their box); painted share {paint / Mathf.Max(total, 1e-6f) * 100f:0}%, mean Y {sumY / Mathf.Max(paint, 1e-6f):0.000}, mean sat {sumS / Mathf.Max(paint, 1e-6f):0.00}; above 0.8: {bright}, below 0.03: {dark}");
        }

        /// <summary>Every floor material (by name) at this linear brightness, its colour kept. Gives back the old colours.</summary>
        internal static Action FloorsAt(float y)
        {
            var old = new Dictionary<Material, Color>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || !m.HasProperty("_BaseColor") || !m.name.Contains("Floor") || m.name.Contains("Lamp")) continue;
                    float now = Luma(AlbedoOf(m));
                    if (now < 1e-4f) continue;
                    var baseColor = m.GetColor("_BaseColor");
                    var g = (baseColor.linear * (y / now)).gamma;
                    old[m] = baseColor;
                    m.SetColor("_BaseColor", new Color(g.r, g.g, g.b, baseColor.a));
                    Debug.Log($"[AUTOTEST albedo] floor {m.name}: Y {now:0.000} -> {y:0.000}");
                }
            return () => { foreach (var (m, c) in old) if (m != null) m.SetColor("_BaseColor", c); };
        }

        /// <summary>
        /// Every painted material's surface colour changed through its base colour: chroma scaled (brightness kept), and,
        /// with <paramref name="real"/>, the brightness brought into what real surfaces reflect (0.03…0.80 linear, the
        /// pale end eased down: white paint is ~0.8, a "white" wall in a used building ~0.6). Gives back the old colours.
        /// </summary>
        internal static Action Recolor(float chroma, bool real)
        {
            var old = new Dictionary<Material, Color>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || old.ContainsKey(m) || !m.HasProperty("_BaseColor") || IsPicture(m)) continue;
                    var baseColor = m.GetColor("_BaseColor");
                    var tex = AverageOf(m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null);
                    var c = baseColor.linear * tex;
                    float y = Luma(c);
                    if (y < 1e-4f) continue;
                    // (a texture with a channel near zero cannot be greyed through the base colour: it would multiply its noise)
                    var want = Mathf.Min(tex.r, Mathf.Min(tex.g, tex.b)) < 0.02f ? c : Color.Lerp(new Color(y, y, y), c, chroma);
                    if (real)
                    {
                        float to = Mathf.Clamp(y > 0.5f ? 0.5f + (y - 0.5f) * 0.5f : y, 0.03f, 0.8f);
                        want *= to / y;
                    }
                    var lin = new Color(want.r / Mathf.Max(tex.r, 1e-3f), want.g / Mathf.Max(tex.g, 1e-3f), want.b / Mathf.Max(tex.b, 1e-3f), 1f);
                    old[m] = baseColor;
                    var g = lin.gamma;
                    m.SetColor("_BaseColor", new Color(g.r, g.g, g.b, baseColor.a));
                }
            Debug.Log($"[AUTOTEST albedo] recoloured {old.Count} materials (chroma ×{chroma}, real {real})");
            return () => { foreach (var (m, c) in old) if (m != null) m.SetColor("_BaseColor", c); };
        }
    }
}
