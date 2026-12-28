using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The gate across the sewer between the car and the stretch the house's exit drops into (prefab Level/SewerGate):
    /// the team comes down on the far side, pulls the lever (<see cref="GateLever"/>) and the shutter rolls up so the car
    /// can drive through. Every peer shows it from the replicated state (<see cref="World"/>); the shutter blocks the car
    /// and the players until it is mostly up.
    /// </summary>
    public class SewerGate : MonoBehaviour
    {
        [Tooltip("The shutter: it slides up by its height.")]
        [SerializeField] internal Transform Door;
        [SerializeField] internal Collider DoorCollider;
        [Tooltip("The lever's handle: it is pulled down when the gate opens.")]
        [SerializeField] internal Transform Handle;
        [Tooltip("The middle of the handle's grip, a bar along its X; +Z out of the jamb.")]
        [SerializeField] internal Transform Grip;
        [SerializeField] internal Light[] HazardLights;
        [Tooltip("The spot over the lever: red while the gate is shut, green once it opens.")]
        [SerializeField] internal Light LeverLight;
        [Tooltip("The lever's caged bulb: lit in its light's colour.")]
        [SerializeField] internal Renderer LeverBulb;

        MaterialPropertyBlock m_BulbTint;


        public const float Lift = 3.4f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");

        /// <summary>The handle is pulled this far down, degrees, in this long, seconds.</summary>
        const float HandleTurn = 70f, HandleTime = 0.4f;

        /// <summary>How far the lever is pulled down, 0…1.</summary>
        internal float LeverDown => m_Lever.Smooth;

        OpenTween m_Open, m_Lever;
        Vector3 m_Closed;
        Quaternion m_HandleRest;

        void Awake()
        {
            if (Door != null) m_Closed = Door.localPosition;
            if (Handle != null) m_HandleRest = Handle.localRotation;
        }

        KeyWatch m_Watch;
        WhileMoving m_Roll;
        bool m_LeverOpen;

        void OnEnable()
        {
            (m_Watch ??= new KeyWatch(this, Follow)).Set(OpenKeys.Gate);
            Follow();
        }

        void OnDisable()
        {
            m_Watch?.Stop();
            m_Roll?.Stop();
        }

        /// <summary>The gate got another word: the shutter, the handle and the hazard lights follow it until it stands.</summary>
        void Follow() => (m_Roll ??= new WhileMoving(this, Step)).Wake();

        /// <summary>One frame of the roll; false once the shutter stands all the way where the word wants it.</summary>
        bool Step()
        {
            bool open = World.IsOpened(OpenKeys.Gate);
            if (m_Open.Step(open, Time.deltaTime, 2f) == OpenMove.StartedOpening)
                Audio.Sfx.At(Audio.Sfx.Bank?.GateOpen, transform.position + Vector3.up * 2f, 1f, Audio.Sfx.Group.Items);
            if (Door != null) Door.localPosition = m_Closed + Vector3.up * Lift * m_Open.Smooth;
            if (DoorCollider != null) DoorCollider.enabled = m_Open.Value < 0.6f;
            m_Lever.Step(open, Time.deltaTime, HandleTime);
            if (Handle != null) Handle.localRotation = m_HandleRest * Quaternion.Euler(HandleTurn * m_Lever.Smooth, 0f, 0f);
            if (HazardLights != null)
                foreach (var l in HazardLights)
                    if (l != null) LightSource.SetIntensity(l, !m_Open.Settled ? 3f * (Mathf.Sin(Time.time * 10f) > 0f ? 1f : 0.1f) : 0f);
            return open ? m_Open.Value < 1f : m_Open.Value > 0f; // (a paused frame moves nothing: still on its way)
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("SewerGate.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (LeverLight == null) return;
            bool open = World.IsOpened(OpenKeys.Gate);
            if (open && m_LeverOpen) return; // (steady green, shown already)
            m_LeverOpen = open;
            // a slow pulse while shut draws the eye; steady green once open
            LeverLight.color = open ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.25f, 0.15f);
            float shine = open ? 1.5f : 3f + 1.5f * Mathf.Sin(Time.time * 3f);
            LightSource.SetIntensity(LeverLight, shine);
            if (LeverBulb != null)
            {
                m_BulbTint ??= new MaterialPropertyBlock();
                var c = LeverLight.color;
                m_BulbTint.SetColor(BaseColorId, c);
                m_BulbTint.SetColor(EmissionId, c * (0.6f + 0.25f * shine));
                LeverBulb.SetPropertyBlock(m_BulbTint);
            }
        }
    }
}
