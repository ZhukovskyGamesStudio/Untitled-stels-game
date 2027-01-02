using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// What hangs and swings on Linus (a mug and keys on his backpack, the bottle cap on his kerchief): its transform is the clip point, its
    /// children the thing as it hangs at rest. After the animation it swings with his moves and with gravity
    /// (<see cref="DangleMath"/>), on every peer; purely visual.
    /// </summary>
    public class Dangle : MonoBehaviour
    {
        [Tooltip("From the clip point to the charm's centre, metres (the builder measures it).")]
        public float Length = 0.1f;
        [Tooltip("The way it hangs in the model's rest pose, in the parent's space: straight down, or along what it lies on (the builder sets it).")]
        [SerializeField] internal Vector3 RestDown = Vector3.down;
        [Tooltip("Out of what it lies on, in the parent's space: it does not swing into it (the builder sets it; zero: it hangs free).")]
        [SerializeField] internal Vector3 Off = Vector3.zero;

        Quaternion m_RestLocal;
        Vector3 m_RestDownLocal, m_Tip, m_Previous;
        bool m_Started;

        void Awake()
        {
            m_RestLocal = transform.localRotation;
            m_RestDownLocal = RestDown.sqrMagnitude > 1e-6f ? RestDown.normalized : Vector3.down;
        }

        void OnEnable() => m_Started = false;

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("Dangle.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            var parent = transform.parent;
            var rest = parent != null ? parent.TransformDirection(m_RestDownLocal).normalized : Vector3.down;
            var pivot = transform.position;
            if (!m_Started)
            {
                m_Tip = m_Previous = pivot + rest * Length;
                m_Started = true;
            }
            m_Tip = DangleMath.Step(pivot, rest, Length, m_Tip, ref m_Previous, Physics.gravity, Mathf.Min(Time.deltaTime, 0.05f), parent != null ? parent.TransformDirection(Off) : Off);
            var restWorld = parent != null ? parent.rotation * m_RestLocal : m_RestLocal;
            transform.rotation = Quaternion.FromToRotation(rest, (m_Tip - pivot).normalized) * restWorld;
        }
    }
}
