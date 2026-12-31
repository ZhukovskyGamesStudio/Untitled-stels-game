using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// A map of the house's furniture seen from straight above, a layer a storey: how high each spot's furniture reaches
    /// over the floor and where its underside is. The surface shader walks it from a surface up towards
    /// the ceiling: what the furniture hides of it is taken off the room's bounced light there (SurfaceLighting.hlsl,
    /// StealthFurnitureSky). Drawn once
    /// the house's furniture has settled, on every peer; the picture only — robots see by <see cref="LightSource"/>.
    /// What moves (robots, players, doors, loot) is not in it.
    /// </summary>
    public static class FurnitureHeights
    {
        /// <summary>Furniture is kept up to this height over its storey's floor (what hangs at the ceiling shades nothing below).</summary>
        public const float Tallest = 2.3f;
        /// <summary>The map's detail: a chair's leg is about a texel.</summary>
        public const float TexelsPerMetre = 20f;
        /// <summary>The longest side of the map in texels (a bigger house gets coarser texels).</summary>
        public const int MaxSide = 2048;

        static readonly int MapId = Shader.PropertyToID("_RoomHeights"), GridId = Shader.PropertyToID("_RoomHeightGrid"),
            ScaleId = Shader.PropertyToID("_RoomHeightScale"), BakeMapId = Shader.PropertyToID("_HeightBakeMap"),
            BakeStoreyId = Shader.PropertyToID("_HeightBakeStorey");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Map = default;
            s_Material = default;
            s_Draws.Clear();
        }

        static RenderTexture s_Map;
        static Material s_Material;
        static readonly List<(Mesh mesh, Matrix4x4 matrix, float low, float high)> s_Draws = new();

        /// <summary>The map's size in texels and how many metres a texel is, for a house of this size (pure).</summary>
        public static (int width, int height, float texel) Size(float sizeX, float sizeZ)
        {
            float texel = Mathf.Max(1f / TexelsPerMetre, Mathf.Max(sizeX, sizeZ) / MaxSide);
            return (Mathf.Max(1, Mathf.CeilToInt(sizeX / texel)), Mathf.Max(1, Mathf.CeilToInt(sizeZ / texel)), texel);
        }

        /// <summary>The last map drawn: its size, its storeys and how many meshes went into it (look tools).</summary>
        public static string Describe => s_Map == null ? "no furniture map" : $"furniture map {s_Map.width} x {s_Map.height} x {s_Map.volumeDepth}, {s_Draws.Count} meshes";

        /// <summary>
        /// Draws the map of <paramref name="props"/> (the house's furniture; lamps are left out as the room's probes leave
        /// them) over the plan from <paramref name="origin"/> (world x, z) and hands it to the shaders, by the frame's budget (<see cref="FrameBudget"/>).
        /// </summary>
        public static IEnumerable<bool> Bake(IEnumerable<GameObject> props, Vector2 origin, float sizeX, float sizeZ, int floors)
        {
            // (a look tool or a test outside play has no use for it, and a machine without a graphics device cannot draw it)
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || floors < 1 || sizeX <= 0f || sizeZ <= 0f) { Clear(); yield break; }
            if (s_Material == null)
            {
                var shader = Resources.Load<Shader>("Lighting/HeightBake");
                if (shader == null) { Clear(); yield break; }
                s_Material = new Material(shader) { name = "Furniture heights", hideFlags = HideFlags.HideAndDontSave };
            }
            var (width, height, texel) = Size(sizeX, sizeZ);
            if (s_Map == null || s_Map.width != width || s_Map.height != height || s_Map.volumeDepth != floors)
            {
                Release();
                var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 0)
                {
                    dimension = TextureDimension.Tex2DArray, volumeDepth = floors, useMipMap = true, autoGenerateMips = false, sRGB = false, msaaSamples = 1,
                };
                s_Map = new RenderTexture(desc) { name = "Furniture heights", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                s_Map.Create();
            }

            s_Draws.Clear();
            foreach (var prop in props)
            {
                if (FrameBudget.Over) yield return true;
                if (prop == null || !prop.activeInHierarchy || !Shades(prop)) continue;
                foreach (var filter in prop.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = filter.sharedMesh;
                    // (a part hidden for good is disabled; one merged into its room's mesh only stops drawing itself, and is still there)
                    if (mesh == null || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                    var material = renderer.sharedMaterial;
                    if (material != null && material.renderQueue >= (int)RenderQueue.Transparent) continue; // (glass)
                    var box = renderer.bounds;
                    s_Draws.Add((mesh, filter.transform.localToWorldMatrix, box.min.y, box.max.y));
                }
            }

            for (int f = 0; f < floors; f++)
            {
                if (FrameBudget.Over) yield return true;
                using var cmd = new CommandBuffer { name = "Furniture heights" };
                cmd.SetGlobalVector(BakeMapId, new Vector4(origin.x, origin.y, 1f / (width * texel), 1f / (height * texel)));
                float floor = f * LevelMetrics.FloorHeight;
                cmd.SetRenderTarget(s_Map, 0, CubemapFace.Unknown, f);
                cmd.ClearRenderTarget(false, true, Color.clear);
                cmd.SetGlobalVector(BakeStoreyId, new Vector4(floor, 1f / Tallest, 0f, 0f));
                foreach (var (mesh, matrix, low, high) in s_Draws)
                {
                    if (mesh == null || high < floor - 0.02f || low > floor + Tallest) continue;
                    for (int s = 0; s < mesh.subMeshCount; s++) cmd.DrawMesh(mesh, matrix, s_Material, s, 0);
                }
                var active = RenderTexture.active;
                Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture.active = active;
            }
            s_Map.GenerateMips();

            Shader.SetGlobalTexture(MapId, s_Map);
            Shader.SetGlobalVector(GridId, new Vector4(origin.x, origin.y, 1f / (width * texel), 1f / (height * texel)));
            Shader.SetGlobalVector(ScaleId, new Vector4(Tallest, LevelMetrics.FloorHeight, texel, floors));
        }

        /// <summary>
        /// Whether a piece of furniture is drawn into the map: all but lamps (a ceiling fixture would hide its own light; a
        /// desk lamp is a light of its own). The rule the room's probes read furniture by (RoomGIField.ReadSurfaces).
        /// </summary>
        public static bool Shades(GameObject prop)
        {
            if (prop.GetComponentInChildren<RoomLight>(true) != null) return false;
            return prop.GetComponentInChildren<Light>(true) == null || prop.GetComponentInChildren<EquipmentLight>(true) != null;
        }

        /// <summary>No house: the shaders read no map.</summary>
        public static void Clear()
        {
            Shader.SetGlobalVector(ScaleId, Vector4.zero);
            Release();
            s_Draws.Clear();
        }

        static void Release()
        {
            if (s_Map == null) return;
            s_Map.Release();
            Object.Destroy(s_Map);
            s_Map = null;
        }
    }
}
