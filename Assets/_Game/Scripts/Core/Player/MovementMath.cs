using UnityEngine;

namespace Stealth.Player
{
    /// <summary>Pure movement helpers (unit tested). All velocities are horizontal unless stated otherwise.</summary>
    public static class MovementMath
    {
        /// <summary>
        /// Moves the horizontal velocity towards <paramref name="wishDir"/> * <paramref name="wishSpeed"/>.
        /// Uses <paramref name="accel"/> while speeding up / turning and <paramref name="decel"/> when there is no input
        /// or when moving faster than wished (e.g. after releasing sprint).
        /// </summary>
        public static Vector3 Accelerate(Vector3 velocity, Vector3 wishDir, float wishSpeed, float accel, float decel, float dt)
        {
            velocity.y = 0f;
            var target = wishDir.sqrMagnitude > 1e-4f ? wishDir.normalized * wishSpeed : Vector3.zero;
            bool slowingDown = target.sqrMagnitude < 1e-4f || velocity.magnitude > wishSpeed + 0.01f;
            float rate = slowingDown ? decel : accel;
            return Vector3.MoveTowards(velocity, target, rate * dt);
        }

        /// <summary>Time needed to reach <paramref name="fraction"/> of the target speed from rest.</summary>
        public static float TimeToReach(float speed, float accel, float fraction = 0.9f) => speed * fraction / accel;

        /// <summary>Coyote time + input buffering: jump if we were grounded recently and the press is still queued.</summary>
        public static bool CanJump(float now, float lastGroundedTime, float jumpQueuedUntil, float coyoteTime) =>
            now - lastGroundedTime <= coyoteTime && now <= jumpQueuedUntil;

        /// <summary>Initial vertical speed for a jump of the given height.</summary>
        public static float JumpVelocity(float height, float gravity) => Mathf.Sqrt(2f * Mathf.Abs(gravity) * height);

        /// <summary>The longest step a spring is solved in, seconds.</summary>
        const float LongestSpringStep = 1f / 50f;

        /// <summary>Critically-damped-ish spring step used for camera dips. Returns the new position.</summary>
        public static float SpringStep(float x, ref float velocity, float target, float frequency, float damping, float dt)
        {
            // (in short steps: in one step a frame of 0.1 s and longer threw a stiff spring ever farther, to NaN — a stall left the
            // player's head at NaN for good, 2026-12-20)
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / LongestSpringStep));
            dt /= steps;
            float omega = 2f * Mathf.PI * frequency;
            for (int i = 0; i < steps; i++)
            {
                float accel = omega * omega * (target - x) - 2f * damping * omega * velocity;
                velocity += accel * dt;
                x += velocity * dt;
            }
            return x;
        }

        /// <summary>Camera shake angles (degrees) for a trauma level 0..1; quadratic falloff feels punchy but short.</summary>
        public static Vector3 Shake(float trauma, float time, float maxAngle)
        {
            float k = trauma * trauma * maxAngle;
            return new Vector3(
                (Mathf.PerlinNoise(time * 25f, 0.1f) * 2f - 1f) * k,
                (Mathf.PerlinNoise(0.3f, time * 25f) * 2f - 1f) * k,
                (Mathf.PerlinNoise(time * 25f, 7.7f) * 2f - 1f) * k * 0.5f);
        }

        /// <summary>Head bob offset (x = sideways, y = up) for a phase in radians and amplitude in meters.</summary>
        public static Vector2 HeadBob(float phase, float amplitude) =>
            new(Mathf.Sin(phase) * amplitude * 0.5f, Mathf.Abs(Mathf.Sin(phase)) * amplitude - amplitude * 0.5f);
    }
}
