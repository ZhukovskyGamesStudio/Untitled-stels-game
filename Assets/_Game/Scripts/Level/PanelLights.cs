using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The ceiling panels as rectangles for the picture (Stealth/Surface, SurfaceLighting.hlsl): the lamps nearest to the
    /// camera, each its light's position and its two diffusers, in a shader array — a surface that a panel lamp lights
    /// finds it there and draws the highlight the shape of the panels. Also hands the shader its table (Resources/Lighting/LtcGgx).
    /// Ticked by <see cref="LightBudget"/> and cleared when its house goes; the picture only (robots read
    /// <see cref="LightSource"/>). The lighting itself is switched by the shader's _StealthBrdf / _StealthArea, which this
    /// class does not set.
    /// </summary>
    public static class PanelLights
    {
        /// <summary>How many lamps the shader holds (STEALTH_MAX_PANELS).</summary>
        public const int Max = 16;
        /// <summary>How many vectors a lamp takes in the array.</summary>
        public const int Stride = 5;
        /// <summary>
        /// The ceiling_lamp model's diffuser (Tools/Blender/generate_models.py; PanelLightsTests holds them to the prefab):
        /// half of its width (x) and depth (z), its face under the fixture's origin; the two panels' middles, along z.
        /// </summary>
        public const float HalfWidth = 0.58f, HalfDepth = 0.28f, FaceDrop = 0.08f, PanelOffset = 0.32f;

        static readonly int PanelsId = Shader.PropertyToID("_StealthPanels"), CountId = Shader.PropertyToID("_StealthPanelCount"),
            LtcId = Shader.PropertyToID("_StealthLtc");
        static readonly Vector4[] s_Data = new Vector4[Max * Stride];
        static readonly System.Collections.Generic.List<(float distance, RoomLight lamp)> s_Near = new();
        static Texture2D s_Ltc;
        static bool s_Bound;

        /// <summary>Writes the nearest panel lamps that are drawn to the shader (a few times a second: lamps do not move).</summary>
        public static void Tick(Vector3 eye)
        {
            if (!s_Bound)
            {
                s_Bound = true;
                s_Ltc = Resources.Load<Texture2D>("Lighting/LtcGgx");
                if (s_Ltc != null) Shader.SetGlobalTexture(LtcId, s_Ltc);
            }
            s_Near.Clear();
            foreach (var lamp in RoomLight.All)
            {
                // (a lamp the light budget hides has no culling mask and never reaches the shader's loop: it would only
                // take a place. A lamp that is switched off is kept — when it comes on, its highlight is a rectangle from
                // the first frame, not a round one until the next tick)
                if (lamp == null || lamp.Lamp == null || lamp.Lamp.cullingMask == 0 || lamp.Panels == null || lamp.Panels.Length != 2) continue;
                s_Near.Add(((lamp.Lamp.transform.position - eye).sqrMagnitude, lamp));
            }
            s_Near.Sort((a, b) => a.distance.CompareTo(b.distance));
            int n = Mathf.Min(s_Near.Count, Max);
            for (int k = 0; k < n; k++) Pack(s_Data, k, s_Near[k].lamp.transform.localToWorldMatrix, s_Near[k].lamp.Lamp.transform.position);
            Shader.SetGlobalVectorArray(PanelsId, s_Data);
            Shader.SetGlobalFloat(CountId, s_Ltc != null ? n : 0);
        }

        /// <summary>No lamps (the house is gone): a picture made later — another house, an editor tool — finds none of this one's.</summary>
        public static void Clear()
        {
            s_Near.Clear();
            Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>
        /// Lamp k of the array: its light's position (w 1), the two panels' middles (w: the facing's x, y), half of a
        /// panel's width (w: the facing's z) and of its depth — in the world, wound so that the rectangles face where
        /// the light goes (down from the fixture), however the fixture is turned or mirrored.
        /// </summary>
        public static void Pack(Vector4[] into, int k, Matrix4x4 fixture, Vector3 light)
        {
            Vector3 facing = -fixture.MultiplyVector(Vector3.up).normalized;
            Vector3 hx = fixture.MultiplyVector(new Vector3(HalfWidth, 0f, 0f));
            Vector3 hy = fixture.MultiplyVector(new Vector3(0f, 0f, HalfDepth));
            if (Vector3.Dot(Vector3.Cross(hx, hy), facing) < 0f) hx = -hx;
            Vector3 a = fixture.MultiplyPoint3x4(new Vector3(0f, -FaceDrop, -PanelOffset));
            Vector3 b = fixture.MultiplyPoint3x4(new Vector3(0f, -FaceDrop, PanelOffset));
            into[k * Stride] = new Vector4(light.x, light.y, light.z, 1f);
            into[k * Stride + 1] = new Vector4(a.x, a.y, a.z, facing.x);
            into[k * Stride + 2] = new Vector4(b.x, b.y, b.z, facing.y);
            into[k * Stride + 3] = new Vector4(hx.x, hx.y, hx.z, facing.z);
            into[k * Stride + 4] = new Vector4(hy.x, hy.y, hy.z, 0f);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Ltc = default;
            s_Bound = default;
        }
    }
}
