using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How strongly each sensor channel notices a player (pure, unit tested). Nothing is all-or-nothing: the worse a sensor
    /// sees, hears or feels a player, the slower its suspicion grows.
    /// </summary>
    public static class SensorMath
    {
        static readonly VisionSettings s_Vision = new();
        static readonly HearingSettings s_Hearing = new();
        static readonly VibrationSettings s_Vibration = new();
        static readonly IlluminationSettings s_Illumination = new();

        // ------------------------------------------------------------------ eyes

        /// <summary>Closer is faster: from <see cref="VisionSettings.FarFactor"/> at the range to <see cref="VisionSettings.NearFactor"/> up close.</summary>
        public static float DistanceFactor(float distance, float range, VisionSettings v = null)
        {
            v ??= s_Vision;
            float closeness = 1f - Mathf.Clamp01(distance / Mathf.Max(range, 0.01f));
            return Mathf.Lerp(v.FarFactor, v.NearFactor, closeness * closeness);
        }

        /// <summary>A partly hidden body is noticed much slower; a sliver of it — not at all.</summary>
        public static float ExposureFactor(float exposure, VisionSettings v = null)
        {
            v ??= s_Vision;
            return exposure < v.MinExposure ? 0f : Mathf.Pow(Mathf.Clamp01(exposure), v.ExposurePower);
        }

        /// <summary>Full speed in the middle of the view, slower towards its edge, slower still at the sides and least of all behind (outside the cone only close by).</summary>
        public static float ViewFactor(float offCentre, float beside, VisionSettings v = null)
        {
            v ??= s_Vision;
            if (offCentre > 1f) return Mathf.Lerp(v.BehindFactor, v.EdgeOfViewFactor, beside);
            return Mathf.Lerp(1f, v.EdgeOfViewFactor, Mathf.InverseLerp(v.FullViewShare, 1f, offCentre));
        }

        /// <summary>
        /// How far off the centre of a robot's view something lies, in half view angles (<see cref="Glimpse.OffCentre"/>).
        /// A cone from the lens; but a level eye tips down to what is close by (<paramref name="near"/>): only the turn to it
        /// counts then. A tall guard's cone passed over the head of whoever crouched at its feet, and it noticed them no
        /// better than someone behind its back (the user, 2026-12-24).
        /// </summary>
        public static float OffCentre(Vector3 forward, Vector3 to, float halfAngle, bool near)
        {
            if (near) forward.y = to.y = 0f;
            return to.sqrMagnitude < 1e-4f ? 0f : Vector3.Angle(forward, to) / Mathf.Max(halfAngle, 1f);
        }

        /// <summary>1 up to the edge of the view, 0 from <see cref="VisionSettings.SideAngle"/> degrees off: how far a robot still has a player at its side.</summary>
        public static float Beside(float offCentre, float halfAngle, VisionSettings v = null)
        {
            v ??= s_Vision;
            return Mathf.InverseLerp(Mathf.Max(v.SideAngle, halfAngle + 1f), halfAngle, offCentre * halfAngle);
        }

        /// <summary>
        /// 1 for a player right before a robot's face, 0 from <see cref="VisionSettings.CloseFrom"/> metres on and behind it:
        /// how much less crouching, standing still and the dark hide them (<see cref="Glimpse.Close"/>).
        /// </summary>
        public static float Closeness(float flatDistance, float beside, VisionSettings v = null)
        {
            v ??= s_Vision;
            return Mathf.InverseLerp(v.CloseFrom, v.CloseAt, flatDistance) * beside;
        }

        /// <summary>
        /// Multiplier of an eye's own speed for this look: distance × visible share × place in the view × stance × motion × light.
        /// <paramref name="crouchFactor"/> &lt; 0 takes <see cref="VisionSettings.CrouchFactor"/>.
        /// </summary>
        public static float VisionFactor(in Glimpse g, float crouchFactor = -1f, VisionSettings v = null)
        {
            v ??= s_Vision;
            float crouch = g.Crouching ? (crouchFactor >= 0f ? crouchFactor : v.CrouchFactor) : 1f;
            return DistanceFactor(g.Distance, g.Range, v) * ExposureFactor(g.Exposure, v) * ViewFactor(g.OffCentre, g.Beside, v)
                   * Mathf.Lerp(crouch * (g.Moving ? 1f : v.StillFactor) * g.Light, 1f, g.Close);
        }

        /// <summary>
        /// Vision multiplier for the light at the player: <see cref="IlluminationSettings.DarkFactor"/> in darkness,
        /// 1 when fully lit, smooth in between.
        /// </summary>
        public static float LightFactor(float illumination, IlluminationSettings s = null)
        {
            s ??= s_Illumination;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.DarkLevel, s.LitLevel, illumination));
            return Mathf.Lerp(s.DarkFactor, 1f, t);
        }

        /// <summary>0 in darkness .. 1 fully lit: how visible light makes the player (HUD).</summary>
        public static float Visibility(float lightFactor, IlluminationSettings s = null)
        {
            s ??= s_Illumination;
            return Mathf.InverseLerp(s.DarkFactor, 1f, lightFactor);
        }

        // ------------------------------------------------------------------ ears

        /// <summary>
        /// Loudness at the listener, 0..1: fades with distance up to <paramref name="hearingRadius"/>, then whatever walls let through.
        /// </summary>
        public static float Loudness(float distance, float hearingRadius, float transmission) =>
            hearingRadius <= 0f ? 0f : Mathf.Clamp01(1f - distance / hearingRadius) * Mathf.Clamp01(transmission);

        /// <summary>Share of the loudness that passes through these materials (each one muffles it further).</summary>
        public static float Transmission(IEnumerable<SoundMaterial> between, HearingSettings h = null)
        {
            h ??= s_Hearing;
            float t = 1f;
            foreach (var m in between) t *= h.Transmission(m);
            return t;
        }

        /// <summary>
        /// The share of a sound that passes what stands on its way, by where along the line each blocker was met
        /// (<paramref name="at"/>, metres) and what that one lets through (<paramref name="through"/>); the first
        /// <paramref name="n"/> of each are used, and sorted in place. Blockers met within <see cref="LayerDepth"/> of the first
        /// of a layer are one layer — a wall of a block, its plaster faces and its skirting is one wall, not four (the play of
        /// 2026-12-17: a teammate one wall away was a murmur, every wall counted for two or three) — and the layer lets
        /// through what its densest blocker does.
        /// </summary>
        public static float Layers(float[] at, float[] through, int n, float depth = LayerDepth)
        {
            for (int i = 1; i < n; i++) // (a handful: insertion sort by the distance)
            {
                float a = at[i], b = through[i];
                int j = i - 1;
                for (; j >= 0 && at[j] > a; j--) { at[j + 1] = at[j]; through[j + 1] = through[j]; }
                at[j + 1] = a;
                through[j + 1] = b;
            }
            float t = 1f;
            for (int i = 0; i < n;)
            {
                float start = at[i], least = through[i++];
                for (; i < n && at[i] - start <= depth; i++) least = Mathf.Min(least, through[i]);
                t *= least;
            }
            return t;
        }

        /// <summary>Blockers this close one behind another are one layer for sound (a wall is 0.3 m thick), metres.</summary>
        public const float LayerDepth = 0.45f;

        /// <summary>Suspicion a single noise adds (quieter than <see cref="HearingSettings.MinLoudness"/> — none).</summary>
        public static float NoiseSuspicion(float loudness, HearingSettings h = null)
        {
            h ??= s_Hearing;
            return loudness < h.MinLoudness ? 0f : loudness * h.SuspicionPerNoise;
        }

        // ------------------------------------------------------------------ floor and motion

        /// <summary>Faster players shake the floor / trip motion sensors harder.</summary>
        public static float SpeedFactor(float playerSpeed, VibrationSettings s = null)
        {
            s ??= s_Vibration;
            return Mathf.Clamp(playerSpeed / Mathf.Max(s.ReferenceSpeed, 0.01f), s.MinSpeedFactor, s.MaxSpeedFactor);
        }

        /// <summary>Motion sensor: faster movement, closer and more of the body in view — faster alarm.</summary>
        public static float MotionRate(float detectionRate, float playerSpeed, float distance, float range, float exposure,
            VibrationSettings s = null, VisionSettings v = null) =>
            detectionRate * SpeedFactor(playerSpeed, s) * Mathf.Lerp(0.5f, 1.5f, 1f - Mathf.Clamp01(distance / range)) * ExposureFactor(exposure, v);

        /// <summary>
        /// Whether the line from the eye to a point goes through one of these walls (pure): the point lies behind the wall's
        /// face and the line crosses the face within the wall's own extent — a doorway further along the same line, past the
        /// wall's end, still lets the eye through.
        /// </summary>
        public static bool BehindAny(Vector3 eye, Vector3 point, System.Collections.Generic.IReadOnlyList<MountWall> walls)
        {
            if (walls == null) return false;
            for (int i = 0; i < walls.Count; i++)
            {
                var w = walls[i];
                float d = w.Face.GetDistanceToPoint(point), e = w.Face.GetDistanceToPoint(eye);
                if (d >= -0.05f || e <= d) continue;
                var c = eye + (point - eye) * (Mathf.Max(0f, e) / (e - d));
                const float slack = 0.15f;
                if (c.x >= w.Extent.min.x - slack && c.x <= w.Extent.max.x + slack && c.z >= w.Extent.min.z - slack && c.z <= w.Extent.max.z + slack)
                    return true;
            }
            return false;
        }
    }

    /// <summary>A wall a device hangs by: its face (normal into the device's room) and the box it fills (<see cref="SensorMath.BehindAny"/>).</summary>
    public readonly struct MountWall
    {
        public readonly Plane Face;
        public readonly Bounds Extent;

        public MountWall(Plane face, Bounds extent)
        {
            Face = face;
            Extent = extent;
        }
    }
}
