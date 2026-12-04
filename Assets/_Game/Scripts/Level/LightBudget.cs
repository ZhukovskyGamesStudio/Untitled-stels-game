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
        /// Shadows drawn at once, in units of one 1024² map: the two sharp lamps (6 each) and three more at 512² — five
        /// shadowed room lamps, those of the rooms the camera sees first. Every shadowed lamp renders its six faces every
        /// frame — at 44 the shadows alone took 15–30 ms a frame (scenario "spikes"). 2026-11-30, scenario "bench" in a lit
        /// hospital at 1440p (-shadowbudget): at 20 (seven lamps, nearest first) 377 frames over 18 ms in its lit phases,
        /// at 17.5 — 200, at 16 (four) — 159; shots of corridors and big rooms (scenario "lamps") at 17.5 are those of 20,
        /// at 16 a lobby open to many rooms went dark. The atlas (8192², the pipeline asset) has room to spare.
        /// </summary>
        public const float Budget = 17.5f;

        /// <summary>
        /// How many of the room lamps nearest to the camera get sharp shadow maps (1024², <see cref="SharpCost"/> medium
        /// ones): at 512² the shadow of a handle or a label on a cabinet's front smeared into horizontal bands; up close it
        /// is clean. Rendering only.
        /// </summary>
        public const int SharpLamps = 2;

        /// <summary>
        /// Kept aside for small lights (a single low or medium map: robots' and cameras' status spots, desk lamps) beyond
        /// <see cref="Budget"/>: the room lamps would take it all, and a robot's spot past the fourth lamp went dark while
        /// robots still read its light. One face each — cheap to render.
        /// </summary>
        public const float SmallBudget = 1f;

        /// <summary>A light this cheap or cheaper draws from <see cref="SmallBudget"/> first.</summary>
        public const float SmallCost = 0.25f;

        /// <summary>A sharp map (1024²) is four medium ones (512²).</summary>
        public const float SharpCost = 4f;

        const int NotLooked = int.MinValue;

        struct Entry
        {
            public Light Light;
            public LightShadows Shadows;
            public int Mask;
            public float Cost;
            public UniversalAdditionalLightData Data;
            /// <summary>A room lamp on medium maps of its own: it may be given sharp ones while it is among the nearest.</summary>
            public bool Sharpable;
            /// <summary>The plan room the light was last found in, and where it stood then (a lamp does not move: found once).</summary>
            public int Room;
            public Vector3 RoomAt;
            /// <summary>Whether the last pass gave it shadows, and sharp maps (<see cref="Sticky"/>).</summary>
            public bool WasOn, WasSharp;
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
            && data.additionalLightsShadowResolutionTier == UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh ? 1f
            : Cost(l.type == LightType.Spot && l.spotAngle >= WideSpot ? LightType.Point : l.type, l.range);

        /// <summary>
        /// A spot this wide (degrees: the room lamp shining down, IlluminationSettings.RoomLampCone) costs as a point light:
        /// the shadow work is per caster its views see, not per map, and one wide view sees about as much as a point
        /// light's six together (2026-12-01, bench: counted by their one map each, ~30 lamps took shadows — 20–30 thousand
        /// casters, frames 19–28 ms against the point lamps' 12–15).
        /// </summary>
        public const float WideSpot = 120f;

        /// <summary>Which lights to draw, nearest first, while they fit the budget (pure).</summary>
        public static void Choose(IReadOnlyList<float> costsNearestFirst, float budget, bool[] into, float small = 0f) =>
            Plan(costsNearestFirst, null, budget, 0, into, null, small);

        /// <summary>
        /// Which lights to draw, nearest first, while they fit the budget, and which of them get sharp maps (pure): the
        /// first <paramref name="sharp"/> that may (<paramref name="sharpable"/>), at <see cref="SharpCost"/> times their
        /// cost, as long as that fits — else they are drawn as they are. Lights of <see cref="SmallCost"/> or less take
        /// <paramref name="small"/> first, then the budget.
        /// </summary>
        public static void Plan(IReadOnlyList<float> costsNearestFirst, IReadOnlyList<bool> sharpable, float budget, int sharp, bool[] on, bool[] sharpOut, float small = 0f)
        {
            float used = 0f, smallUsed = 0f;
            int given = 0;
            for (int i = 0; i < costsNearestFirst.Count; i++)
            {
                float cost = costsNearestFirst[i];
                if (sharpOut != null) sharpOut[i] = false;
                if (cost <= SmallCost && smallUsed + cost <= small)
                {
                    on[i] = true;
                    smallUsed += cost;
                    continue;
                }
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

        // A room probe's picture is a render of its own (RoomProbe, a face a frame), and the pipeline drew every shadowed
        // lamp's six shadow maps again for it: a face cost 13–20 ms instead of ~2, the long frames on entering new rooms
        // (scenario "spikes" with -perfoff). The probe's shadowDistance turns off only the sun's. So while a probe renders,
        // the lamps cast none — its picture is blurred, faint and of its own room — and get them back for the real camera.
        // And the lamps this budget hides (culling mask 0: too far from the camera) light the probe's picture if they reach
        // it — without shadows they cost the atlas nothing — so a probe can be taken anywhere in the house, not only near
        // the player (the whole house at load: RoomProbeField.Prime). The player's own view never sees them.
        readonly List<(Light light, LightShadows shadows, int mask)> m_Muted = new();

        // (after everything has moved this frame, before the cameras cull: doors and drawers into the shadow cache or out of it)
        void LateUpdate() => ShadowRests.Settle(Time.time);

        void OnEnable()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        void OnDisable()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= AfterCamera;
            Unmute();
            m_Probes.Stop();
        }

        void BeforeCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Reflection) return;
            Unmute(); // (a probe face never left unfinished: still, nothing is muted twice)
            // (no ambient occlusion in a probe's picture: URP's SSAO does not skip reflection cameras — each face drew the
            // whole view twice, a depth-normals prepass for it, in a 128-pixel blurred picture that cannot show it)
            var ssao = Ssao();
            if (ssao != null && ssao.isActive) { ssao.SetActive(false); m_SsaoMuted = true; }
            var eye = camera.transform.position;
            float sight = camera.farClipPlane;
            foreach (var e in m_Lights)
            {
                if (e.Light == null) continue;
                bool shadowed = e.Light.shadows != LightShadows.None;
                bool hidden = e.Light.cullingMask == 0 && e.Mask != 0 && RoomProbes.Reaches(e.Light.transform.position, e.Light.range, eye, sight);
                if (!shadowed && !hidden) continue;
                m_Muted.Add((e.Light, e.Light.shadows, e.Light.cullingMask));
                if (shadowed) e.Light.shadows = LightShadows.None;
                if (hidden) e.Light.cullingMask = e.Mask;
            }
        }

        void AfterCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType == CameraType.Reflection) Unmute();
        }

        bool m_SsaoMuted;
        static ScriptableRendererFeature s_Ssao;
        static bool s_SsaoLooked;

        /// <summary>The renderer's ambient-occlusion feature (URP's own), found once.</summary>
        static ScriptableRendererFeature Ssao()
        {
            if (s_SsaoLooked) return s_Ssao;
            s_SsaoLooked = true;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                foreach (var data in asset.rendererDataList)
                    if (data != null)
                        foreach (var f in data.rendererFeatures)
                            if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") return s_Ssao = f;
            return null;
        }

        void Unmute()
        {
            if (m_SsaoMuted) { m_SsaoMuted = false; Ssao()?.SetActive(true); }
            foreach (var (light, shadows, mask) in m_Muted)
                if (light != null)
                {
                    light.shadows = shadows;
                    light.cullingMask = mask;
                }
            m_Muted.Clear();
        }
        bool[] m_On = new bool[0];

        /// <summary>Added to the squared distance of a lamp whose room the camera does not see: after every seen one.</summary>
        const float Unseen = 1e6f;

        /// <summary>Below this share of the view a seen room counts as this much (a sliver through a doorway, a room
        /// still drawn a moment after it went out of sight): its lamps stay before every unseen room's, after the rest.</summary>
        public const float MinShare = 0.03f;
        /// <summary>The share a seen room on another floor counts as (the rays run on the eye's floor only): a landing seen up
        /// the stairs, its lamp still lighting the steps.</summary>
        public const float OtherFloorShare = 0.1f;

        /// <summary>
        /// A light's place in the budget's queue (pure, smaller first): its squared distance from the camera over the share
        /// of the eye's all-round view its room takes (<see cref="RoomCulling.ViewShare"/>; −1 — not known: distance alone).
        /// A big room seen whole through an open wall comes before a nearer one glimpsed through a door's edge, and the
        /// lamps behind the camera count as those in front (the view is all round: turning does not reshuffle the budget).
        /// The lamps of the room the camera stands in come before all others, those of rooms it cannot see after all others.
        /// </summary>
        public static float Rank(float distanceSq, bool roomSeen, bool cameraRoom, float share = -1f)
        {
            if (cameraRoom) return distanceSq - Unseen;
            if (share < 0f) return roomSeen ? distanceSq : distanceSq + Unseen;
            if (!roomSeen && share <= 0f) return distanceSq + Unseen;
            return distanceSq / Mathf.Max(share, MinShare);
        }

        /// <summary>A lamp that has shadows keeps them until a rival is this much nearer (squared distance ×, ≈ 16 % nearer).</summary>
        public const float StayOn = 0.7f;
        /// <summary>A lamp that has sharp maps keeps them until a rival is this much nearer (squared distance ×, ≈ 29 % nearer).</summary>
        public const float StaySharp = 0.5f;

        /// <summary>
        /// A lamp's squared distance as the queue weighs it (pure): shorter for one that has shadows, shorter still for one
        /// with sharp maps — walking past lamps the order no longer swaps at every step. Each swap draws a lamp's six faces
        /// anew (the shadow cache), and lamps passing the budget's edge back and forth were the lights going on and off and
        /// the long frames of scenario "spikes", 2026-12-04.
        /// </summary>
        public static float Sticky(float distanceSq, bool wasOn, bool wasSharp) =>
            distanceSq * (wasOn ? StayOn : 1f) * (wasSharp ? StaySharp : 1f);

        /// <summary>Right after the level is built: the very first frame must not render every lamp with shadows.</summary>
        public void ApplyNow()
        {
            m_NextScan = 0f;
            m_NextSort = 0f;
            m_Probes.Restart(); // (every room's picture, taken once now — RoomProbeField.Prime)
            Update();
        }

        void Update()
        {
            UnityEngine.Profiling.Profiler.BeginSample("LB.Screens");
            LiveScreens.Tick(Time.time); // (the house's screens of static: this runs wherever a house stands)
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("LB.Fill");
            (m_Fill ??= new RoomFillField()).Tick(Time.time); // (and the soft light its lamps leave in their rooms)
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("LB.Scan");
            if (Time.time >= m_NextScan) Scan();
            UnityEngine.Profiling.Profiler.EndSample();
            var cam = PlayerController.Local != null && PlayerController.Local.Camera != null ? PlayerController.Local.Camera : Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            UnityEngine.Profiling.Profiler.BeginSample("LB.RoomCulling");
            RoomCulling.Tick(eye, Time.time); // (the furniture of rooms the camera does not see into is not drawn)
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("LB.ProbesPrime");
            bool priming = m_Probes.Prime(Time.time, eye); // (the house's rooms, every frame, until each has a picture)
            UnityEngine.Profiling.Profiler.EndSample();
            if (Time.time < m_NextSort) return;
            m_NextSort = Time.time + 0.2f;
            ContactShadows.Tick(eye); // (the lamps the picture's contact shadows walk towards)
            if (!priming) m_Probes.Tick(Time.time, eye); // (the rooms' reflections: one picture at a time, near the camera)
            m_Order.Clear();
            // nearest first — but the lamps of rooms the camera sees before any other: at the budget's four lamps, the
            // nearest were often behind a wall (a hospital's narrow rooms) while the far lamps of the lounge the player
            // stood in went dark. A lamp of an unseen room lights nothing the camera shows, but what falls through a doorway.
            // and the lamps of the room the camera stands in before those: a waiting room that sees into a dozen rooms through
            // its doorways lost its own ceiling lamp to their nearer ones — dark around the player, lit a step later
            // (2026-12-04 play)
            var plan = ActiveLevel.Layout?.Plan;
            int eyeRoom = plan != null && eye.y > LevelLayout.Underground
                ? plan.RoomAt(new Vector3(eye.x, LevelLayout.FloorY(LevelLayout.FloorOf(eye.y)) + 0.3f, eye.z))?.Id ?? -1 : -1;
            int eyeFloor = LevelLayout.FloorOf(eye.y);
            for (int i = 0; i < m_Lights.Count; i++)
            {
                var light = m_Lights[i].Light;
                if (light == null || !light.isActiveAndEnabled) continue; // (a switched-off flashlight takes no share)
                var at = light.transform.position;
                float d = Sticky((at - eye).sqrMagnitude, m_Lights[i].WasOn, m_Lights[i].WasSharp);
                // (the room on the lamp's own floor; under the ground — basement, sewer — there are no rooms of the plan)
                if (plan != null && at.y > LevelLayout.Underground && eye.y > LevelLayout.Underground)
                {
                    var e = m_Lights[i];
                    if (e.RoomAt != at || e.Room == NotLooked)
                    {
                        e.Room = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(at.y), 0, plan.Floors - 1), new Vector2(at.x, at.z)); // (an atrium's lamp hangs over its void on a floor above)
                        e.RoomAt = at;
                        m_Lights[i] = e;
                    }
                    float share = RoomCulling.ViewShare(e.Room);
                    if (share == 0f && LevelLayout.FloorOf(at.y) != eyeFloor) share = OtherFloorShare;
                    d = Rank(d, RoomCulling.Shows(e.Room), e.Room >= 0 && e.Room == eyeRoom, share);
                }
                m_Order.Add((d, i));
            }
            m_Order.Sort((a, b) => a.distance.CompareTo(b.distance));
            s_Costs.Clear();
            s_Sharpable.Clear();
            foreach (var (_, i) in m_Order) { s_Costs.Add(m_Lights[i].Cost); s_Sharpable.Add(m_Lights[i].Sharpable); }
            if (m_On.Length < s_Costs.Count) { m_On = new bool[s_Costs.Count * 2]; m_Sharp = new bool[s_Costs.Count * 2]; }
            Plan(s_Costs, s_Sharpable, Stealth.Game.DevFlags.ShadowBudget > 0f ? Stealth.Game.DevFlags.ShadowBudget : Budget, SharpLamps, m_On, m_Sharp, SmallBudget);
            for (int k = 0; k < m_Order.Count; k++)
            {
                var e = m_Lights[m_Order[k].index];
                bool on = m_On[k];
                e.WasOn = on;
                e.WasSharp = on && m_Sharp[k];
                m_Lights[m_Order[k].index] = e;
                var shadows = on && !Stealth.Game.DevFlags.NoLampShadows ? e.Shadows : LightShadows.None;
                if (e.Light.shadows != shadows) e.Light.shadows = shadows;
                int mask = on ? e.Mask : 0;
                if (e.Light.cullingMask != mask)
                {
                    if (Debug.isDebugBuild) FrameEvents.Add(on ? "lamp in" : "lamp out");
                    e.Light.cullingMask = mask;
                }
                if (e.Sharpable && e.Data != null)
                {
                    int tier = m_Sharp[k] ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                    if (e.Data.additionalLightsShadowResolutionTier != tier)
                    {
                        if (Debug.isDebugBuild) FrameEvents.Add(m_Sharp[k] ? "sharp in" : "sharp out");
                        e.Data.additionalLightsShadowResolutionTier = tier;
                    }
                }
            }
            UnityEngine.Profiling.Profiler.BeginSample("LB.PanelLights");
            PanelLights.Tick(eye); // (the ceiling panels the picture draws as rectangles: those this pass has just left drawn)
            UnityEngine.Profiling.Profiler.EndSample();
        }

        /// <summary>
        /// The queue as the last sort left it (dev tooling, scenario "lamps"): the first <paramref name="n"/> lights with their
        /// room, the share of the view it had, distance, rank and whether they got shadows; and the eye's room.
        /// </summary>
        public string DescribeQueue(int n)
        {
            var sb = new System.Text.StringBuilder();
            var cam = PlayerController.Local != null && PlayerController.Local.Camera != null ? PlayerController.Local.Camera : Camera.main;
            var eye = cam != null ? cam.transform.position : Vector3.zero;
            var plan = ActiveLevel.Layout?.Plan;
            int eyeRoom = plan != null ? plan.RoomAt(new Vector3(eye.x, LevelLayout.FloorY(LevelLayout.FloorOf(eye.y)) + 0.3f, eye.z))?.Id ?? -1 : -1;
            int eyeSpace = plan != null ? plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(eye.y), 0, plan.Floors - 1), new Vector2(eye.x, eye.z)) : -1;
            sb.Append($"eye room {eyeRoom} space {eyeSpace} floor {LevelLayout.FloorOf(eye.y)}");
            for (int k = 0; k < Mathf.Min(n, m_Order.Count); k++)
            {
                var (rank, i) = m_Order[k];
                if (i >= m_Lights.Count) continue; // (a light gone since the last sort)
                var e = m_Lights[i];
                if (e.Light == null) continue;
                float d = (e.Light.transform.position - eye).magnitude;
                sb.Append('\n').Append($"  #{k} {e.Light.transform.parent?.name}/{e.Light.name} room {e.Room} shown {RoomCulling.Shows(e.Room)} share {RoomCulling.ViewShare(e.Room):0.000} d {d:0.0} m rank {rank:0} cost {e.Cost:0.##} {(e.WasOn ? "ON" : "off")}{(e.WasSharp ? " sharp" : "")}");
            }
            return sb.ToString();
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
                if (Stealth.Game.DevFlags.SoftShadows > 0 && data != null) data.softShadowQuality = (SoftShadowQuality)Stealth.Game.DevFlags.SoftShadows; // (perf runs)
                // (room lamps only — a point light, or the wide spot it may be: IlluminationSettings.RoomLampCone; the
                // flashlight and the cameras' spots keep their own tiers)
                bool sharpable = (l.type == LightType.Point || l.type == LightType.Spot && l.spotAngle >= WideSpot && l.GetComponentInParent<RoomLight>() != null) && l.range >= 4f && data != null && !data.usePipelineSettings
                                 && data.additionalLightsShadowResolutionTier == UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                m_Lights.Add(new Entry { Light = l, Shadows = l.shadows, Mask = l.cullingMask, Cost = CostOf(l), Data = data, Sharpable = sharpable, Room = NotLooked });
            }
        }
    }
}
