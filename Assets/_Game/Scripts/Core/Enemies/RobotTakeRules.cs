using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What a robot animated by takes is doing (the states of its animator controller, by name): Idle and Off are everyone's,
    /// Move and Rest the guards', the third line the nurse's (<see cref="NurseTakes"/>); then the blows, the guards' and hers.
    /// </summary>
    public enum RobotTake
    {
        Idle, Off,
        Move, Rest,
        Needle, Hip, Notice, Alert, Ride, Chase, Draw, Fight, Rush, Stow, Drag,
        Thrust, Chop, Sweep, Rise,
        Jab, Plunge, Hook, Smash, Swing, Scoop,
    }

    /// <summary>What a robot's body does this frame, told to its takes on every peer.</summary>
    public struct RobotMotion
    {
        /// <summary>How fast it goes over the floor, and the part of it along its front, metres a second.</summary>
        public float Speed, Forward;
        public RobotState State;
        /// <summary>Switched off; at rest at its charging station; after a robot; dragging a body.</summary>
        public bool Off, Resting, Armed, Drags;
    }

    /// <summary>The walking and running takes of a model: the speed the ground runs under each, metres a second, and a cycle's length, seconds.</summary>
    [Serializable]
    public struct RobotGait
    {
        public float WalkSpeed, RunSpeed;
        [SerializeField] internal float WalkTime, RunTime;

        /// <summary>
        /// How fast the walk-run blend must play for its feet to stand still on the ground at this speed: the blend's cycle
        /// is as long, and its stride as wide, as its share of the two takes.
        /// </summary>
        public float Rate(float speed)
        {
            float run = Mathf.InverseLerp(WalkSpeed, RunSpeed, speed);
            float stride = Mathf.Lerp(WalkSpeed * WalkTime, RunSpeed * RunTime, run);
            return stride <= 0f ? 1f : Mathf.Min(speed * Mathf.Lerp(WalkTime, RunTime, run) / stride, RobotTakeRules.FastestRate);
        }
    }

    /// <summary>Which take a robot shows and how fast (pure, tested; <see cref="RobotTake"/>, <see cref="RobotGait"/>).</summary>
    public static class RobotTakeRules
    {
        /// <summary>It walks once it is faster than <see cref="StartsAt"/> and stands once it is slower than <see cref="StopsAt"/>, metres a second.</summary>
        public const float StartsAt = 0.25f, StopsAt = 0.12f;
        /// <summary>However fast it is carried, its legs go no faster than this many times the take.</summary>
        public const float FastestRate = 1.6f;

        public static RobotTake TakeOf(RobotTake now, bool off, bool resting, float speed)
        {
            if (off) return RobotTake.Off;
            if (speed > (now == RobotTake.Move ? StopsAt : StartsAt)) return RobotTake.Move;
            return resting ? RobotTake.Rest : RobotTake.Idle;
        }

        /// <summary>A take of a blow (<see cref="StaffBlow"/>): it is played by hand, and the feet go where it puts them.</summary>
        public static bool Strikes(RobotTake take) => take >= RobotTake.Thrust;

        /// <summary>Seconds one take fades into another.</summary>
        public static float Fade(RobotTake to) => to switch
        {
            RobotTake.Off => 0.12f,
            RobotTake.Rest => 0.8f,
            RobotTake.Notice => 0.1f,
            RobotTake.Draw or RobotTake.Stow => 0.2f,
            RobotTake.Move or RobotTake.Alert or RobotTake.Chase or RobotTake.Rush => 0.22f,
            >= RobotTake.Thrust => 0.12f,
            _ => 0.35f,
        };

        /// <summary>Backing up (onto its charging station): the steps play backwards.</summary>
        public static bool Backwards(float forward, float speed) => forward < -0.5f * speed;

        /// <summary>A stair or a kerb under a foot this far over or under the robot's own floor is stepped on, metres; further is no floor of its.</summary>
        public const float GroundReach = 0.4f;
        /// <summary>How fast a foot takes the height of what is under it, per second.</summary>
        public const float GroundRate = 18f;
    }

    /// <summary>
    /// A foot of a robot that stands (pure, tested): it stays where it is while the body turns or shifts over it, and steps
    /// over once its place has gone too far from it — a robot turning on the spot does not skate.
    /// </summary>
    public sealed class FootHold
    {
        /// <summary>It steps once its place is this far away, metres, or turned this far, degrees.</summary>
        public const float StepAt = 0.14f, TurnAt = 28f;
        /// <summary>One such step: seconds, metres up.</summary>
        public const float StepTime = 0.3f, StepLift = 0.07f;

        Vector3 m_From;
        float m_FromYaw, m_T;

        /// <summary>Where it is now, in the world (while it steps — with the lift).</summary>
        public Vector3 Position { get; private set; }
        public float Yaw { get; private set; }
        public bool Stepping { get; private set; }

        public void Put(Vector3 position, float yaw)
        {
            Position = position;
            Yaw = yaw;
            Stepping = false;
        }

        /// <summary>One frame; <paramref name="place"/>, <paramref name="yaw"/>: where it belongs now. True as it comes down from a step.</summary>
        public bool Tick(float dt, Vector3 place, float yaw, bool mayStep)
        {
            if (!Stepping)
            {
                var off = place - Position;
                off.y = 0f;
                // (the floor under it is the robot's own: it rides with it in a lift)
                Position = new Vector3(Position.x, place.y, Position.z);
                if (!mayStep || off.sqrMagnitude < StepAt * StepAt && Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw)) < TurnAt) return false;
                Stepping = true;
                m_T = 0f;
                m_From = Position;
                m_FromYaw = Yaw;
            }
            m_T += dt / StepTime;
            m_From.y = place.y;
            Position = LegMath.Swing(m_From, place, m_T, Vector3.up, StepLift);
            Yaw = Mathf.LerpAngle(m_FromYaw, yaw, Mathf.SmoothStep(0f, 1f, m_T));
            if (m_T < 1f) return false;
            Put(place, yaw);
            return true;
        }
    }
}
