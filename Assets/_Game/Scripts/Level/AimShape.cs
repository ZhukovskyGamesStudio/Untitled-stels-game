using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The zone the crosshair must cross for the player to be looking at a thing worked at by hand (<see cref="IReachTarget"/>),
    /// and what a device without a body is found by: a trigger capsule on the layer <see cref="LevelMetrics.AimLayer"/>, which
    /// only <see cref="ReachSearch"/> and <see cref="Enemies.Detector.Around"/> ask for. A child of the thing (or of the part it
    /// rides on: a door's leaf), put into its prefab by the asset builder from the thing's own <see cref="IReachTarget.AimSpan"/>;
    /// a thing whose span changes fits it again itself.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AimShape : MonoBehaviour
    {
        [Tooltip("The thing looked at through this zone.")]
        public Component Of;
        [SerializeField] internal CapsuleCollider Shape;

        /// <summary>The zone as it lies in the world now.</summary>
        internal (Vector3 from, Vector3 to, float radius) Span
        {
            get
            {
                var s = transform.lossyScale;
                float radius = Shape.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
                var half = transform.up * Mathf.Max(0f, Shape.height * Mathf.Abs(s.y) * 0.5f - radius);
                return (transform.position - half, transform.position + half, radius);
            }
        }

        /// <summary>Put over this span of the world (from, to, radius), whatever the scale of what it hangs on.</summary>
        internal void Fit((Vector3 from, Vector3 to, float radius) span)
        {
            var along = span.to - span.from;
            float length = along.magnitude;
            transform.SetPositionAndRotation((span.from + span.to) * 0.5f, length > 1e-4f ? Quaternion.FromToRotation(Vector3.up, along) : Quaternion.identity);
            var s = transform.lossyScale;
            Shape.radius = span.radius / Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z), 1e-4f);
            Shape.height = (length + 2f * span.radius) / Mathf.Max(Mathf.Abs(s.y), 1e-4f);
        }

        /// <summary>Met by the crosshair or not (an open door's doorway is not the door).</summary>
        internal void Show(bool on)
        {
            if (Shape.enabled != on) Shape.enabled = on;
        }
    }
}
