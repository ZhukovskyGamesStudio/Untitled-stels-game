using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Dev
{
    /// <summary>
    /// What of the things drawn into a still view ends with a pixel on screen, and how small its triangles are there (the
    /// autopilot's "seen" scenario): every solid thing is drawn once with its number as a colour, and the picture is counted.
    /// Things that are cut out or seen through are left out of the count and never switched off.
    /// </summary>
    public sealed class SeenThings
    {
        /// <summary>One drawn thing: its triangles and its pixels on screen.</summary>
        public readonly struct Thing
        {
            public readonly Renderer Renderer;
            public readonly long Triangles;
            public readonly int Pixels;
            public Thing(Renderer renderer, long triangles, int pixels) { Renderer = renderer; Triangles = triangles; Pixels = pixels; }
        }

        /// <summary>The picture could not be read back: nothing is known.</summary>
        public readonly bool Failed;

        const int SolidQueue = 2400; // (past it: cut out, then see-through)
        const float TinyPixels = 5f;

        public readonly List<Thing> All = new();
        public List<Thing> Hidden => All.Where(t => t.Pixels == 0).ToList();
        /// <summary>Seen, with fewer than five pixels a triangle.</summary>
        public List<Thing> Tiny => All.Where(t => t.Pixels > 0 && t.Pixels < t.Triangles * TinyPixels).ToList();
        public List<Thing> Seen => All.Where(t => t.Pixels > 0).ToList();

        static Material s_Material;
        static readonly int s_Who = Shader.PropertyToID("_SeenWho"), s_Cull = Shader.PropertyToID("_Cull");
        const int BothSides = 4, Triangles = 5, TrianglesBothSides = 6; // (the shader's last passes)
        static readonly int s_Draw = Shader.PropertyToID("_SeenDraw");

        /// <summary>How often the card shades a pixel for the triangles' sake: it works in squares of 2 × 2 pixels, once for every triangle in one (1: every square holds one triangle).</summary>
        public readonly float TimesShaded;

        /// <summary>The probe's shader as a material (pass 0 numbers things, the others draw them flat).</summary>
        static Material Probe => s_Material != null ? s_Material : s_Material = new Material(Resources.Load<Shader>("Lighting/SeenProbe"));

        public SeenThings(Camera eye, bool squares = false)
        {
            var frustum = GeometryUtility.CalculateFrustumPlanes(eye);
            var drawn = new List<(Renderer r, Mesh mesh, long tris)>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff || !r.isVisible || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                if ((eye.cullingMask & (1 << r.gameObject.layer)) == 0 || !GeometryUtility.TestPlanesAABB(frustum, r.bounds)) continue; // (isVisible: to a shadow map too)
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (mesh == null || r.sharedMaterials.Any(m => m == null || m.renderQueue > SolidQueue)) continue;
                long tris = 0;
                int lod = LevelOf(eye, r, mesh);
                for (int i = 0; i < mesh.subMeshCount; i++) tris += mesh.GetIndexCount(i, lod) / 3;
                drawn.Add((r, mesh, tris));
            }
            var target = RenderTexture.GetTemporary(new RenderTextureDescriptor(eye.pixelWidth, eye.pixelHeight, RenderTextureFormat.ARGB32, 32) { sRGB = false });
            target.filterMode = FilterMode.Point;
            void Draw(bool triangles)
            {
                var cmd = new CommandBuffer { name = "SeenThings" };
                cmd.SetRenderTarget(target);
                cmd.ClearRenderTarget(true, true, Color.clear);
                cmd.SetViewProjectionMatrices(eye.worldToCameraMatrix, eye.nonJitteredProjectionMatrix);
                int draws = 0;
                for (int k = 0; k < drawn.Count; k++)
                {
                    int id = k + 1;
                    cmd.SetGlobalVector(s_Who, new Vector4((id & 255) / 255f, ((id >> 8) & 255) / 255f, ((id >> 16) & 255) / 255f, 1f));
                    for (int i = 0; i < Mathf.Min(drawn[k].mesh.subMeshCount, drawn[k].r.sharedMaterials.Length); i++)
                    {
                        var own = drawn[k].r.sharedMaterials[i];
                        bool both = own.HasProperty(s_Cull) && own.GetFloat(s_Cull) == 0f;
                        cmd.SetGlobalFloat(s_Draw, draws++);
                        cmd.DrawRenderer(drawn[k].r, Probe, i, triangles ? (both ? TrianglesBothSides : Triangles) : both ? BothSides : 0);
                    }
                }
                Graphics.ExecuteCommandBuffer(cmd);
                cmd.Release();
            }
            Draw(false);
            var pixels = new int[drawn.Count + 1];
            var request = AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32);
            request.WaitForCompletion();
            Failed = request.hasError;
            if (!Failed)
                foreach (var c in request.GetData<Color32>())
                {
                    int id = c.r | (c.g << 8) | (c.b << 16);
                    if (id < pixels.Length) pixels[id]++;
                }
            if (squares && !Failed)
            {
                Draw(true);
                request = AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32);
                request.WaitForCompletion();
                if (!request.hasError) TimesShaded = Squares(request.GetData<Color32>(), target.width, target.height);
            }
            RenderTexture.ReleaseTemporary(target);
            for (int k = 0; k < drawn.Count; k++) All.Add(new Thing(drawn[k].r, drawn[k].tris, pixels[k + 1]));
        }

        /// <summary>The mean number of triangles in a square of 2 × 2 pixels, of those that hold any.</summary>
        static float Squares(Unity.Collections.NativeArray<Color32> ids, int width, int height)
        {
            long squares = 0, triangles = 0;
            var four = new int[4];
            for (int y = 0; y + 1 < height; y += 2)
                for (int x = 0; x + 1 < width; x += 2)
                {
                    int i = y * width + x, n = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = ids[i + (k & 1) + (k >> 1) * width];
                        if (c.a == 0) continue;
                        int id = c.r | (c.g << 8) | (c.b << 16);
                        bool had = false;
                        for (int j = 0; j < n; j++) had |= four[j] == id;
                        if (!had) four[n++] = id;
                    }
                    if (n == 0) continue;
                    squares++;
                    triangles += n;
                }
            return squares > 0 ? triangles / (float)squares : 0f;
        }

        /// <summary>The mesh level of detail the engine draws for the eye: the one the renderer is held at, else by its size on screen (the engine's own sum).</summary>
        static int LevelOf(Camera eye, Renderer r, Mesh mesh)
        {
            if (mesh.lodCount <= 1) return 0;
            if (r.forceMeshLod >= 0) return Mathf.Min(r.forceMeshLod, mesh.lodCount - 1);
            float across = Mathf.Max(r.bounds.size.magnitude, 1e-4f), distance = Vector3.Distance(eye.transform.position, r.bounds.center);
            float texel = QualitySettings.meshLodThreshold * 2f * Mathf.Tan(eye.fieldOfView * Mathf.Deg2Rad / 2f) / eye.pixelHeight;
            var curve = mesh.lodSelectionCurve;
            float level = Mathf.Max(Mathf.Log(Mathf.Max(distance * texel / across, 1e-9f), 2f) * curve.lodSlope + curve.lodBias, 0f) + r.meshLodSelectionBias;
            return Mathf.Clamp(Mathf.FloorToInt(level), 0, mesh.lodCount - 1);
        }

        /// <summary>The camera stops drawing these; what casts a shadow goes on casting it. Gives back how to undo it.</summary>
        public static Action Hide(List<Thing> things)
        {
            var was = things.Where(t => t.Renderer != null).Select(t => (r: t.Renderer, t.Renderer.shadowCastingMode, t.Renderer.enabled)).ToList();
            foreach (var (r, mode, _) in was)
                if (mode == ShadowCastingMode.Off) r.enabled = false;
                else r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            return () =>
            {
                foreach (var (r, mode, on) in was)
                    if (r != null) { r.shadowCastingMode = mode; r.enabled = on; }
            };
        }

        /// <summary>These drawn in one flat colour: the same geometry, no work a pixel.</summary>
        public static Action Flat(List<Thing> things)
        {
            var was = things.Where(t => t.Renderer != null).Select(t => (r: t.Renderer, t.Renderer.sharedMaterials)).ToList();
            foreach (var (r, own) in was) r.sharedMaterials = Enumerable.Repeat(Probe, own.Length).ToArray();
            return () => { foreach (var (r, own) in was) if (r != null) r.sharedMaterials = own; };
        }
    }
}
