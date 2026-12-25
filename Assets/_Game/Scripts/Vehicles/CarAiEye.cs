using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The AI's eye by the van's ceiling (Tools/Blender/van_interior.py ai_eye()): it turns after whoever is nearest to it in the
    /// car, a little late, and looks down the walkway when nobody is there. A look only: it sees nothing for the game. It hangs
    /// under the model, so a mirrored car has it at the other wall.
    /// </summary>
    public class CarAiEye : MonoBehaviour
    {
        [SerializeField] internal Car Car;
        [Tooltip("Which way its lens looks unturned, its parent's space.")]
        [SerializeField] internal Vector3 Lens = Vector3.left;
        [Tooltip("Where it looks with nobody in the car, its parent's space.")]
        [SerializeField] internal Vector3 Rest = new Vector3(-0.75f, -0.35f, -0.9f);

        /// <summary>How quickly it follows, a share a second; how far down and up it can tip, degrees.</summary>
        const float Follows = 2.6f, Down = 70f, Up = 12f;
        /// <summary>The height it looks at on a player, metres over the feet.</summary>
        const float LooksAt = 1.45f;

        Vector3 m_Look;

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("CarAiEye.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            var parent = transform.parent;
            if (parent == null) return;
            var to = Rest;
            float nearest = float.PositiveInfinity;
            if (Car != null)
                foreach (var p in PlayerController.All)
                {
                    if (p == null || !p.InCar && Car.SeatOf(p.ClientId) < 0) continue;
                    var way = p.transform.position + Vector3.up * LooksAt - transform.position;
                    if (way.sqrMagnitude >= nearest) continue;
                    nearest = way.sqrMagnitude;
                    to = parent.InverseTransformVector(way); // (through the parent's scale: a mirrored model turns it the right way)
                }
            if (m_Look == Vector3.zero) m_Look = Rest.normalized;
            m_Look = Vector3.Slerp(m_Look, to.normalized, 1f - Mathf.Exp(-Follows * Time.deltaTime));
            transform.localRotation = Turn(Lens, m_Look);
        }

        /// <summary>
        /// The turn that points <paramref name="lens"/> (level) along <paramref name="look"/> (pure): about the vertical, then
        /// tipped down or up within its bracket's reach — never rolled over.
        /// </summary>
        internal static Quaternion Turn(Vector3 lens, Vector3 look)
        {
            float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg - Mathf.Atan2(lens.x, lens.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(look.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, -Up, Down);
            var side = Vector3.Cross(Vector3.up, lens).normalized;
            return Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, side);
        }
    }
}
