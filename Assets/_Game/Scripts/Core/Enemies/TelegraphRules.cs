using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>The phases of an attack a player can read: it gets ready, it acts, it comes back.</summary>
    public enum AttackPhase : byte { None, Ready, Act, Recover }

    /// <summary>How a robot's body shows an attack at one moment (every number: a share of the full pose, 0 = at rest).</summary>
    public struct AttackPose
    {
        /// <summary>−1: drawn all the way back, +1: all the way through the blow.</summary>
        public float Swing;
        /// <summary>The body leans: −1 back, +1 forward.</summary>
        public float Lean;
        /// <summary>The body rises (+) or sinks (−).</summary>
        public float Lift;
        /// <summary>The body moves along its forward: −1 pulled back, +1 lunged.</summary>
        public float Push;
        /// <summary>The body swells (a breath in before a shriek, pressure before gas): 0…1, below 0 — squeezed out.</summary>
        public float Swell;
        /// <summary>It trembles: 0…1.</summary>
        public float Shake;
        /// <summary>Its legs are drawn in under it (a crouch before a leap or a blow): 0…1.</summary>
        public float Tuck;
        /// <summary>Its tool spins up (a drill): 0…1.</summary>
        public float Spin;
    }

    /// <summary>
    /// «Ready — act»: every attack of a robot is shown before it lands, for <see cref="RobotTraits.Windup"/> seconds — the
    /// stronger what it does, the longer — and a player who used that time is missed (pure, unit tested). A blow misses
    /// who stepped out of reach; a shot and a net go where they were aimed a moment before, not where the player is by
    /// then; a shriek and gas reach whoever is still within their radius.
    /// </summary>
    public static class TelegraphRules
    {
        /// <summary>The aim (and the turn of the body to its target) stops this long before the attack lands, seconds…</summary>
        public const float AimHold = 0.25f;
        /// <summary>…but never for more than this share of a short windup.</summary>
        public const float AimHoldShare = 0.4f;
        /// <summary>A player who stepped back this far past its reach while the blow was in the air is missed, metres.</summary>
        public const float ReachSlack = 0.35f;

        /// <summary>A blow from the floor reaches a player whose feet are at most this much above or below the robot's, metres (a step, a few stairs; not the next flight).</summary>
        public const float MeleeHeight = 1.1f;

        /// <summary>How high on a player a blow is aimed over their feet (Perception.AimPoint at 0.6 of their height), metres.</summary>
        public const float AimRise = 1.0f;

        /// <summary>Is a player whose feet are <paramref name="feetAbove"/> over the robot's within a blow's height?</summary>
        public static bool ReachesHeight(float feetAbove) => Mathf.Abs(feetAbove) <= MeleeHeight;
        /// <summary>A shot misses a player this far from where it was aimed, metres (their middle).</summary>
        public const float ShotMiss = 0.7f;
        /// <summary>A net is wider than a bullet.</summary>
        public const float NetMiss = 1.2f;
        /// <summary>The blow itself, and the way back to rest, seconds.</summary>
        public const float ActTime = 0.14f, RecoverTime = 0.45f;
        /// <summary>After it acted the robot stands this long before it goes on (it does not run through its own blow), seconds.</summary>
        public const float StandAfter = 0.3f;

        /// <summary>Attacks that go to a point picked beforehand.</summary>
        public static bool Aimed(AttackKind kind) => kind is AttackKind.Shoot or AttackKind.Net;

        /// <summary>Attacks made at arm's length.</summary>
        public static bool Melee(AttackKind kind) => kind is AttackKind.Hit or AttackKind.Sedate;

        /// <summary>Seconds into the windup when the aim stops following the target.</summary>
        public static float AimStops(float windup) => windup - Mathf.Min(AimHold, windup * AimHoldShare);

        /// <summary>Still following its target at <paramref name="t"/> seconds into the windup.</summary>
        public static bool Follows(float t, float windup) => t < AimStops(windup);

        public static AttackPhase Phase(float t, float windup)
        {
            if (t < 0f) return AttackPhase.None;
            if (t < windup) return AttackPhase.Ready;
            if (t < windup + ActTime) return AttackPhase.Act;
            return t < windup + ActTime + RecoverTime ? AttackPhase.Recover : AttackPhase.None;
        }

        /// <summary>The whole show is over.</summary>
        public static bool Done(float t, float windup) => t >= windup + ActTime + RecoverTime;

        /// <summary>
        /// The attack lands on a player at <paramref name="target"/> (their middle): a blow — within reach of the robot
        /// (flat); a shot or a net — near enough to <paramref name="aim"/>, the point it stopped on; the rest reach by
        /// their own radius.
        /// </summary>
        public static bool Lands(AttackKind kind, Vector3 robot, Vector3 target, Vector3 aim, float range, float hover = 0f)
        {
            switch (kind)
            {
                case AttackKind.Hit:
                case AttackKind.Sedate:
                    var flat = target - robot;
                    flat.y = 0f;
                    // (a walker's arm does not reach a flight of stairs up or down: only a hovering robot dives at any height)
                    return flat.magnitude <= range + ReachSlack && (hover > 0f || ReachesHeight(target.y - AimRise - robot.y));
                case AttackKind.Shoot: return (target - aim).magnitude <= ShotMiss;
                case AttackKind.Net: return (target - aim).magnitude <= NetMiss;
                default: return true;
            }
        }

        /// <summary>−1 at the end of the windup (it goes back fast and holds), +1 as the blow lands, back to 0 after.</summary>
        public static float Swing(float t, float windup)
        {
            if (t <= 0f) return 0f;
            if (t < windup)
            {
                float u = 1f - t / Mathf.Max(windup, 0.01f);
                return -(1f - u * u);
            }
            t -= windup;
            if (t < ActTime) return Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, t / ActTime));
            t -= ActTime;
            return t < RecoverTime ? 1f - Mathf.SmoothStep(0f, 1f, t / RecoverTime) : 0f;
        }

        /// <summary>The body's pose <paramref name="t"/> seconds into an attack of <paramref name="kind"/>.</summary>
        public static AttackPose Pose(AttackKind kind, float t, float windup)
        {
            var pose = new AttackPose();
            if (t < 0f || Done(t, windup)) return pose;
            float s = Swing(t, windup);
            float back = Mathf.Max(-s, 0f), through = Mathf.Max(s, 0f);
            pose.Swing = s;
            switch (kind)
            {
                case AttackKind.Hit:
                case AttackKind.Sedate:
                    // gathers itself: down and back, legs drawn in; comes forward through the blow
                    pose.Lean = s;
                    pose.Lift = -back * 0.7f - through * 0.4f;
                    pose.Push = s;
                    pose.Tuck = back * 0.6f;
                    pose.Spin = Mathf.Max(back, through);
                    break;
                case AttackKind.Shoot:
                    // braces low while it aims; the shot kicks it back
                    pose.Lift = -back * 0.6f - through * 0.3f;
                    pose.Lean = back * 0.25f - through;
                    pose.Push = -through;
                    break;
                case AttackKind.Net:
                    // tips back and up, throws itself forward
                    pose.Lean = s;
                    pose.Lift = back - through * 0.5f;
                    pose.Push = s * 0.5f;
                    break;
                case AttackKind.Shriek:
                case AttackKind.Gas:
                    // a breath in: it swells and trembles; out: it is squeezed
                    pose.Swell = back - through * 0.6f;
                    pose.Shake = back;
                    pose.Lift = back * 0.4f - through * 0.4f;
                    break;
                case AttackKind.Pester:
                    // leans in at them
                    pose.Lean = back * 0.6f + through;
                    pose.Push = (back + through) * 0.4f;
                    break;
            }
            return pose;
        }
    }
}
