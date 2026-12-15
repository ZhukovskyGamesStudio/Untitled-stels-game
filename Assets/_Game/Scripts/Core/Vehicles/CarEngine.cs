using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// What the car's engine and its driver's feet are doing, from how the car moves (pure, unit tested): the gear and the
    /// revs, the three pedals, the temperature. The driver's peer knows the pedals he presses; every other peer — and
    /// everyone on the drive between houses, which the clock moves — reads them off the car's speed. The dash shows it
    /// (<c>CarDash</c>: the needles, the pedals), the engine's sound follows the revs.
    /// </summary>
    public sealed class CarEngine
    {
        /// <summary>The revs standing still, thousands a minute; a gear is changed up at <see cref="ShiftRevs"/>.</summary>
        public const float IdleRevs = 0.85f, ShiftRevs = 4.4f;

        /// <summary>Each gear's top speed as a share of the car's.</summary>
        static readonly float[] GearTops = { 0.28f, 0.58f, 1f };

        /// <summary>A gear is left downwards only this far under the one below's top (no hunting between two at their border).</summary>
        const float Hysteresis = 0.05f;

        /// <summary>How long the clutch is down while the gear changes, seconds.</summary>
        const float ShiftTime = 0.35f;

        /// <summary>How fast the revs follow (1/s), and how fast a foot presses or lets go a pedal (its whole way, 1/s).</summary>
        const float RevsEase = 7f, PedalRate = 6f;

        /// <summary>The engine warms up from cold to its middle in this many seconds.</summary>
        const float WarmUp = 90f;

        /// <summary>The speed changes slower than this read as the pedal held steady, m/s².</summary>
        const float SteadyAccel = 0.6f;

        float m_Last, m_Accel, m_ShiftLeft;

        /// <summary>The gear, 0 the first.</summary>
        public int Gear { get; private set; }
        /// <summary>Thousands a minute (0: stopped).</summary>
        public float Revs { get; private set; }
        /// <summary>How far each pedal is down, 0…1.</summary>
        public float Gas { get; private set; }
        public float Brake { get; private set; }
        public float Clutch { get; private set; }
        /// <summary>The temperature gauge's share, 0 cold … 1 boiling (it settles in the middle).</summary>
        public float Heat { get; private set; } = 0.15f;

        /// <summary>The revs between idle and the gear change, 0…1 (the engine's sound).</summary>
        public float Load => Mathf.Clamp01((Revs - IdleRevs) / (ShiftRevs - IdleRevs));

        /// <summary>One step. <paramref name="input"/>: what the driver presses, where that is known; null — read off the speed.</summary>
        public void Step(float speed, float maxSpeed, bool running, CarInput? input, float dt)
        {
            if (dt <= 0f) return;
            float now = Mathf.Abs(speed), top = Mathf.Max(0.1f, maxSpeed);
            m_Accel = Mathf.Lerp(m_Accel, (now - m_Last) / dt, 1f - Mathf.Exp(-8f * dt));
            m_Last = now;
            int gear = GearFor(now / top, Gear);
            if (gear != Gear) { Gear = gear; m_ShiftLeft = ShiftTime; }
            m_ShiftLeft = Mathf.Max(0f, m_ShiftLeft - dt);

            var (gas, brake) = !running ? (0f, 0f) : input is CarInput pressed ? Pressed(pressed, speed) : Read(now, m_Accel);
            bool shifting = running && m_ShiftLeft > 0f;
            if (shifting) gas = 0f;
            Gas = Mathf.MoveTowards(Gas, gas, PedalRate * dt);
            Brake = Mathf.MoveTowards(Brake, brake, PedalRate * dt);
            Clutch = Mathf.MoveTowards(Clutch, shifting ? 1f : 0f, PedalRate * dt);

            Revs = Mathf.Lerp(Revs, running ? RevsAt(now / top, Gear, Gas) : 0f, 1f - Mathf.Exp(-RevsEase * dt));
            Heat = Mathf.MoveTowards(Heat, running ? 0.5f : 0.15f, 0.35f / WarmUp * dt);
        }

        /// <summary>The gear for a speed (a share of the top one), from the gear it is in now.</summary>
        public static int GearFor(float share, int now)
        {
            int gear = Mathf.Clamp(now, 0, GearTops.Length - 1);
            while (gear < GearTops.Length - 1 && share > GearTops[gear]) gear++;
            while (gear > 0 && share < GearTops[gear - 1] - Hysteresis) gear--;
            return gear;
        }

        /// <summary>The revs at a speed in a gear: from idle to the change; the pedal down lifts them a little.</summary>
        public static float RevsAt(float share, int gear, float gas) =>
            Mathf.Lerp(IdleRevs, ShiftRevs, Mathf.Clamp01(share / GearTops[Mathf.Clamp(gear, 0, GearTops.Length - 1)])) + 0.35f * Mathf.Clamp01(gas);

        /// <summary>The feet from the driver's own keys: the pedal the other way brakes first, as <see cref="CarPhysics.Step"/> does.</summary>
        public static (float gas, float brake) Pressed(CarInput input, float speed)
        {
            float throttle = Mathf.Clamp(input.Throttle, -1f, 1f);
            if (input.Brake || speed * throttle < -0.05f) return (0f, 1f);
            return (Mathf.Abs(throttle), 0f);
        }

        /// <summary>The feet read off the car's speed and how it changes: gathering speed — the gas; losing it quickly — the brake; rolling on — the gas held lightly.</summary>
        public static (float gas, float brake) Read(float speed, float accel)
        {
            if (accel > SteadyAccel) return (1f, 0f);
            if (accel < -4f) return (0f, 1f);
            return (accel < -SteadyAccel || speed < 0.3f ? 0f : 0.45f, 0f);
        }
    }
}
