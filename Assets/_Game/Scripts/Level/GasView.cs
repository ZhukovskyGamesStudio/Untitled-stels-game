using Stealth.Configs;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How the gas outside the house looks (visual only: the gas damage, GasExposure, still hurts wherever it did).
    /// The gas is a field in the world, drawn by the gas pass (Art/Shaders/GasFog.shader, before post-processing): none at
    /// the outer walls, thickening linearly to full <see cref="StyleWorld.GasClear"/> metres from the nearest of them (<see cref="OpenAir"/>:
    /// between the wings, in the yards and on the roof terraces as on the street), a layer over the ground
    /// that thins out with height — so the sky panorama (<see cref="StyleWorld.Sky"/>) shows above it, through doors and
    /// windows (real holes with glass, WallBuilder.Wall). The same density in C# is here for the tests.
    /// </summary>
    public static class GasView
    {
        static readonly int On = Shader.PropertyToID("_GasOn");
        static readonly int Box = Shader.PropertyToID("_GasBox");
        static readonly int Params = Shader.PropertyToID("_GasParams");
        static readonly int Colour = Shader.PropertyToID("_GasColor");
        static readonly int SkyTex = Shader.PropertyToID("_GasSky");
        static readonly int SkyParams = Shader.PropertyToID("_GasSkyParams");

        static readonly int Far = Shader.PropertyToID("_GasFar");
        static readonly int FarMap = Shader.PropertyToID("_GasFarMap");
        static readonly int FarFloors = Shader.PropertyToID("_GasFarFloors");
        static readonly int PocketAreas = Shader.PropertyToID("_GasPockets");
        static readonly int PocketFloors = Shader.PropertyToID("_GasPocketFrom");

        /// <summary>The house's bounding box: centre and half size on the ground (x, z); in it only the pockets (<see cref="OpenAir.Pockets"/>) hold gas.</summary>
        internal static Vector4 BoxOf(LevelLayout l)
        {
            var b = l.BuildingBounds;
            return new Vector4(b.center.x, b.center.z, b.extents.x, b.extents.z);
        }

        /// <summary>Gas density at a point (per metre; pure): the same formula as GasCommon.hlsl.</summary>
        public static float Density(Vector3 p, OpenAir air, StyleWorld w, float groundY = 0f)
        {
            float ramp = Mathf.Clamp01(air.FarAt(p) / Mathf.Clamp(w.GasClear, 0.01f, OpenAir.Reach));
            if (p.y < groundY + LevelLayout.Underground) return 0f; // underground: the basement's tunnels, the sewer
            float above = Mathf.Max(p.y - groundY - w.GasLayer, 0f);
            return w.GasDensity * ramp * Mathf.Exp(-above / Mathf.Max(w.GasFalloff, 0.01f));
        }

        /// <summary>The gas and the sky around this house, for this frame; <paramref name="cameraInside"/>: windows show the outside.</summary>
        public static void Show(LevelLayout l, StyleWorld w, bool cameraInside)
        {
            var air = l.OpenAir;
            if (air == null)
            {
                Hide();
                return;
            }
            SetPass(true);
            SetOn(1);
            Measure(air);
            // called every frame: a global is written only when its value is new (each one written afresh after a reset)
            SetVector(Box, BoxOf(l), ref s_Box);
            SetVector(Params, new Vector4(w.GasDensity, Mathf.Clamp(w.GasClear, 0.01f, OpenAir.Reach), w.GasLayer, w.GasFalloff), ref s_Params);
            var c = w.GasFog;
            SetVector(Colour, new Vector4(c.r, c.g, c.b, l.BuildingBounds.min.y), ref s_Colour);
            if (w.Sky != null && w.Sky != s_Sky)
            {
                Shader.SetGlobalTexture(SkyTex, w.Sky);
                s_Sky = w.Sky;
            }
            SetVector(SkyParams, new Vector4(w.Sky != null ? w.SkyExposure : 0f, cameraInside ? 1f : 0f, w.SkyDistance, 0f), ref s_SkyParams);
        }

        /// <summary>The house's open air on the card: again only for another house.</summary>
        static void Measure(OpenAir air)
        {
            if (s_Air == air && s_Far != null) return;
            s_Air = air;
            if (s_Far != null) Object.Destroy(s_Far);
            s_Far = new Texture3D(air.NX, air.Floors, air.NZ, TextureFormat.R8, false)
            {
                name = "Gas distance", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            s_Far.SetPixelData(air.Far, 0);
            s_Far.Apply(false, true);
            Shader.SetGlobalTexture(Far, s_Far);
            Shader.SetGlobalVector(FarMap, new Vector4(air.Origin.x, air.Origin.y, 1f / (air.NX * HousePlan.Res), 1f / (air.NZ * HousePlan.Res)));
            Shader.SetGlobalVector(FarFloors, new Vector4(air.Floors, LevelMetrics.FloorHeight, OpenAir.UnderFloor, OpenAir.Reach));
            var areas = new Vector4[OpenAir.MaxPockets]; // (the whole array each time: its size is fixed at the first setting)
            var from = new float[OpenAir.MaxPockets];
            for (int i = 0; i < areas.Length; i++)
            {
                // (an unused place: from a height no ray reaches)
                bool used = i < air.Pockets.Count;
                var a = used ? air.Pockets[i].Area : default;
                areas[i] = new Vector4(a.xMin, a.yMin, a.xMax, a.yMax);
                from[i] = used ? Mathf.Max(air.Pockets[i].From, -1e6f) : 1e6f;
            }
            Shader.SetGlobalVectorArray(PocketAreas, areas);
            Shader.SetGlobalFloatArray(PocketFloors, from);
        }

        static void SetOn(int on)
        {
            if (s_On == on) return;
            s_On = on;
            Shader.SetGlobalFloat(On, on);
        }

        static void SetVector(int id, Vector4 value, ref Vector4? last)
        {
            if (last is { } was && was.Equals(value)) return; // (Equals: exact, == is approximate)
            last = value;
            Shader.SetGlobalVector(id, value);
        }

        /// <summary>No house (the menu, the sewer): no gas and no sky — the pass is switched off (it would only copy the image).</summary>
        public static void Hide()
        {
            SetOn(0);
            SetPass(false);
        }

        // what the globals were last set to (-1 / null: not yet this Play)
        static int s_On = -1;
        static Vector4? s_Box, s_Params, s_Colour, s_SkyParams;
        static Cubemap s_Sky;
        static OpenAir s_Air;
        static Texture3D s_Far;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            s_On = -1;
            s_Box = s_Params = s_Colour = s_SkyParams = null;
            s_Sky = null;
            s_Air = null;
            if (s_Far != null) Object.DestroyImmediate(s_Far);
            s_Far = null;
        }

        /// <summary>The renderer's "GasFog" feature on or off: off, the frame skips its full-screen pass and its copy of the image (with _GasOn 0 it drew the image unchanged).</summary>
        static void SetPass(bool on) => PassSwitch.Set("GasFog", on);
    }
}
