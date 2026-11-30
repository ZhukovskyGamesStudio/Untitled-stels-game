using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Stealth.Level
{
    /// <summary>
    /// Keeps the shadow atlas from overflowing (on the LevelRoot prefab, every peer, rendering only). Every lamp casts
    /// shadows — that is what keeps light inside its room — but the atlas holds only so many shadow maps; when URP has to
    /// squeeze in more it lowers their resolution, and with dozens of lamps in view the player has crashed right then.
    /// So only the lamps nearest to the camera that fit the atlas are drawn; the rest are hidden (culling mask 0) until the
    /// camera comes close. Gameplay is untouched: robots read the light through <see cref="LightSource"/>, not the renderer.
    /// </summary>
    public class LightBudget : MonoBehaviour
    {
        /// <summary>
        /// Shadows drawn at once, in units of one 1024² map: as many lamps as before the sharp maps (11, about seven room
        /// lamps at 512²) plus the two sharp ones' extra. Every shadowed lamp renders its six faces every frame — at 44 the
        /// shadows alone took 15–30 ms a frame (scenario "spikes"). The atlas (8192², the pipeline asset) has room to spare.
        /// </summary>
        public const float Budget = 20f;

        /// <summary>
        /// How many of the room lamps nearest to the camera get sharp shadow maps (1024², <see cref="SharpCost"/> medium
        /// ones): at 512² the shadow of a handle or a label on a cabinet's front smeared into horizontal bands; up close it
        /// is clean. Rendering only.
        /// </summary>
        public const int SharpLamps = 2;

        /// <summary>A sharp map (1024²) is four medium ones (512²).</summary>
        public const float SharpCost = 4f;

        struct Entry
        {
            public Light Light;
            public LightShadows Shadows;
            public int Mask;
            public float Cost;
            public UniversalAdditionalLightData Data;
            /// <summary>A room lamp on medium maps of its own: it may be given sharp ones while it is among the nearest.</summary>
            public bool Sharpable;
        }

        readonly List<Entry> m_Lights = new();
        readonly HashSet<Light> m_Known = new();
        readonly List<(float distance, int index)> m_Order = new();
        float m_NextScan, m_NextSort;

        /// <summary>
        /// Shadow atlas cost of a light (pure): a point light renders six maps; room-sized lights use medium maps (512²),
        /// small lamps and status lights (range under 4 m) low ones (256²) — the asset builder sets the tiers to match.
        /// </summary>
        public static float Cost(LightType type, float range)
        {
            float map = range >= 4f ? 0.25f : 0.0625f;
            return type == LightType.Point ? 6f * map : map;
        }

        /// <summary>The same for a light whose own shadow map is bigger than its kind's (the local player's flashlight: a whole 1024² one).</summary>
        static float CostOf(Light l) =>
            l.type != LightType.Point && l.TryGetComponent<UniversalAdditionalLightData>(out var data) && !data.usePipelineSettings
            && data.additionalLightsShadowResolutionTier == UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh ? 1f : Cost(l.type, l.range);

        /// <summary>Which lights to draw, nearest first, while they fit the budget (pure).</summary>
        public static void Choose(IReadOnlyList<float> costsNearestFirst, float budget, bool[] into) =>
            Plan(costsNearestFirst, null, budget, 0, into, null);

        /// <summary>
        /// Which lights to draw, nearest first, while they fit the budget, and which of them get sharp maps (pure): the
        /// first <paramref name="sharp"/> that may (<paramref name="sharpable"/>), at <see cref="SharpCost"/> times their
        /// cost, as long as that fits — else they are drawn as they are.
        /// </summary>
        public static void Plan(IReadOnlyList<float> costsNearestFirst, IReadOnlyList<bool> sharpable, float budget, int sharp, bool[] on, bool[] sharpOut)
        {
            float used = 0f;
            int given = 0;
            for (int i = 0; i < costsNearestFirst.Count; i++)
            {
                float cost = costsNearestFirst[i];
                if (sharpOut != null) sharpOut[i] = false;
                if (sharpable != null && sharpOut != null && sharpable[i] && given < sharp && used + cost * SharpCost <= budget)
                {
                    on[i] = sharpOut[i] = true;
                    used += cost * SharpCost;
                    given++;
                    continue;
                }
                on[i] = used + cost <= budget;
                if (on[i]) used += cost;
            }
        }

        static readonly List<float> s_Costs = new();
        static readonly List<bool> s_Sharpable = new();
        bool[] m_Sharp = new bool[0];
        RoomFillField m_Fill;
        readonly RoomProbeField m_Probes = new();

        void OnDestroy()
        {
            m_Fill?.Dispose();
            PanelLights.Clear(); // (the next house, or an editor tool, finds none of this one's lamps in the shader)
        }
        bool[] m_On = new bool[0];

        /// <summary>Right after the level is built: the very first frame must not render every lamp with shadows.</summary>
        public void ApplyNow()
        {
            m_NextScan = 0f;
            m_NextSort = 0f;
            Update();
        }

        void Update()
        {
            LiveScreens.Tick(Time.time); // (the house's screens of static: this runs wherever a house stands)
            (m_Fill ??= new RoomFillField()).Tick(Time.time); // (and the soft light its lamps leave in their rooms)
            if (Time.time >= m_NextScan) Scan();
            var cam = PlayerController.Local != null && PlayerController.Local.Camera != null ? PlayerController.Local.Camera : Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            RoomCulling.Tick(eye, Time.time); // (the furniture of rooms the camera does not see into is not drawn)
            if (Time.time < m_NextSort) return;
            m_NextSort = Time.time + 0.2f;
            ContactShadows.Tick(eye); // (the lamps the picture's contact shadows walk towards)
            m_Probes.Tick(Time.time, eye); // (the rooms' reflections: one picture at a time, near the camera)
            m_Order.Clear();
            for (int i = 0; i < m_Lights.Count; i++)
                if (m_Lights[i].Light != null) m_Order.Add(((m_Lights[i].Light.transform.position - eye).sqrMagnitude, i));
            m_Order.Sort((a, b) => a.distance.CompareTo(b.distance));
            s_Costs.Clear();
            s_Sharpable.Clear();
            foreach (var (_, i) in m_Order) { s_Costs.Add(m_Lights[i].Cost); s_Sharpable.Add(m_Lights[i].Sharpable); }
            if (m_On.Length < s_Costs.Count) { m_On = new bool[s_Costs.Count * 2]; m_Sharp = new bool[s_Costs.Count * 2]; }
            Plan(s_Costs, s_Sharpable, Budget, SharpLamps, m_On, m_Sharp);
            for (int k = 0; k < m_Order.Count; k++)
            {
                var e = m_Lights[m_Order[k].index];
                bool on = m_On[k];
                var shadows = on ? e.Shadows : LightShadows.None;
                if (e.Light.shadows != shadows) e.Light.shadows = shadows;
                int mask = on ? e.Mask : 0;
                if (e.Light.cullingMask != mask) e.Light.cullingMask = mask;
                if (e.Sharpable && e.Data != null)
                {
                    int tier = m_Sharp[k] ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                    if (e.Data.additionalLightsShadowResolutionTier != tier) e.Data.additionalLightsShadowResolutionTier = tier;
                }
            }
            PanelLights.Tick(eye); // (the ceiling panels the picture draws as rectangles: those this pass has just left drawn)
        }

        /// <summary>Picks up lights that appeared (robots spawn, doors, lamps) — the ones that cast shadows.</summary>
        void Scan()
        {
            m_NextScan = Time.time + 1f;
            var known = m_Known; // (kept: a new set a second was garbage for nothing)
            known.Clear();
            for (int i = m_Lights.Count - 1; i >= 0; i--)
                if (m_Lights[i].Light == null) m_Lights.RemoveAt(i);
                else known.Add(m_Lights[i].Light);
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional || l.shadows == LightShadows.None || known.Contains(l)) continue;
                l.TryGetComponent<UniversalAdditionalLightData>(out var data);
                bool sharpable = l.type == LightType.Point && l.range >= 4f && data != null && !data.usePipelineSettings
                                 && data.additionalLightsShadowResolutionTier == UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                m_Lights.Add(new Entry { Light = l, Shadows = l.shadows, Mask = l.cullingMask, Cost = CostOf(l), Data = data, Sharpable = sharpable });
            }
        }
    }
}
