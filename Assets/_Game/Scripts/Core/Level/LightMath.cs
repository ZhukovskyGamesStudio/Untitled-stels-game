using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Light rules (pure, unit tested): flicker, URP-like falloff, how visible a lit / dark player is.</summary>
    public static class LightMath
    {
        /// <summary>Night: no light comes from nowhere. A closed room without lamps is pitch black.</summary>
        public static readonly Color NightAmbient = Color.black;
        /// <summary>Fog indoors (dark, only takes the distance away) and the gas outside.</summary>
        public static readonly Color NightFog = new(0.012f, 0.014f, 0.02f);
        public static readonly Color GasFog = new(0.33f, 0.37f, 0.3f);
        /// <summary>Exponential-squared density of the gas outside: ~95% fog at 1.5 m.</summary>
        public const float GasFogDensity = 1.15f;

        /// <summary>Intensity of a normal ceiling lamp (the panel glows fully at it).</summary>
        public const float RoomIntensity = 3.6f;
        /// <summary>Every lamp gets at least this during an alarm.</summary>
        public const float AlarmIntensity = 1.4f;
        /// <summary>Emission of a lit panel (HDR, catches the bloom).</summary>
        public const float PanelGlow = 2.2f;
        /// <summary>The hot middle of a soft lamp's diffuser, added over its even glow (linear: over 1 with the panel's own, it blooms a little).</summary>
        public const float CoreGlow = 1.1f;
        /// <summary>The glow added on the ceiling right round a soft lamp (linear): a little — the lamp's own light is on the ceiling there (<see cref="SoftCeilingShare"/>).</summary>
        public const float HaloGlow = 0.1f;
        /// <summary>
        /// How much of a soft lamp's light goes up, share of what goes down: its room's ceiling and the tops of its walls
        /// are lit by it — the room's own fill, cast with the lamp's shadows (a dark room next door gets none of it).
        /// </summary>
        public const float SoftCeilingShare = 0.35f;

        /// <summary>A lamp's cookie in a direction (pure): full down and sideways, <paramref name="up"/> of it above the horizon.</summary>
        public static float Cookie(float dirY, float up) => Mathf.Lerp(up, 1f, CookieUpFade(dirY));

        /// <summary>How much of a pooled lamp's light goes level with it, share of what goes straight down.</summary>
        public const float PoolSide = 0.42f;
        /// <summary>How much brighter a pooled lamp looks straight under itself than an even one (what its cookie takes from the sides, given back below).</summary>
        public const float PoolBoost = 1.4f;

        /// <summary>
        /// A pooled lamp's cookie in a direction (pure): a real ceiling panel throws most of its light down — full straight
        /// down, <see cref="PoolSide"/> of it level with the lamp, falling off between as a flat diffuser's does; above the
        /// horizon the soft lamp's share of that. A room lit by such lamps has pools of light and dimmer walls between them.
        /// </summary>
        public static float PoolCookie(float dirY, float up)
        {
            float down = Mathf.Clamp01(-dirY);
            return Cookie(dirY, up) * Mathf.Lerp(PoolSide, 1f, Mathf.Pow(down, 1.4f));
        }

        /// <summary>An additive glow's colour (linear, alpha 1): the lamp's colour at this strength.</summary>
        public static Vector4 Glow(Color linear, float strength) => new(linear.r * strength, linear.g * strength, linear.b * strength, 1f);

        /// <summary>Whether a room's lamps are on (pure): a room that started lit goes dark when switched, a dark one lights up.</summary>
        public static bool SwitchedOn(bool startedDark, bool switched) => startedDark == switched;

        /// <summary>Ceiling lamp cookie (pure): full light below the horizon, none straight up (dir.y = direction's height).</summary>
        public static float CookieUpFade(float dirY) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.2f, dirY));

        /// <summary>
        /// The intensity the game set (pure): if the light still holds what the style scale last wrote, the raw value is the
        /// remembered one; if anything else wrote to it since (lamp logic, flicker, alarm, a prefab), that new value is raw.
        /// </summary>
        public static float RawIntensity(float current, float lastRaw, float lastShown) =>
            lastRaw >= 0f && Mathf.Abs(current - lastShown) < 1e-4f ? lastRaw : current;

        /// <summary>Broken fluorescent tube: mostly on, with short irregular drop-outs. Returns 0..1.</summary>
        public static float Flicker(float t)
        {
            float n = Mathf.PerlinNoise(t * 3.1f, 0.37f);
            float burst = Mathf.PerlinNoise(t * 17f, 5.1f);
            return n < 0.3f ? (burst > 0.5f ? 0.05f : 0.6f) : 1f;
        }

        /// <summary>
        /// How a point / spot light fades with distance, as URP draws it: inverse square, smoothly cut to 0 at the range.
        /// </summary>
        public static float Attenuation(float distance, float range)
        {
            if (range <= 0f || distance >= range) return 0f;
            float d2 = distance * distance;
            float f = d2 / (range * range);
            float smooth = Mathf.Clamp01(1f - f * f);
            return smooth * smooth / Mathf.Max(d2, 0.25f); // closer than 0.5 m counts as 0.5 m: no infinite hot spots
        }

        /// <summary>Spot cone: 1 inside the inner angle, fading to 0 at the outer one (degrees, full angles).</summary>
        public static float SpotFactor(float angleFromAxis, float innerAngle, float outerAngle)
        {
            float cosA = Mathf.Cos(angleFromAxis * Mathf.Deg2Rad);
            float cosOuter = Mathf.Cos(outerAngle * 0.5f * Mathf.Deg2Rad);
            float cosInner = Mathf.Cos(Mathf.Min(innerAngle, outerAngle - 0.1f) * 0.5f * Mathf.Deg2Rad);
            float t = Mathf.Clamp01((cosA - cosOuter) / Mathf.Max(cosInner - cosOuter, 1e-4f));
            return t * t;
        }
    }
}
