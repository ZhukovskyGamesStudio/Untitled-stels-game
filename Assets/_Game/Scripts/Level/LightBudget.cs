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
        static readonly Unity.Profiling.ProfilerMarker s_LbLamps = new("LB.Lamps");
        static readonly Unity.Profiling.ProfilerMarker s_LbMet = new("LB.Met");
        static readonly Unity.Profiling.ProfilerMarker s_LbSort = new("LB.Sort");
        static readonly Unity.Profiling.ProfilerMarker s_LbApply = new("LB.Apply");
        static readonly Unity.Profiling.ProfilerMarker s_LbEye = new("LB.EyeBodyShades");
        static readonly Unity.Profiling.ProfilerMarker s_LbContactEquipment = new("LB.ContactEquipment");
        static readonly Unity.Profiling.ProfilerMarker s_LbProbes = new("LB.Probes");
        static readonly Unity.Profiling.ProfilerMarker s_LbScreens = new("LB.Screens");
        static readonly Unity.Profiling.ProfilerMarker s_LbFill = new("LB.Fill");
        static readonly Unity.Profiling.ProfilerMarker s_LbRoomCulling = new("LB.RoomCulling");
        static readonly Unity.Profiling.ProfilerMarker s_LbProbesPrime = new("LB.ProbesPrime");
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        /// <summary>
        /// Shadows drawn at once, in units of one 1024² map: the two sharp lamps (6 each) and six more at 512² — eight
        /// shadowed room lamps, those of the rooms the camera sees first. Every shadowed lamp renders its six faces every
        /// frame — at 44 the shadows alone took 15–30 ms a frame (scenario "spikes"). 2026-11-30, scenario "bench" in a lit
        /// hospital at 1440p (-shadowbudget): at 20 (seven lamps, nearest first) 377 frames over 18 ms in its lit phases,
        /// at 17.5 — 200, at 16 (four) — 159; shots of corridors and big rooms (scenario "lamps") at 17.5 are those of 20,
        /// at 16 a lobby open to many rooms went dark. The atlas (8192², the pipeline asset) has room to spare.
        /// 2026-12-05: 21.5 — eight lamps (the own room's three, five seen rooms'). Those numbers were measured before the
        /// shadow cache (ShadowCache): a shadowed lamp now pastes its rooms' still casters and draws only what moves, and at
        /// five lamps a corridor's own three and two side rooms took them all — every further room seen through a doorway
        /// stayed dark until the player walked in (its lamps by the corridor's wall leak: <see cref="Leaks"/>; play of P46).
        /// </summary>
        public const float Budget = 21.5f;

        /// <summary>
        /// How many of the room lamps nearest to the camera get sharp shadow maps (1024², <see cref="SharpCost"/> medium
        /// ones): at 512² the shadow of a handle or a label on a cabinet's front smeared into horizontal bands; up close it
        /// is clean. Rendering only.
        /// </summary>
        public const int SharpLamps = 2;

        /// <summary>
        /// Kept aside for small lights (a single low or medium map: robots' and cameras' status spots, desk lamps) beyond
        /// <see cref="Budget"/>: the room lamps would take it all, and a robot's spot past the fourth lamp went dark while
        /// robots still read its light. One face each — cheap to render. Eight beams of seeing robots (<see cref="Stealth.Enemies.FieldBeam"/>,
        /// a medium map each since 2026-12-19).
        /// </summary>
        public const float SmallBudget = 2f;

        /// <summary>A light this cheap or cheaper draws from <see cref="SmallBudget"/> first.</summary>
        public const float SmallCost = 0.25f;

        /// <summary>A sharp map (1024²) is four medium ones (512²).</summary>
        public const float SharpCost = 4f;

        const int NotLooked = int.MinValue;

        struct Entry
        {
            public Light Light { get; init; }
            /// <summary>The light's transform, taken once (a component's never changes).</summary>
            public Transform Transform { get; init; }
            /// <summary>Where the light stood at this sort's start (read once a sort: the queue's steps after it read this).</summary>
            internal Vector3 At;
            public LightShadows Shadows { get; init; }
            public int Mask;
            /// <summary>Whether it stands still and leaves its static shadows to the cache (<see cref="StillLamps"/>); not a lamp that does anyway.</summary>
            internal StillLamps.Watch Watch;
            internal bool OwnCasters;
            public float Cost { get; init; }
            /// <summary>Its shadow faces (<see cref="FacesOf"/>).</summary>
            public int Faces { get; init; }
            public UniversalAdditionalLightData Data { get; init; }
            /// <summary>A room lamp on medium maps of its own: it may be given sharp ones while it is among the nearest.</summary>
            public bool Sharpable { get; init; }
            /// <summary>On a robot, a device or a player: it goes away, a room's picture stays.</summary>
            public bool Carried { get; init; }
            /// <summary>The plan room the light was last found in, and where it stood then (a lamp does not move: found once).</summary>
            public int Room;
            public Vector3 RoomAt;
            /// <summary>Whether the last pass gave it shadows, and sharp maps (<see cref="Sticky"/>).</summary>
            internal bool WasOn, WasSharp;
            /// <summary>When its room came into view (−1: not in view now) and was last in view (<see cref="CanLead"/>).</summary>
            internal float SeenFrom, SeenLast;
        }

        readonly List<Entry> m_Lights = new();
        readonly List<(float distance, int index)> m_Order = new();
        readonly HashSet<Light> m_Known = new();
        readonly List<(Light light, GameObject go)> m_Waiting = new();  // named, not switched on yet (and its object: not asked of the light every frame)
        int m_Met, m_MetRound = -1;              // how far it has read ShadowLights.All
        bool m_Gone;                             // a light of the list is no more
        float m_NextSort;
        bool m_BelowDark;
        int m_ShownVersion;
        bool m_OnePath;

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
            : Cost(l.type == LightType.Spot && l.spotAngle > WideSpot ? LightType.Point : l.type, l.range);

        /// <summary>
        /// A spot wider than this (degrees: the room lamp shining down, IlluminationSettings.RoomLampCone; the widest eye's
        /// beam, 120, is a plain spot) costs as a point light:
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
        /// <paramref name="small"/> first, then the budget. A light not <paramref name="allowed"/> gets nothing (too far:
        /// the light distance setting; an unseen room's under an unlimited budget that lights seen rooms only).
        /// </summary>
        /// <remarks>
        /// Two limits count besides the atlas's area (<paramref name="faces"/>: each light's shadow faces — a point light's
        /// six, a spot's one): the pipeline draws at most <paramref name="maxFaces"/> faces (URP: as many as it has visible
        /// lights, 256) and drops the rest — lit, then, without a shadow, through walls; and the shadow cache's grid holds
        /// <paramref name="maxCells"/> cells (<see cref="ShadowCacheFeature"/>: 512² each, a sharp face takes four) — a face it has no cell for loses its walls' shadows. A light that would pass either is not drawn.
        /// </remarks>
        public static void Plan(IReadOnlyList<float> costsNearestFirst, IReadOnlyList<bool> sharpable, float budget, int sharp, bool[] on, bool[] sharpOut, float small = 0f,
                                IReadOnlyList<bool> allowed = null, IReadOnlyList<int> faces = null, int maxFaces = int.MaxValue, int maxCells = int.MaxValue)
        {
            float used = 0f, smallUsed = 0f;
            int given = 0, facesUsed = 0, cellsUsed = 0;
            for (int i = 0; i < costsNearestFirst.Count; i++)
            {
                float cost = costsNearestFirst[i];
                int f = faces != null ? faces[i] : 0;
                if (sharpOut != null) sharpOut[i] = false;
                on[i] = false;
                if (allowed != null && !allowed[i]) continue;
                if (facesUsed + f > maxFaces) continue;
                bool cells1 = cellsUsed + f <= maxCells, cells4 = cellsUsed + f * 4 <= maxCells;
                if (cost <= SmallCost && smallUsed + cost <= small && cells1)
                {
                    on[i] = true;
                    smallUsed += cost;
                    facesUsed += f;
                    cellsUsed += f;
                    continue;
                }
                if (sharpable != null && sharpOut != null && sharpable[i] && given < sharp && used + cost * SharpCost <= budget && cells4)
                {
                    on[i] = sharpOut[i] = true;
                    used += cost * SharpCost;
                    given++;
                    facesUsed += f;
                    cellsUsed += f * 4;
                    continue;
                }
                if (!cells1 || used + cost > budget) continue;
                on[i] = true;
                used += cost;
                facesUsed += f;
                cellsUsed += f;
            }
        }

        /// <summary>Shadow faces of a light: a point light's six, a spot's one.</summary>
        public static int FacesOf(LightType type) => type == LightType.Point ? 6 : 1;

        static readonly List<float> s_Costs = new();
        static readonly List<int> s_Faces = new();
        static readonly List<bool> s_Sharpable = new();
        static readonly List<Place> s_Places = new(), s_QueuePlaces = new();
        static readonly List<int> s_Rooms = new(), s_Queue = new();
        static readonly List<bool> s_Lead = new(), s_QueueClear = new(), s_Shadowed = new();
        static readonly List<(int id, Bounds box)> s_InView = new();

        bool[] m_Sharp = new bool[0], m_Bare = new bool[0];
        static readonly List<bool> s_Allowed = new(), s_QueueAllowed = new();
        RoomGIField m_Fill;
        readonly RoomProbeField m_Probes = new();

        void OnDestroy()
        {
            m_Fill?.Dispose();
            BodyShades.Clear();
            MoverShadows.Clear();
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
        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("LightBudget.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            ShadowRests.Settle(Time.time);
        }

        void OnEnable()
        {
            ShadowLights.DropGone();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        void OnDisable()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= AfterCamera;
            Unmute();
            // (a light that outlives the house — a friend's flashlight, the raccoon's lamp — goes to the next one as it was:
            // whole. One this house's budget had just put out went over as it was then, without shadows or lighting nothing,
            // and the next house took that for its own look)
            foreach (var e in m_Lights)
            {
                if (e.Light == null) continue;
                e.Light.shadows = e.Shadows;
                e.Light.cullingMask = e.OwnCasters ? e.Mask | ShadowCache.Layers : e.Mask;
            }
            RoomLight.StateVersion++; // (a panel's culling mask: what its CarriedNow reads)
            m_Lights.Clear();
            m_Known.Clear();
            m_Waiting.Clear();
            m_MetRound = -1;
            m_Probes.Stop();
        }

        void BeforeCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            MoverShadows.Draw(); // (once a frame, before its first camera: the bodies are posed by now)
            bool mirror = LiveMirror.Films(camera);
            bool probe = camera.cameraType == CameraType.Reflection;
            // (a mirror's or a probe's picture that broke off in the middle left the lights as it had them: put back before the
            // next camera, whichever it is; nor is anything muted twice)
            if (m_AnyMuted) Unmute();
            if (!probe && !mirror) return;
            m_AnyMuted = true;
            if (mirror)
            {
                // the live mirror draws no shadow maps of its own (a second atlas a frame): a lamp with shadows would read an
                // empty map there and light nothing — its lamps light without shadows instead; the same lamps as the view.
                // No ambient occlusion: its oblique near plane is not the plane the occlusion's depth sums assume
                var ao = Ssao();
                if (ao != null && ao.isActive) { ao.SetActive(false); m_SsaoMuted = true; }
                MuteEyeGlow();
                MuteSky();
                // nor screen reflections (their thickness test reads depth the same way) and smoothing (the view smooths the frame)
                foreach (var f in MirrorSkips())
                    if (f.isActive) { f.SetActive(false); m_MirrorMuted.Add(f); }
                // Without its shadow a lamp of another room lights the mirror's room through the wall: with the room's own
                // light off the mirror showed it lit (2026-12-24). Such a lamp lights nothing in the mirror's picture; what
                // it bounces in through a doorway still comes with the room's solved light.
                // (a room's lamps alone, Sharpable: a flashlight or a robot's beam in the doorway keeps its light)
                var plan = ActiveLevel.Layout?.Plan;
                int room = LiveMirror.Room;
                var own = plan != null && room >= 0 && room < plan.Rooms.Count ? plan.Rooms[room] : null;
                var box = own != null ? BoxOf(own) : default;
                foreach (var e in m_Lights)
                {
                    if (e.Light == null) continue;
                    bool leaks = own != null && e.Sharpable && !LightsMirror(RoomOf(e, plan), e.Transform.position, e.Light.range, own.Id, box);
                    if (leaks ? e.Light.cullingMask == 0 : e.Light.shadows == LightShadows.None) continue;
                    m_Muted.Add((e.Light, e.Light.shadows, e.Light.cullingMask));
                    e.Light.shadows = LightShadows.None;
                    if (leaks) e.Light.cullingMask = 0;
                }
                return;
            }
            // (no ambient occlusion in a probe's picture: URP's SSAO does not skip reflection cameras — each face drew the
            // whole view twice, a depth-normals prepass for it, in a 128-pixel blurred picture that cannot show it)
            var ssao = Ssao();
            if (ssao != null && ssao.isActive) { ssao.SetActive(false); m_SsaoMuted = true; }
            MuteEyeGlow();
            MuteSky();
            RoomCulling.Lend(camera.transform.position, camera.farClipPlane); // (before the lamps' faces go out of it)
            HideLampFaces(camera);
            m_Probes.NoteFace();
            VisualStyles.DrawFromInside(true);
            VisualStyles.HoldForEye(false); // (a room's picture is light, not what the eye is used to: it is shown later, from anywhere)
            // Nor what somebody carries — the player's own flashlight, a friend's, a robot's beam: the picture stays when they are gone.
            // And no lamp of another room that would light this one through the wall, its shadows off (as in a mirror's
            // picture, LightsMirror): a dark room beside a lit ward mirrored itself lit
            var house = ActiveLevel.Layout?.Plan;
            int taking = m_Probes.TakingRoom;
            var its = house != null && taking >= 0 && taking < house.Rooms.Count ? house.Rooms[taking] : null;
            var walls = its != null ? BoxOf(its) : default;
            if (m_OwnFlash != null && m_OwnFlash.enabled && m_OwnFlash.cullingMask != 0)
            {
                m_Muted.Add((m_OwnFlash, m_OwnFlash.shadows, m_OwnFlash.cullingMask));
                m_OwnFlash.cullingMask = 0;
            }
            var eye = camera.transform.position;
            float sight = camera.farClipPlane;
            foreach (var e in m_Lights)
            {
                if (e.Light == null || e.Light == m_OwnFlash) continue;
                bool shadowed = e.Light.shadows != LightShadows.None;
                // (not a fixture of the one light path: the probe's picture is drawn by the same surfaces, from the fixtures' list)
                bool hidden = e.Light.cullingMask == 0 && e.Mask != 0 && RoomProbes.Reaches(e.Light.transform.position, e.Light.range, eye, sight)
                    && !LampBake.OnePathFor(e.Light);
                // (also a lamp the budget lit without shadows: it leaks where the eye does not see, and the probe does)
                bool through = e.Carried || its != null && e.Sharpable && !LightsMirror(RoomOf(e, house), e.Transform.position, e.Light.range, its.Id, walls);
                if (through ? e.Light.cullingMask == 0 : !shadowed && !hidden) continue;
                m_Muted.Add((e.Light, e.Light.shadows, e.Light.cullingMask));
                if (shadowed) e.Light.shadows = LightShadows.None;
                if (through) e.Light.cullingMask = 0;
                else if (hidden) e.Light.cullingMask = e.Mask;
            }
        }

        /// <summary>
        /// The faint light at the player's own eyes (PlayerController.EyeGlow) is for the eye's view alone: it hangs 0.6 m
        /// behind the eyes and casts no shadow, so a mirror showed the wall behind the player brightly lit in a room with
        /// its light off (2026-12-24: the mirror's picture of three dark rooms was 30–55 % darker without it), and a room's
        /// reflection picture taken with the player inside kept a lit patch. Not in a mirror's or a probe's picture.
        /// </summary>
        void MuteEyeGlow()
        {
            var player = LocalPlayer;
            var glow = player != null ? player.EyeGlow : null;
            if (glow == null || !glow.enabled || glow.cullingMask == 0) return;
            m_Muted.Add((glow, glow.shadows, glow.cullingMask));
            glow.cullingMask = 0;
        }

        readonly List<Renderer> m_FacesHidden = new();

        /// <summary>
        /// The ceiling lamps' glowing faces out of a probe's picture: every surface works out what it mirrors of them by
        /// itself (their highlight; glass — GlassLamps), and the picture held them a second time — half of a morgue's
        /// mirrored light came from its lamps' faces, 0.3 % of the view (2026-12-28).
        /// </summary>
        void HideLampFaces(Camera camera)
        {
            if (!LampBake.Unhidden) return; // (without the fixtures' list a lamp the budget put out has its face alone)
            var eye = camera.transform.position;
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || !RoomProbes.Reaches(lamp.transform.position, 0f, eye, camera.farClipPlane)) continue;
                Hide(lamp.Panels);
                Hide(lamp.Cores);
                Hide(lamp.Louvres);
            }

            void Hide(Renderer[] faces)
            {
                if (faces == null) return;
                foreach (var face in faces)
                    if (face != null && !face.forceRenderingOff) { face.forceRenderingOff = true; m_FacesHidden.Add(face); }
            }
        }

        /// <summary>The room of a lamp, looked up when no sort has asked yet (the house's first pictures).</summary>
        static int RoomOf(in Entry e, HousePlan plan) =>
            e.Room != NotLooked || plan == null ? e.Room : SpaceOf(plan, e.Transform.position);

        /// <summary>The room a point hangs in, a tall room's upper storeys too (−1: none, or underground).</summary>
        static int SpaceOf(HousePlan plan, Vector3 at) =>
            at.y <= LevelLayout.Underground ? -1 : plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(at.y), 0, plan.Floors - 1), new Vector2(at.x, at.z));

        Light m_Sky;
        bool m_SkyMuted;

        /// <summary>
        /// The light in the sky (the sun, the moon) out of a mirror's or a probe's picture: neither draws shadow maps, and
        /// without its shadows it shines through every wall — by day a mirror showed its dark room sunlit from one side, and
        /// so did every room's reflections (play of 2026-12-26). The windows' soft light stays (the rooms' solved light).
        /// </summary>
        void MuteSky()
        {
            if (m_Sky == null) m_Sky = RoomGIField.SkyLight();
            if (m_Sky == null || !m_Sky.enabled) return;
            m_SkyMuted = true;
            m_Sky.enabled = false;
        }

        void AfterCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType == CameraType.Reflection || LiveMirror.Films(camera)) Unmute();
        }

        bool m_SsaoMuted;
        readonly List<ScriptableRendererFeature> m_MirrorMuted = new();
        static List<ScriptableRendererFeature> s_MirrorSkips;

        /// <summary>The renderer features the live mirror's picture goes without (URP's screen reflections, the FXAA pass), found once.</summary>
        static List<ScriptableRendererFeature> MirrorSkips()
        {
            if (s_MirrorSkips != null) return s_MirrorSkips;
            s_MirrorSkips = new List<ScriptableRendererFeature>();
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                foreach (var data in asset.rendererDataList)
                    if (data != null)
                        foreach (var f in data.rendererFeatures)
                            if (f != null && (f.GetType().Name.StartsWith("ScreenSpaceReflection") || f.name == "ScreenFxaa")) s_MirrorSkips.Add(f);
            return s_MirrorSkips;
        }
        static ScriptableRendererFeature s_Ssao;
        static bool s_SsaoLooked;

        /// <summary>The renderer's ambient-occlusion feature (URP's own), found once.</summary>
        internal static ScriptableRendererFeature Ssao()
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

        bool m_AnyMuted;

        void Unmute()
        {
            m_AnyMuted = false;
            VisualStyles.HoldForEye(true);
            VisualStyles.DrawFromInside(false);
            if (m_SkyMuted && m_Sky != null) m_Sky.enabled = true;
            m_SkyMuted = false;
            if (m_SsaoMuted) { m_SsaoMuted = false; Ssao()?.SetActive(true); }
            foreach (var f in m_MirrorMuted) if (f != null) f.SetActive(true);
            m_MirrorMuted.Clear();
            foreach (var face in m_FacesHidden) if (face != null) face.forceRenderingOff = false;
            m_FacesHidden.Clear();
            RoomCulling.GiveBack();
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

        /// <summary>Where a lamp's room stands for the camera (<see cref="Queue"/>, <see cref="Bare"/>).</summary>
        public enum Place
        {
            /// <summary>Not seen (or not known: under the ground, no plan): shadows by distance or nothing.</summary>
            Unseen,
            /// <summary>A room the camera sees (through a doorway, a glazed door, up the stairs).</summary>
            Seen,
            /// <summary>The room the camera stands in.</summary>
            Own,
        }

        /// <summary>
        /// The camera's own room's lamps that come first for shadows; after them the nearest lamp of each other room the
        /// camera sees, then everything else in its rank. A big hall (a garage's workshop: ten lamps) took the whole budget
        /// on its own, and the paint booth seen through its open door stayed dark (2026-12-04 play).
        /// </summary>
        public const int OwnFirst = 3;

        /// <summary>
        /// Lamps lit without shadows at most, over the budget (each costs its pixels' shading, no shadow maps): the far
        /// half of a big hall, a seen room's lamp the budget had no room for.
        /// </summary>
        public const int MaxBare = 12;

        /// <summary>
        /// The order the budget hands out shadows in (pure): <paramref name="places"/> and <paramref name="rooms"/> are in
        /// rank order (<see cref="Rank"/>); <paramref name="order"/> gets their indices — <paramref name="first"/> (the local
        /// player's flashlight, if on), the first <see cref="OwnFirst"/>
        /// lamps of the camera's room, then the first lamp of every other seen room that may lead (<paramref name="lead"/>:
        /// <see cref="CanLead"/>), then the rest as they were. Only room lamps take part: a robot's status spot by the
        /// booth's door would have taken the booth's place, the player's own flashlight one of the room's.
        /// </summary>
        public static void Queue(IReadOnlyList<Place> places, IReadOnlyList<int> rooms, IReadOnlyList<bool> lead, List<int> order, int ownFirst = OwnFirst, int first = -1)
        {
            order.Clear();
            int n = places.Count;
            s_Taken.Clear();
            for (int i = 0; i < n; i++) s_Taken.Add(false);
            // (the local player's own flashlight before all: with the budget's eight lamps it came after the seen rooms' and
            // went dark — its place is Unseen, not a room lamp, so it is not lit bare either)
            if (first >= 0 && first < n) { order.Add(first); s_Taken[first] = true; }
            for (int i = 0, own = 0; i < n && own < ownFirst; i++)
                if (places[i] == Place.Own) { order.Add(i); s_Taken[i] = true; own++; }
            s_Led.Clear();
            for (int i = 0; i < n; i++)
                if (!s_Taken[i] && places[i] == Place.Seen && lead[i] && rooms[i] >= 0 && s_Led.Add(rooms[i])) { order.Add(i); s_Taken[i] = true; }
            for (int i = 0; i < n; i++)
                if (!s_Taken[i]) order.Add(i);
        }

        static readonly List<bool> s_Taken = new();
        static readonly HashSet<int> s_Led = new();

        /// <summary>A seen room's lamp moves up the queue once its room has been in view this long (seconds)… At 1 s a
        /// room seen in passing along a corridor lit up a second after it came into view — the light popping in that broke
        /// the walk (play of P46, 2026-12-05); a doorway's edge flickering in and out of view is held by <see cref="SeenHold"/>.</summary>
        public const float LeadAfter = 0.25f;
        /// <summary>…and a room counts as seen this long after it went out of view (seconds): a room at a doorway's edge,
        /// in and out of view at every sort, would swap the shadows of the camera's own room's lamps back and forth.</summary>
        public const float SeenHold = 1f;

        /// <summary>
        /// Whether a seen room's lamp may move up the queue (pure): its room has been in view for <see cref="LeadAfter"/>
        /// (<paramref name="seenFor"/> &lt; 0: not in view now), or it has shadows already — it keeps them while the room
        /// is held as seen.
        /// </summary>
        public static bool CanLead(float seenFor, bool wasOn) => wasOn || seenFor >= LeadAfter;

        /// <summary>
        /// A lamp without shadows lights through walls and slabs: one nearer than this share of its range to a room the
        /// camera sees, other than its own, would show its light there — it stays dark instead (<see cref="Leaks"/>). At
        /// 0.75 of the room lamp's 9.5 m the light is ~7 % of what falls on its own floor (URP's falloff: 1/d² and the
        /// range's smooth edge); at 4 m it was a quarter — a wall seen through a door lit from behind.
        /// </summary>
        public const float LeakShare = 0.75f;

        /// <summary>
        /// Whether a lamp's light without shadows would show through a wall or a slab (pure): a room in view (the camera's
        /// own among them; <paramref name="inView"/> — its id and its box, floor to the top of its walls, every floor), not
        /// the lamp's, within <paramref name="reach"/> of it.
        /// </summary>
        public static bool Leaks(Vector3 lamp, int room, float reach, IReadOnlyList<(int id, Bounds box)> inView)
        {
            for (int i = 0; i < inView.Count; i++)
            {
                var (id, box) = inView[i];
                if (id != room && box.SqrDistance(lamp) < reach * reach) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether a lamp that lost its shadow for the live mirror's picture may light it (pure): a lamp of the mirror's own
        /// room, one of no room (not on the plan), and one whose light does not reach the mirror's room (<paramref name="box"/>,
        /// as <see cref="BoxOf"/>) — it lights only what the mirror shows of other rooms. A lamp of another room that
        /// reaches would light the mirror's room through the wall.
        /// </summary>
        public static bool LightsMirror(int lampRoom, Vector3 lamp, float range, int room, Bounds box) =>
            lampRoom == room || lampRoom < 0 || box.SqrDistance(lamp) >= range * range;

        /// <summary>
        /// Whether a room counts as in view for <see cref="Leaks"/> and <see cref="Queue"/> (pure): when the eye's rays reach
        /// it (<see cref="RoomCulling.ViewShare"/>, through doorways and glass). The culling's "drawn" is no measure: it also
        /// keeps drawn the rooms round the camera and on the floors above and below — in a garage's hall nearly all, and
        /// then every hall lamp counted as leaking and stayed dark (2026-12-05, scenario "lamps"). The rays run on the eye's
        /// floor only: a lamp lit without shadows may show through the slab of a landing seen up the stairs.
        /// </summary>
        public static bool InView(float share) => share > 0f;

        /// <summary>A plan room's box for <see cref="Leaks"/>: its floor's x/z, from its floor to the top of its walls.</summary>
        public static Bounds BoxOf(PlanRoom r)
        {
            float bottom = LevelLayout.FloorY(r.Floor), top = LevelLayout.FloorY(r.Floor + Mathf.Max(1, r.Levels) - 1) + LevelMetrics.WallHeight;
            var b = new Bounds();
            b.SetMinMax(new Vector3(r.Bounds.xMin, bottom, r.Bounds.yMin), new Vector3(r.Bounds.xMax, top, r.Bounds.yMax));
            return b;
        }

        /// <summary>
        /// Which lamps the budget left without shadows are lit anyway, without them (pure, in queue order): the lamps of the
        /// camera's room and of the rooms it sees whose light through the walls would not show (<paramref name="clear"/>:
        /// not <see cref="Leaks"/>), nearest first, at most <paramref name="max"/>. The rest stay dark: a lamp by the wall
        /// of a room in view, and every unseen room's — their light would show only as a leak. (What a lit lamp leaks into
        /// a room out of view stays unseen; a room coming into view is checked at the next sort, 0.2 s.)
        /// </summary>
        public static void Bare(IReadOnlyList<Place> places, IReadOnlyList<bool> clear, IReadOnlyList<bool> shadowed, bool[] bare, int max = MaxBare)
        {
            int given = 0;
            for (int i = 0; i < places.Count; i++)
            {
                bare[i] = !shadowed[i] && given < max && places[i] != Place.Unseen && clear[i];
                if (bare[i]) given++;
            }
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
            m_NextSort = 0f;
            m_Probes.Restart(); // (every room's picture, taken once now — RoomProbeField.Prime)
            Update();
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("LightBudget.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            StepHouse();
            // the house's ceiling lamps, after the budget and all it steps have read them (RoomLight.StepAll)
            var lbLampsMark = s_LbLamps.Auto();
            RoomLight.StepAll(Time.time);
            lbLampsMark.Dispose();
        }

        void StepHouse()
        {
            var lbScreensMark = s_LbScreens.Auto();
            LiveScreens.Tick(Time.time); // (the house's screens of static: this runs wherever a house stands)
            lbScreensMark.Dispose();
            var lbFillMark = s_LbFill.Auto();
            (m_Fill ??= new RoomGIField()).Tick(Time.time); // (and the soft light its lamps leave in their rooms)
            LampBake.Step(); // (the house's baked lamp shadows: a share of its grid a frame, then kept to the lamps)
            lbFillMark.Dispose();
            var lbMetMark = s_LbMet.Auto();
            TakeMet();
            lbMetMark.Dispose();
            var cam = SceneQuery.ViewCamera();
            if (cam == null) return;
            var eye = cam.transform.position;
            var lbRoomCullingMark = s_LbRoomCulling.Auto();
            RoomCulling.Tick(eye, Time.time); // (the furniture of rooms the camera does not see into is not drawn)
            lbRoomCullingMark.Dispose();
            var lbProbesPrimeMark = s_LbProbesPrime.Auto();
            bool priming = m_Probes.Prime(Time.time, eye); // (the house's rooms, every frame, until each has a picture)
            lbProbesPrimeMark.Dispose();
            var lbEyeMark = s_LbEye.Auto();
            VisualStyles.TickEye(eye, Time.deltaTime); // (the eye gets used to a dark room: every frame, it is a fade)
            BodyShades.Tick(eye, Time.deltaTime); // (what a body hides of the light the room carries: every frame, it moves)
            LiftCabLights.Tick(); // (what a lift's lamp leaves on its cab: every frame, it rides)
            MoverShadows.Tick(eye); // (the fixtures whose light gets a map of what moves under it, when the surfaces walk them: LampBake)
            lbEyeMark.Dispose();
            // (the underground came into view or went out of it: its lamps at once, not up to 0.2 s after it)
            bool belowDark = RoomCulling.BelowDark;
            if (belowDark != m_BelowDark) m_NextSort = 0f;
            m_BelowDark = belowDark;
            // (the one light path came on or went: the fixtures' Lights out or back in the same frame — for up to 0.2 s a
            // fixture lit twice, or not at all)
            bool onePath = LampBake.OnePathNow;
            if (onePath != m_OnePath) m_NextSort = 0f;
            m_OnePath = onePath;
            if (RoomCulling.ShownVersion != m_ShownVersion && !(priming && FrameBudget.Covered)) m_Probes.ShowNear(eye);
            m_ShownVersion = RoomCulling.ShownVersion;
            if (Time.time < m_NextSort) return;
            m_NextSort = Time.time + 0.2f;
            var lbContactEquipmentMark = s_LbContactEquipment.Auto();
            ContactShadows.Tick(eye); // (the lamps the picture's contact shadows walk towards)
            EquipmentLight.Tick(eye); // (the equipment's working lights: only those of the rooms in view, near the eye)
            lbContactEquipmentMark.Dispose();
            var lbProbesMark = s_LbProbes.Auto();
            if (!(priming && FrameBudget.Covered)) m_Probes.Tick(Time.time, eye); // (the rooms' reflections: one picture at a time, near the camera)
            lbProbesMark.Dispose();
            var lbSortMark = s_LbSort.Auto();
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
            m_OwnFlash = LocalPlayer != null ? LocalPlayer.Flashlight : null;
            for (int i = 0; i < m_Lights.Count; i++)
            {
                var light = m_Lights[i].Light;
                if (light == null || !light.isActiveAndEnabled)
                {
                    m_Gone |= light == null;
                    // (a switched-off flashlight takes no share; a lamp out of the sort starts its time in view anew: CanLead)
                    if (m_Lights[i].SeenFrom >= 0f) { var off = m_Lights[i]; off.SeenFrom = -1f; m_Lights[i] = off; }
                    continue;
                }
                m_Lights[i].Transform.GetPositionAndRotation(out var at, out var turn);
                { var seen = m_Lights[i]; seen.At = at; m_Lights[i] = seen; } // (the queue below reads it: once a sort, not three times a light)
                if (m_Lights[i].OwnCasters) Watch(i, at, turn);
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
            // where each lamp's room stands for the camera, in rank order; then the queue: the camera's room's first
            // lamps, every seen room's nearest, the rest
            s_Places.Clear();
            s_Rooms.Clear();
            s_Lead.Clear();
            s_InView.Clear();
            float now = Time.time;
            bool known = plan != null && eye.y > LevelLayout.Underground;
            // (the rooms in view now, the camera's own among them: where a lamp's light through a wall would show)
            if (known)
                foreach (var r in plan.Rooms)
                    if (r.Id == eyeRoom || InView(RoomCulling.ViewShare(r.Id))) s_InView.Add((r.Id, BoxOf(r)));
            var budgetLevel = GameSettings.LightBudget;
            bool unlimited = LightSettingsRules.SwitchesApply(budgetLevel);
            float reach = LightSettingsRules.Reach(GameSettings.LightReach);
            // the flashlight of whoever's eyes the camera is: watching a teammate while knocked out, theirs (ours is off — theirs
            // came after every room's lamps and went dark: the 2026-12-18 playtest's unlit house through a teammate's eyes)
            var viewer = LocalPlayer != null && LocalPlayer.Watching != null ? LocalPlayer.Watching : LocalPlayer;
            var ownFlash = viewer != null ? viewer.Flashlight : null;
            s_Allowed.Clear();
            for (int k = 0; k < m_Order.Count; k++)
            {
                int i = m_Order[k].index;
                var e = m_Lights[i];
                var place = Place.Unseen;
                // (room lamps only: status spots, desk lamps and the flashlight keep their rank and their small share)
                if (known && e.Sharpable && e.Room >= 0 && e.At.y > LevelLayout.Underground)
                {
                    bool seenNow = e.Room != eyeRoom && InView(RoomCulling.ViewShare(e.Room));
                    if (seenNow) { if (e.SeenFrom < 0f) e.SeenFrom = now; e.SeenLast = now; }
                    else e.SeenFrom = -1f;
                    m_Lights[i] = e;
                    if (e.Room == eyeRoom) place = Place.Own;
                    else if (seenNow || now - e.SeenLast < SeenHold) place = Place.Seen;
                }
                else if (e.SeenFrom >= 0f) { e.SeenFrom = -1f; m_Lights[i] = e; } // (under the ground, or not a room lamp: no time in view)
                s_Places.Add(place);
                // (too far for the light distance setting — but never the camera's own room's lamps, nor the player's
                // flashlight; under an unlimited budget that lights seen rooms only, an unseen room's lamp gets nothing)
                bool allowed = place == Place.Own || e.Light == ownFlash
                    || (e.At - eye).sqrMagnitude <= reach * reach;
                if (allowed && unlimited && GameSettings.SeenRoomsOnly && known && e.Sharpable && place == Place.Unseen) allowed = false;
                // (a shaft's light or the sewer's, with nothing of the underground in the picture: two of them took shadows from
                // the rooms' lamps all over the house, 2026-12-17)
                // (the lamp under a shut lid too: through the slits at its hinges it left patches on the wall)
                if (known && belowDark && e.Light != ownFlash && e.At.y < LevelLayout.UnderFloors) allowed = false;
                // (the one light path: a ceiling fixture is no engine light — the surfaces walk the fixtures' list, and
                // the room's solved light carries it for what does not: RoomLight.CarriedNow)
                // (any of the bake's fixtures, a tall room's narrow spot too: it is in the list)
                if (allowed && LampBake.OnePathFor(e.Light)) allowed = false;
                s_Allowed.Add(allowed);
                s_Rooms.Add(e.Room);
                s_Lead.Add(CanLead(e.SeenFrom < 0f ? -1f : now - e.SeenFrom, e.WasOn));
            }
            int flash = -1;
            if (ownFlash != null)
                for (int k = 0; k < m_Order.Count && flash < 0; k++)
                    if (m_Lights[m_Order[k].index].Light == ownFlash) flash = k;
            Queue(s_Places, s_Rooms, s_Lead, s_Queue, OwnFirst, flash);
            s_Costs.Clear();
            s_Faces.Clear();
            s_Sharpable.Clear();
            s_QueuePlaces.Clear();
            s_QueueClear.Clear();
            s_QueueAllowed.Clear();
            foreach (int q in s_Queue)
            {
                int i = m_Order[q].index;
                s_Costs.Add(m_Lights[i].Cost);
                s_Faces.Add(m_Lights[i].Faces);
                s_Sharpable.Add(m_Lights[i].Sharpable);
                s_QueuePlaces.Add(s_Places[q]);
                var lamp = m_Lights[i].Light;
                s_QueueAllowed.Add(s_Allowed[q]);
                s_QueueClear.Add(s_Allowed[q] && s_Places[q] != Place.Unseen && !Leaks(m_Lights[i].At, m_Lights[i].Room, lamp.range * LeakShare, s_InView));
            }
            if (m_On.Length < s_Costs.Count) { m_On = new bool[s_Costs.Count * 2]; m_Sharp = new bool[s_Costs.Count * 2]; m_Bare = new bool[s_Costs.Count * 2]; }
            float budget = Stealth.Game.DevFlags.ShadowBudget > 0f ? Stealth.Game.DevFlags.ShadowBudget : LightSettingsRules.Budget(budgetLevel);
            Plan(s_Costs, s_Sharpable, budget, SharpLamps, m_On, m_Sharp, SmallBudget, s_QueueAllowed, s_Faces, LightSettingsRules.MaxFaces, LightSettingsRules.MaxCacheCells);
            s_Shadowed.Clear();
            for (int k = 0; k < s_Costs.Count; k++) s_Shadowed.Add(m_On[k]);
            Bare(s_QueuePlaces, s_QueueClear, s_Shadowed, m_Bare);
            lbSortMark.Dispose();
            var lbApplyMark = s_LbApply.Auto();
            for (int k = 0; k < s_Queue.Count; k++)
            {
                int index = m_Order[s_Queue[k]].index;
                var e = m_Lights[index];
                bool on = m_On[k], lit = on || m_Bare[k];
                e.WasOn = on;
                e.WasSharp = on && m_Sharp[k];
                m_Lights[index] = e;
                var shadows = on && !Stealth.Game.DevFlags.NoLampShadows ? e.Shadows : LightShadows.None;
                if (e.Light.shadows != shadows) e.Light.shadows = shadows;
                int mask = lit ? e.Mask : 0;
                if (e.Light.cullingMask != mask)
                {
                    if (Debug.isDebugBuild) FrameEvents.Add(lit ? "lamp in" : "lamp out");
                    e.Light.cullingMask = mask;
                    RoomLight.StateVersion++; // (a panel's CarriedNow reads its mask)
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
            lbApplyMark.Dispose();
            PanelLights.Bind();
        }

        /// <summary>
        /// The queue as the last sort left it (dev tooling, scenario "lamps"): the first <paramref name="n"/> lights with their
        /// room, the share of the view it had, distance, rank and whether they got shadows; and the eye's room.
        /// </summary>
        public string DescribeQueue(int n)
        {
            var sb = new System.Text.StringBuilder();
            var cam = SceneQuery.ViewCamera();
            var eye = cam != null ? cam.transform.position : Vector3.zero;
            var plan = ActiveLevel.Layout?.Plan;
            int eyeRoom = plan != null ? plan.RoomAt(new Vector3(eye.x, LevelLayout.FloorY(LevelLayout.FloorOf(eye.y)) + 0.3f, eye.z))?.Id ?? -1 : -1;
            int eyeSpace = plan != null ? plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(eye.y), 0, plan.Floors - 1), new Vector2(eye.x, eye.z)) : -1;
            sb.Append($"eye room {eyeRoom} space {eyeSpace} floor {LevelLayout.FloorOf(eye.y)}");
            // (in the order shadows were handed out: Queue)
            for (int k = 0; k < Mathf.Min(n, s_Queue.Count); k++)
            {
                if (s_Queue[k] >= m_Order.Count) continue;
                var (rank, i) = m_Order[s_Queue[k]];
                if (i >= m_Lights.Count) continue; // (a light gone since the last sort)
                var e = m_Lights[i];
                if (e.Light == null) continue;
                float d = (e.Light.transform.position - eye).magnitude;
                sb.Append('\n').Append($"  #{k} {e.Light.transform.parent?.name}/{e.Light.name} room {e.Room} shown {RoomCulling.Shows(e.Room)} share {RoomCulling.ViewShare(e.Room):0.000} d {d:0.0} m rank {rank:0} cost {e.Cost:0.##} {(k < s_QueuePlaces.Count ? s_QueuePlaces[k].ToString() : "")} {(e.WasOn ? "ON" : e.Light.cullingMask != 0 ? "bare" : "off")}{(e.WasSharp ? " sharp" : "")}");
            }
            return sb.ToString();
        }

        /// <summary>A lamp that draws its static shadows itself: while it stands still they are the cache's (its mask is written below, with the rest).</summary>
        void Watch(int i, Vector3 at, Quaternion turn)
        {
            var e = m_Lights[i];
            bool was = e.Watch.Still;
            bool still = StillLamps.Look(ref e.Watch, at, turn, Time.time, ShadowCache.Enabled && !Stealth.Game.DevFlags.LiveStillLamps && e.Light != m_OwnFlash);
            if (still && !was && !StillLamps.Anchor(e.Light)) e.Watch.Still = still = false;
            e.Mask = still ? e.Mask & ~ShadowCache.Layers : e.Mask | ShadowCache.Layers;
            m_Lights[i] = e;
        }

        Light m_OwnFlash;

        /// <summary>
        /// The lights named since the last frame (<see cref="ShadowLights"/>: a robot came, a lamp was built) go on the list
        /// — as they are once they are switched on: what a light costs is read off it once.
        /// </summary>
        void TakeMet()
        {
            if (m_Gone)
            {
                m_Gone = false;
                m_Lights.RemoveAll(e => e.Light == null);
            }
            if (m_MetRound != ShadowLights.Round) (m_MetRound, m_Met) = (ShadowLights.Round, 0);
            for (; m_Met < ShadowLights.All.Count; m_Met++)
            {
                var met = ShadowLights.All[m_Met];
                m_Waiting.Add((met, met != null ? met.gameObject : null));
            }
            for (int i = m_Waiting.Count - 1; i >= 0; i--)
            {
                var (l, go) = m_Waiting[i];
                if (l != null && !go.activeInHierarchy) continue;
                m_Waiting.RemoveAt(i);
                if (l == null || l.shadows == LightShadows.None || !m_Known.Add(l)) continue;
                l.TryGetComponent<UniversalAdditionalLightData>(out var data);
                if (Stealth.Game.DevFlags.SoftShadows > 0 && data != null) data.softShadowQuality = (SoftShadowQuality)Stealth.Game.DevFlags.SoftShadows; // (perf runs)
                // (room lamps only — a point light, or the wide spot it may be: IlluminationSettings.RoomLampCone; the
                // flashlight and the cameras' spots keep their own tiers)
                bool sharpable = (l.type == LightType.Point || l.type == LightType.Spot && l.spotAngle >= WideSpot && l.GetComponentInParent<RoomLight>() != null) && l.range >= 4f && data != null && !data.usePipelineSettings
                                 && data.additionalLightsShadowResolutionTier == UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                m_Lights.Add(new Entry { Light = l, Transform = l.transform, Shadows = l.shadows, Mask = l.cullingMask, OwnCasters = (l.cullingMask & ShadowCache.Layers) != 0, Cost = CostOf(l), Faces = FacesOf(l.type), Data = data, Sharpable = sharpable, Carried = l.GetComponentInParent<Stealth.Enemies.Detector>() != null || l.GetComponentInParent<Stealth.Player.PlayerController>() != null, Room = NotLooked, SeenFrom = -1f, SeenLast = float.NegativeInfinity });
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Costs.Clear();
            s_Faces.Clear();
            s_Sharpable.Clear();
            s_Places.Clear();
            s_Rooms.Clear();
            s_Lead.Clear();
            s_InView.Clear();
            s_Allowed.Clear();
            s_Ssao = default;
            s_SsaoLooked = default;
            s_MirrorSkips = default;
            s_Taken.Clear();
            s_Led.Clear();
        }
    }
}
