using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How eyes (robots, cameras, turrets, spiders) turn what they see into suspicion per second. The sensor's own speed
    /// (DetectionSpeed, DetectTime…) is multiplied by these factors (PerceptionConfig).
    /// </summary>
    [Serializable]
    public class VisionSettings
    {
        [Tooltip("Rate multiplier at the far end of the view range.")]
        [SerializeField] internal float FarFactor = 0.2f;
        [Tooltip("Rate multiplier right in front of the eye (grows with closeness squared).")]
        [SerializeField] internal float NearFactor = 2.2f;
        [Tooltip("A partly hidden body is noticed slower: rate × (visible share ^ this). 2 = 15% visible is 50 times slower.")]
        [SerializeField] internal float ExposurePower = 1.6f;
        [Tooltip("Less of the body than this share visible: not noticed at all.")]
        [SerializeField] internal float MinExposure = 0.12f;
        [Tooltip("Share of the half view angle (from the centre) that is seen at full speed.")]
        [SerializeField] internal float FullViewShare = 0.4f;
        [Tooltip("Rate multiplier at the edge of the view cone.")]
        [SerializeField] internal float EdgeOfViewFactor = 0.35f;
        [Tooltip("Rate multiplier for players outside the cone but close by (robots sense them within PeripheralDistance): " +
                 "sneaking up behind a robot to hack it should be possible.")]
        [SerializeField] internal float BehindFactor = 0.12f;
        [Tooltip("Outside the cone but close by, the rate falls from EdgeOfViewFactor at the cone's edge to BehindFactor this many " +
                 "degrees round from the robot's front (90 is its shoulder); past it is its back, which its own body hides.")]
        [SerializeField] internal float SideAngle = 130f;
        [Tooltip("In front of a robot and nearer to its eye than this (metres over the floor), crouching, standing still and the dark no longer hide a player.")]
        [SerializeField] internal float CloseAt = 0.8f;
        [Tooltip("Farther from its eye than this they hide as much as anywhere; between the two they hide less and less.")]
        [SerializeField] internal float CloseFrom = 2f;
        [Tooltip("Rate multiplier for a crouching player (robots and cameras; turrets and spiders have their own).")]
        public float CrouchFactor = 0.6f;
        [Tooltip("Robots see a crouching player only this share of their view distance.")]
        public float CrouchRangeFactor = 0.7f;
        [Tooltip("Rate multiplier for a player standing still.")]
        [SerializeField] internal float StillFactor = 0.6f;
        [Tooltip("Slower than this (m/s) counts as standing still.")]
        public float StillSpeed = 0.4f;
    }

    /// <summary>
    /// How light on the player changes how well eyes see them (PerceptionConfig). The light at the player is the sum of
    /// every lamp around (brightness / distance², cut by the lamp's range and cone, zero behind an obstacle), the moon
    /// where it shines in and the ambient light — the same lights the player sees on screen.
    /// </summary>
    [Serializable]
    public class IlluminationSettings
    {
        [Tooltip("Light at the player at or below which they are in full darkness.")]
        public float DarkLevel = 0.005f;
        [Tooltip("Light at the player at or above which they are fully lit.")]
        public float LitLevel = 0.12f;
        [Tooltip("Vision rate multiplier in full darkness (1 = darkness does not help).")]
        [SerializeField] internal float DarkFactor = 0.15f;
        [Tooltip("How much the scene's ambient light counts.")]
        public float AmbientWeight = 1f;

        [Header("Room lamps")]
        [Range(0f, 170f), Tooltip("The ceiling lamp is a spot shining straight down with this cone, degrees (a recessed panel's beam): one shadow map instead of a point light's six. 0 = a point light, as before. Robots read the lamp as drawn")]
        public float RoomLampCone = 0f;
        [Range(0f, 170f), Tooltip("Full brightness inside this cone, degrees; it fades out to RoomLampCone")]
        public float RoomLampInner = 130f;
        [Tooltip("The white of the house's ceiling lamps (sRGB): one kind of tube everywhere. In a house with a warm mood, this white in that mood.")]
        public Color LampWhite = new(1f, 0.96f, 0.9f);
        [Range(0f, 1f), Tooltip("How far each ceiling lamp's own colour (by its room's kind and its zone) goes to LampWhite: 0 keeps the rooms' and zones' colours, 1 - one white through the house. The colour's brightness is kept either way, so robots see the same.")]
        public float LampUnify = 1f;
        [Tooltip("The colour temperature the eye is adapted to (kelvin): a house's lamps of this temperature draw white, warmer ones warm (HouseLook → Light). 4500: a 4000 K tube draws the old lamp white")]
        public float LampAdapted = 4500f;
    }

    /// <summary>How sounds travel to microphones (PerceptionConfig).</summary>
    [Serializable]
    public class HearingSettings
    {
        [Header("Share of the loudness that passes through")]
        public float Wall = 0.35f;
        [Tooltip("A closed door (an open one lets everything through).")]
        public float Door = 0.6f;
        [Tooltip("A floor / ceiling slab between storeys.")]
        [SerializeField] internal float Slab = 0.3f;
        [Tooltip("Furniture and anything else solid.")]
        public float Furniture = 0.85f;

        [Header("Reaction")]
        [Tooltip("Quieter than this (0..1 at the listener) is not heard.")]
        public float MinLoudness = 0.05f;
        [Tooltip("Suspicion added by one noise at full loudness (a footstep right next to the robot).")]
        [SerializeField] internal float SuspicionPerNoise = 0.5f;
        [Tooltip("Share of a sound a thumper's muffling field lets through, made in it or heard in it (MuffleRules) — for the robots' ears and the players' alike.")]
        public float MuffleField = 0.06f;

        public float Transmission(SoundMaterial m) => m switch
        {
            SoundMaterial.Wall => Wall,
            SoundMaterial.Door => Door,
            SoundMaterial.Slab => Slab,
            _ => Furniture,
        };
    }

    /// <summary>Floor vibrations and motion sensors (PerceptionConfig).</summary>
    [Serializable]
    public class VibrationSettings
    {
        [Tooltip("Player speed (m/s) at which seismic and motion sensors work at their configured rate; faster is noticed faster.")]
        [SerializeField] internal float ReferenceSpeed = 4f;
        [Tooltip("Limits of the speed multiplier.")]
        [SerializeField] internal float MinSpeedFactor = 0.4f;
        [SerializeField] internal float MaxSpeedFactor = 1.8f;
    }

    /// <summary>One look of an eye at a player: everything the vision rate depends on.</summary>
    public struct Glimpse
    {
        public float Distance { get; init; }
        public float Range { get; init; }
        /// <summary>Share of the body the eye can see, 0..1 (<see cref="Perception.Exposure"/>).</summary>
        public float Exposure { get; init; }
        /// <summary>Angle from the centre of view divided by the half view angle: 0 centre, 1 edge, above 1 — outside (close behind).</summary>
        public float OffCentre;
        public bool Crouching { get; init; }
        public bool Moving { get; init; }
        /// <summary>Outside the cone (<see cref="OffCentre"/> above 1): 1 at its edge .. 0 behind the robot (<see cref="SensorMath.Beside"/>).</summary>
        public float Beside { get; init; }
        /// <summary>1 right before a robot's face .. 0: crouching, stillness and the dark hide that much less (<see cref="SensorMath.Closeness"/>).</summary>
        public float Close { get; init; }
        /// <summary>Light multiplier at the player (<see cref="Perception.LightFactor"/>): 1 fully lit, down to DarkFactor in darkness.</summary>
        public float Light { get; init; }
    }
}
