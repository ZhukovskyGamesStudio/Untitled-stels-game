using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The live picture of the nearest mirror the local player looks at (prefab Level/LiveMirror, one per house; geometry —
    /// <see cref="MirrorMath"/>). Every other mirror shows its room's probe picture, which is taken rarely and never shows
    /// anyone moving; this one shows the room as it is — players, robots, the player's own body. A camera stands at the eye's
    /// mirror image, cut at the glass by an oblique near plane, and films into <see cref="Target"/> (linear HDR, no
    /// post-processing: the main camera's exposure and tone mapping come after); <see cref="View"/> — the mirror part's own
    /// mesh a hair in front of it — shows that picture through the mirror's state (fog, specks, cracks). Rendering only,
    /// every peer for its own eye; robots do not read it.
    /// </summary>
    [DefaultExecutionOrder(100)] // (after the player's own LateUpdate, which moves the view in a seat, carried or watching)
    public class LiveMirror : MonoBehaviour
    {
        /// <summary>
        /// The mirrors of each room of the house (the parts dressed with a mirror's picture, <see cref="LevelBuilder"/>): the
        /// glass and a point on its room's side (its room's middle: which side is the glass). A mirror of no room is never live.
        /// </summary>
        static readonly Dictionary<int, List<(Renderer glass, MeshFilter mesh, Vector3 front)>> s_InRoom = new();
        static readonly List<Renderer> s_Glass = new();

        /// <summary>
        /// Whoever looks out of a body (the local player) shows it whole while the reflection is filmed — head and all —
        /// and as before after (true, then false; <see cref="Player.PlayerController"/>).
        /// </summary>
        public static readonly Signal<bool> WholeBody = new();

        [Tooltip("The camera that films the reflection (off: it is switched on only while a mirror is shown)")] public Camera Mirror;
        [Tooltip("What shows the picture: the mirror part's own mesh, a hair in front of it")] public MeshFilter View;
        [Tooltip("The picture the camera films into (linear HDR)")] public RenderTexture Target;
        [Tooltip("How near a mirror must be to get the live picture, metres")] public float Reach = 4.5f;
        [Tooltip("How far the reflection's camera sees, metres (the room before the mirror)")] [SerializeField] internal float Sight = 18f;
        [Tooltip("How far in front of the mirror's face the picture is drawn, metres")] public float Lift = 0.002f;

        readonly List<MirrorMath.Face> m_Faces = new();
        readonly List<MeshFilter> m_Live = new();
        MeshRenderer m_ViewRenderer;
        bool m_Whole;

        static Camera s_Camera;

        /// <summary>Whether <paramref name="camera"/> films the live mirror's reflection (its lamps light without shadows: <see cref="LightBudget"/>; nothing is drawn through walls: <see cref="XrayPasses"/>).</summary>
        public static bool Films(Camera camera) => camera != null && camera == s_Camera;

        /// <summary>The plan room of the mirror being filmed this frame (the eye's own), −1 while none is.</summary>
        public static int Room { get; private set; } = -1;

        /// <summary>The house's mirrors (dev scenario "mirrors").</summary>
        public static IReadOnlyList<Renderer> Mirrors => s_Glass;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Clear();
            s_Camera = default;
            Room = -1;
        }

        /// <summary>Forgets the last house's mirrors (a new house is built).</summary>
        public static void Clear()
        {
            s_InRoom.Clear();
            s_Glass.Clear();
        }

        /// <summary>
        /// A mirror of the house: its glass part, a point in front of its glass (its room's middle) and its room (−1: none —
        /// then it is never live). Only from the eye's own room is a mirror filmed: one beyond a wall is never seen.
        /// </summary>
        public static void Add(Renderer glass, Vector3 front, int room)
        {
            if (glass == null) return;
            s_Glass.Add(glass);
            if (room < 0) return;
            if (!s_InRoom.TryGetValue(room, out var there)) s_InRoom[room] = there = new List<(Renderer, MeshFilter, Vector3)>();
            glass.TryGetComponent<MeshFilter>(out var mesh); // (once here: looked at every frame from its room)
            there.Add((glass, mesh, front));
        }

        void Awake()
        {
            if (View != null) m_ViewRenderer = View.GetComponent<MeshRenderer>();
            if (Mirror != null)
            {
                s_Camera = Mirror;
                Mirror.enabled = false;
                // a game camera, like the terminal feeds (not kept in the prefab): URP's full-screen features — the room's
                // bounce and fill, the gas — skip reflection cameras, and the mirror showed a darker room than it faces
                Mirror.cameraType = CameraType.Game;
            }
            if (m_ViewRenderer != null) m_ViewRenderer.enabled = false;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            Body(false);
        }

        // (after everything has moved, before the cameras render)
        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("LiveMirror.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            var eye = SceneQuery.ViewCamera();
            if (eye == null || Mirror == null || View == null || Target == null || m_ViewRenderer == null) { Show(null, default, null); return; }
            var at = eye.transform.position;
            // (only its own room's: another's is behind a wall)
            int room = ActiveLevel.Layout?.RoomAt(at)?.Id ?? -1;
            Room = -1;
            if (s_InRoom.Count == 0 || !s_InRoom.TryGetValue(room, out var here)) { Show(null, default, null); return; }
            m_Faces.Clear();
            m_Live.Clear();
            foreach (var (r, mf, front) in here)
            {
                // (hidden: a scan stands in for the piece, or the piece is gone)
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || mf == null || mf.sharedMesh == null) continue;
                // (the glass side is the room's: from the eye, an eye behind the mirror would turn it round)
                m_Faces.Add(MirrorMath.FaceOf(mf.sharedMesh.bounds, r.transform.localToWorldMatrix, front));
                m_Live.Add(mf);
            }
            float halfFov = 0.5f * Camera.VerticalToHorizontalFieldOfView(eye.fieldOfView, eye.aspect);
            int pick = MirrorMath.Pick(m_Faces, at, eye.transform.forward, halfFov, Reach);
            if (pick < 0) { Show(null, default, null); return; }
            Room = room;
            Show(m_Live[pick], m_Faces[pick], eye);
        }

        void Show(MeshFilter glass, MirrorMath.Face face, Camera eye)
        {
            if (glass == null)
            {
                if (Mirror != null && Mirror.enabled) Mirror.enabled = false;
                if (m_ViewRenderer != null && m_ViewRenderer.enabled) m_ViewRenderer.enabled = false;
                return;
            }
            // the picture: the mirror's own mesh, in its place, a hair towards the room
            var mesh = glass.sharedMesh;
            if (View.sharedMesh != mesh) View.sharedMesh = mesh;
            var t = glass.transform;
            View.transform.SetPositionAndRotation(t.position + face.Normal * Lift, t.rotation);
            View.transform.localScale = t.lossyScale;
            // the camera: the eye's mirror image, the same lens, cut at the glass
            var (position, rotation) = MirrorMath.Camera(eye.transform.position, eye.transform.rotation, face.Centre, face.Normal);
            Mirror.transform.SetPositionAndRotation(position, rotation);
            Mirror.fieldOfView = eye.fieldOfView;
            Mirror.aspect = eye.aspect;
            Mirror.nearClipPlane = eye.nearClipPlane;
            Mirror.farClipPlane = Sight;
            Cut(face.Centre, face.Normal, face.Radius, -0.003f);
            m_Glass = face;
            Mirror.targetTexture = Target;
            if (!Mirror.enabled) Mirror.enabled = true;
            if (!m_ViewRenderer.enabled) m_ViewRenderer.enabled = true;
        }

        /// <summary>How much longer the drawing lens is than <see cref="Sight"/> (the oblique near plane tilts its far plane in: from far off it stays beyond the room).</summary>
        const float FarStretch = 20f;

        /// <summary>
        /// The camera cut at the glass (<paramref name="point"/>, facing <paramref name="normal"/>): it draws through an
        /// oblique near plane there, but culls with a plain frustum from just short of the glass — culled with the oblique
        /// one, whose far plane tilts in close, lamps and things of the room were dropped, and the reflection came out dark.
        /// </summary>
        void Cut(Vector3 point, Vector3 normal, float radius, float offset)
        {
            float lens = Mirror.fieldOfView, aspect = Mirror.aspect;
            float glass = Mathf.Abs(Vector3.Dot(Mirror.transform.position - point, normal));
            // the camera's near as near as the nearest of the glass (its middle's depth less its reach along the view): what
            // stands right behind the glass is never before the near plane — the lamps' depth bins (Forward+) start there
            var forward = Mirror.transform.forward;
            float nearest = Vector3.Dot(point - Mirror.transform.position, forward) - radius * Vector3.ProjectOnPlane(forward, normal).magnitude;
            Mirror.nearClipPlane = Mathf.Max(Mirror.nearClipPlane, 0.95f * nearest);
            Mirror.farClipPlane = Sight * FarStretch;
            Mirror.projectionMatrix = MirrorMath.Oblique(Matrix4x4.Perspective(lens, aspect, Mirror.nearClipPlane, Mirror.farClipPlane),
                MirrorMath.ClipPlane(Mirror.worldToCameraMatrix, point, normal, offset));
            // culled with a plain frustum from half way to the glass to Sight (the oblique one's far plane tilts in close:
            // lamps and things of the room were dropped)
            Mirror.cullingMatrix = Matrix4x4.Perspective(lens, aspect, Mathf.Max(0.05f, 0.5f * glass), Sight) * Mirror.worldToCameraMatrix;
        }

        MirrorMath.Face m_Glass;
        static readonly int GasFromGlassId = Shader.PropertyToID("_GasFromGlass"), GasGlassNormalId = Shader.PropertyToID("_GasGlassNormal");

        /// <summary>The gas's start for the cameras that render next: the glass while the mirror's camera films (<see cref="LiveMirror"/>), the eye after.</summary>
        void GasFrom(ScriptableRenderContext context, bool glass)
        {
            var cmd = CommandBufferPool.Get();
            cmd.SetGlobalVector(GasFromGlassId, glass ? new Vector4(m_Glass.Centre.x, m_Glass.Centre.y, m_Glass.Centre.z, 1f) : Vector4.zero);
            cmd.SetGlobalVector(GasGlassNormalId, m_Glass.Normal);
            context.ExecuteCommandBuffer(cmd); // (in order with the camera's own work)
            CommandBufferPool.Release(cmd);
        }

        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != Mirror) return;
            GasFrom(context, true);
            Body(true);
        }

        void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != Mirror) return;
            GasFrom(context, false);
            Body(false);
        }

        void Body(bool whole)
        {
            if (m_Whole == whole) return;
            m_Whole = whole;
            WholeBody.Raise(whole);
        }
    }
}
