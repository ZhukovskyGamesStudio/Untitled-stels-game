using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.UI
{
    /// <summary>
    /// The character editor's stage (prefab UI/LookStage, put far from everything while the editor is open): the template
    /// person on a spot, in the character's outfit and painted as in a game, the player's look on it, standing in its Idle,
    /// turned by dragging the picture; its camera draws into the render texture the editor page shows.
    /// </summary>
    [DefaultExecutionOrder(100)] // (after HumanRig's LateUpdate: the feet are on the floor, the head where it will be drawn)
    public class HumanLookStage : MonoBehaviour
    {
        public Camera Camera;
        [Tooltip("Where the person stands (the turn of the drag is this spot's)")]
        [SerializeField] internal Transform Spot;
        [Tooltip("Degrees the person turns per pixel dragged")]
        [SerializeField] internal float TurnPerPixel = 0.4f;
        [Tooltip("The camera for the whole person: where it stands (the stage's space) and its field of view")]
        [SerializeField] internal Vector3 WholeAt = new(0f, 1.0f, 5.8f);
        [SerializeField] internal float WholeFov = 23f;
        [Tooltip("The camera for the face: where it stands and its field of view (it looks at the head, wherever the height put it)")]
        [SerializeField] internal Vector3 FaceAt = new(0f, 1.62f, 2.6f);
        [SerializeField] internal float FaceFov = 9f;

        /// <summary>The camera on the face (true) or on the whole person.</summary>
        public bool Close { get; private set; }

        /// <summary>The camera on the face or on the whole person.</summary>
        public void Frame(bool close)
        {
            Close = close;
            Camera.fieldOfView = close ? FaceFov : WholeFov;
            Camera.transform.localPosition = close ? FaceAt : WholeAt;
            Aim();
        }

        /// <summary>The face's camera at the head's bone, wherever the height and the take put it (FaceAt.y without a rig).</summary>
        public void Aim()
        {
            if (Close)
            {
                var at = m_Rig != null && m_Rig.HeadBone != null ? new Vector3(0f, transform.InverseTransformPoint(m_Rig.HeadBone.position).y + 0.07f, 0f) : new Vector3(0f, FaceAt.y, 0f);
                Camera.transform.localPosition = new Vector3(FaceAt.x, at.y, FaceAt.z);
                Camera.transform.localRotation = Quaternion.LookRotation(at - Camera.transform.localPosition);
            }
            else Camera.transform.localRotation = Quaternion.Euler(2f, 180f, 0f);
        }

        HumanRig m_Rig;
        Department m_Department = (Department)(-1);

        /// <summary>The department's person on the stage now (what an untouched look wears).</summary>
        public HumanLook Preset => m_Rig != null ? m_Rig.PresetLook : default;

        /// <summary>The preset's hair and eye colours (an untouched look's: the editor writes them out as choices).</summary>
        public Color PresetHair => m_Rig != null ? m_Rig.PresetHairColour : Color.black;
        public Color PresetIris => m_Rig != null ? m_Rig.PresetIrisColour : Color.black;

        /// <summary>The template person's own outfit (what an untouched slot of the look wears).</summary>
        public System.Collections.Generic.IReadOnlyList<string> Template => VisualStyles.OutfitFor(m_Department);

        /// <summary>The person of a department (made anew only when it changes) with the look and its outfit on it.</summary>
        public void Show(Department department, HumanLook look)
        {
            if (department != m_Department || m_Rig == null)
            {
                if (m_Rig != null)
                {
                    if (Application.isPlaying) Destroy(m_Rig.gameObject);
                    else DestroyImmediate(m_Rig.gameObject);           // (the editor's pictures: HumanLookSheet)
                }
                m_Rig = null;
                m_Department = department;
                var prefab = VisualStyles.PlayerRigFor(department);
                if (prefab == null) return;
                var go = Instantiate(prefab, Spot);
                go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                m_Rig = go.GetComponent<HumanRig>();
                if (m_Rig != null && m_Rig.Animator != null) m_Rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if (m_Rig != null)
            {
                var worn = HumanLookRules.Resolve(look, m_Rig.PresetLook);
                if (m_Rig.TryGetComponent<HumanWardrobe>(out var wardrobe))
                    wardrobe.Dress(HumanLookRules.Outfit(look, Template), VisualStyles.Wardrobe, HumanLookRules.HairItem(worn));
                PlayerPaint.Paint(m_Rig.transform, 0, PlayerLooks.ClothesColor(wardrobe != null ? wardrobe.ItemIn("top") : HumanLookRules.WornIn(look, 0, Template)));
                m_Rig.ApplyLook(worn);
            }
            Aim();
        }

        /// <summary>The person turned by a drag over the picture.</summary>
        public void Turn(float pixels) => Spot.Rotate(0f, -pixels * TurnPerPixel, 0f, Space.Self);

        void OnEnable()
        {
            foreach (var l in GetComponentsInChildren<Light>(true)) ShadowLights.Meet(l);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("HumanLookStage.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            // standing in its Idle: nothing held, nowhere to go
            if (m_Rig != null) m_Rig.Pose(0f, false, false, 0f);
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("HumanLookStage.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            Aim();
        }
    }
}
