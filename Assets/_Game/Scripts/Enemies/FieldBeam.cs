using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Stealth.Enemies
{
    /// <summary>
    /// The light a seeing robot or a camera shines is its zone (the user 2026-12-19: «the light must match the zone exactly»):
    /// from the same lens, along the same axis, as wide and as far as the cone <see cref="FieldContours"/> draws, cut off at
    /// its edge. A light of its own shape (a wide spot pitched at the floor) lay beside the zone. The zone has no line of its own: the beam's edge is what shows where it ends.
    /// </summary>
    public static class FieldBeam
    {
        /// <summary>Full brightness inside this share of the cone; it ends with the zone, a soft edge and no more.</summary>
        public const float InnerShare = 0.98f;

        /// <summary>
        /// A robot's beam: what its lens sends out along its axis. Dim: it is the brightest part of the zone, and the zone is
        /// to be some seven times dimmer than it was (the user 2026-12-19, in two steps; measured by Tools/field_shots.sh).
        /// </summary>
        public const float RobotIntensity = 0.12f;

        /// <summary>
        /// The beam's shadows begin this far from the lens, metres: past the lens's own hood (a drone's shaded half its
        /// beam), well within a wall's thickness (a wall right before the lens still casts with its far face).
        /// </summary>
        public const float ShadowFrom = 0.19f;

        /// <summary>Gives <paramref name="light"/> the shape and the place of <paramref name="field"/> (a cone).</summary>
        public static void Shape(Light light, in FieldView field)
        {
            light.transform.SetPositionAndRotation(field.From, Quaternion.LookRotation(field.Forward));
            light.range = field.Range;
            light.spotAngle = field.Angle;
            light.innerSpotAngle = field.Angle * InnerShare;
            light.shadowNearPlane = ShadowFrom;
        }

        /// <summary>A robot's status light as its beam: shone while it sees (<paramref name="sees"/>), out with its zone.</summary>
        public static void Shine(Light light, bool sees, in FieldView field)
        {
            if (light.enabled != sees) light.enabled = sees;
            // (shaped even while out: LightBudget counts a light once, as it first finds it — one asleep on its dock too)
            Shape(light, field);
            light.intensity = RobotIntensity;
            // (it reaches across a room now, not to the floor before it: a room-sized light's map, as LightBudget counts it;
            // the pipeline lets it be set in play only)
            if (Application.isPlaying && light.TryGetComponent<UniversalAdditionalLightData>(out var data))
                data.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
        }
    }
}
