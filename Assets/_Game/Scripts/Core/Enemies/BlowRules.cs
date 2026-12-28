using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The blows robots have takes for: the guards' of a staff, after the staff fighting of the East
    /// (Tools/Blender/guards/blows.py), and the nurse's of her syringe and her mallet (Tools/Blender/nurses/blows.py).
    /// </summary>
    public enum StaffBlow : byte
    {
        /// <summary>The common blow of its kind of attack.</summary>
        None,
        /// <summary>Tsuki: a long thrust along one line — step aside.</summary>
        Thrust,
        /// <summary>Pi gun: from over the head straight down — step aside or back.</summary>
        Chop,
        /// <summary>Sao gun: all the way across at the height of a head — crouch under it or step back.</summary>
        Sweep,
        /// <summary>Liao gun: scooped up from below, quick and short — step back.</summary>
        Rise,
        /// <summary>The syringe straight out at arm's length.</summary>
        Jab,
        /// <summary>The syringe turned over in the fist and down from over the shoulder.</summary>
        Plunge,
        /// <summary>The syringe round from the side.</summary>
        Hook,
        /// <summary>The mallet from over the head.</summary>
        Smash,
        /// <summary>The mallet all the way across.</summary>
        Swing,
        /// <summary>The mallet up from low behind.</summary>
        Scoop,
    }

    /// <summary>One blow a robot with a staff has (<see cref="RobotTraits.Blows"/>).</summary>
    [Serializable]
    public class BlowSettings
    {
        public StaffBlow Blow;
        [Tooltip("Seconds it is shown before it lands.")]
        public float Windup = 0.6f;
        [Tooltip("How far it reaches, metres from the robot's middle to the player's.")]
        [SerializeField] internal float Reach = 2f;
        [Tooltip("Along a line: how far off its line, to either side, it still strikes, metres.")]
        [SerializeField] internal float HalfWidth = 0.55f;
        [Tooltip("Across: the arc it covers before the robot, degrees (0: only along its line).")]
        [SerializeField] internal float Arc;
        [Tooltip("It passes over a crouching player.")]
        [SerializeField] internal bool DuckUnder;
    }

    /// <summary>Which blow of its staff a robot strikes, whom it reaches and how it is shown (pure, unit tested).</summary>
    public static class BlowRules
    {
        /// <summary>The share of a blow's take at which it lands (blows.py HIT).</summary>
        public const float Hit = 0.55f;

        /// <summary>Seconds from the blow's landing to the robot being back in its stance: it stands until then, open.</summary>
        public const float After = TelegraphRules.ActTime + TelegraphRules.RecoverTime;

        /// <summary>The next blow: any but the last one. Null: it has none.</summary>
        public static BlowSettings Pick(BlowSettings[] blows, StaffBlow last, System.Random rng)
        {
            if (blows == null || blows.Length == 0) return null;
            int others = 0;
            foreach (var b in blows) if (b.Blow != last) others++;
            if (others == 0) return blows[0];
            int n = rng.Next(others);
            foreach (var b in blows)
                if (b.Blow != last && n-- == 0) return b;
            return blows[0];
        }

        /// <summary>A robot's settings of a blow; null: it has no such one.</summary>
        public static BlowSettings Of(BlowSettings[] blows, StaffBlow blow)
        {
            if (blows != null && blow != StaffBlow.None)
                foreach (var b in blows)
                    if (b.Blow == blow) return b;
            return null;
        }

        /// <summary>
        /// Does it land on a player at <paramref name="target"/> (the point a blow is aimed at on them), from a robot that
        /// stands at <paramref name="robot"/> facing <paramref name="forward"/>?
        /// </summary>
        public static bool Lands(BlowSettings blow, Vector3 robot, Vector3 forward, Vector3 target, bool crouching)
        {
            if (blow.DuckUnder && crouching) return false;
            var to = target - robot;
            if (!TelegraphRules.ReachesHeight(to.y - TelegraphRules.AimRise)) return false;
            to.y = forward.y = 0f;
            if (to.magnitude > blow.Reach) return false;
            forward.Normalize();
            float ahead = Vector3.Dot(to, forward);
            float aside = (to - forward * ahead).magnitude;
            return ahead > 0f && aside <= blow.HalfWidth || Vector3.Angle(forward, to) <= blow.Arc * 0.5f;
        }

        /// <summary>Where in its take (0…1) a blow is, <paramref name="t"/> seconds after its windup began: it lands at <see cref="Hit"/> however long the windup.</summary>
        public static float TakeAt(float t, float windup) =>
            t < windup ? Hit * Mathf.Clamp01(t / windup) : Mathf.Lerp(Hit, 1f, (t - windup) / After);

        /// <summary>The take that shows a blow.</summary>
        public static RobotTake TakeOf(StaffBlow blow) => blow switch
        {
            StaffBlow.Thrust => RobotTake.Thrust,
            StaffBlow.Chop => RobotTake.Chop,
            StaffBlow.Sweep => RobotTake.Sweep,
            StaffBlow.Rise => RobotTake.Rise,
            StaffBlow.Jab => RobotTake.Jab,
            StaffBlow.Plunge => RobotTake.Plunge,
            StaffBlow.Hook => RobotTake.Hook,
            StaffBlow.Smash => RobotTake.Smash,
            StaffBlow.Swing => RobotTake.Swing,
            StaffBlow.Scoop => RobotTake.Scoop,
            _ => RobotTake.Idle,
        };

        /// <summary>The robot's pulses that start a staff's blow: from here on, one for each, first at a player, then at a robot. (The nurse's differ in nothing but the look: every peer picks its own, <see cref="NurseTakes.Blow"/>.)</summary>
        public const byte PulseFrom = 24;
        const int PerSide = 8;

        public static byte Pulse(StaffBlow blow, bool atRobot) => (byte)(PulseFrom + (int)blow + (atRobot ? PerSide : 0));

        /// <summary>The blow a pulse starts; false: it starts none.</summary>
        public static bool OfPulse(byte pulse, out StaffBlow blow, out bool atRobot)
        {
            int n = pulse - PulseFrom;
            atRobot = n >= PerSide;
            blow = (StaffBlow)(atRobot ? n - PerSide : Mathf.Max(n, 0));
            return n > 0 && blow is > StaffBlow.None and <= StaffBlow.Rise;
        }
    }
}
