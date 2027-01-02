using UnityEngine;

namespace Stealth.Player
{
    /// <summary>Tuning of being knocked out (PlayerConfig → Health).</summary>
    [System.Serializable]
    public class HealthSettings
    {
        [Tooltip("Invulnerability after being revived.")]
        [SerializeField] internal float ReviveGrace = 2f;
        [Tooltip("Invulnerability when a house starts.")]
        [SerializeField] internal float LevelStartGrace = 3f;
    }

    /// <summary>
    /// Whether a player is conscious (pure, unit tested; the server decides). Every hit knocks them out: they lie until a
    /// teammate brings them round or a guard carries them off to the prison (robots do not hit a lying player). What a body
    /// carries beyond that is its <see cref="Trauma"/>s. A short invulnerability at the start of a house and after a revive.
    /// </summary>
    public struct HealthState
    {
        /// <summary>Out cold on the floor (after any hit, the sedative or the gas).</summary>
        public bool Downed { get; private set; }
        public float InvulnerableUntil { get; private set; }
        public float DownedAt { get; private set; }
        HealthSettings m_S;

        HealthSettings S => m_S ??= new HealthSettings();

        /// <summary>Conscious, with the house's opening grace.</summary>
        public static HealthState Fresh(float now, HealthSettings settings = null)
        {
            var h = new HealthState { m_S = settings };
            h.InvulnerableUntil = now + h.S.LevelStartGrace;
            return h;
        }

        /// <summary>Apply one hit: out. Returns false if it was ignored (already out or invulnerable).</summary>
        public bool TryHit(float now)
        {
            if (Downed || now < InvulnerableUntil) return false;
            Knockout(now);
            return true;
        }

        /// <summary>Out at once, whatever the grace (the sedative, the gas).</summary>
        public void Knockout(float now = 0f)
        {
            Downed = true;
            DownedAt = now;
        }

        public void Revive(float now)
        {
            Downed = false;
            InvulnerableUntil = now + S.ReviveGrace;
        }
    }

    /// <summary>Tuning of the laughing gas outside (PlayerConfig).</summary>
    [System.Serializable]
    public class GasSettings
    {
        [Tooltip("Seconds outside until you pass out.")]
        public float Limit = 15f;
        [Tooltip("Seconds outside until you start laughing (noise).")]
        public float LaughAfter = 8f;
        [SerializeField] internal float LaughInterval = 1.2f;
        [Tooltip("How much faster the gas wears off inside than it builds up outside.")]
        [SerializeField] internal float RecoveryRate = 3f;
        [Tooltip("Noise radius of a laugh, meters.")]
        public float LaughNoise = 9f;
    }

    /// <summary>
    /// Laughing gas outside the building (pure, unit tested): after a while you start laughing (noise every
    /// <see cref="GasSettings.LaughInterval"/> s), at <see cref="GasSettings.Limit"/> you pass out. Inside, it wears off faster.
    /// </summary>
    public sealed class GasExposure
    {
        readonly GasSettings m_S;

        public GasExposure(GasSettings settings = null) => m_S = settings ?? new GasSettings();

        public GasSettings Settings => m_S;
        public float Limit => m_Limit > 0f ? m_Limit : m_S.Limit;
        float m_Limit;

        /// <summary>A longer (or the usual: 0) time to pass out in: the gas mask.</summary>
        public void SetLimit(float seconds) => m_Limit = seconds;
        public float LaughAfter => m_S.LaughAfter;
        public float LaughInterval => m_S.LaughInterval;
        float RecoveryRate => m_S.RecoveryRate;

        public float Time { get; private set; }
        public bool Laughing => Time > LaughAfter;
        public float Share => Mathf.Clamp01(Time / Limit);
        public float SecondsLeft => Mathf.Max(0f, Limit - Time);

        float m_LaughTimer;

        public enum Effect { None, Laugh, Knockout }

        public Effect Tick(bool outside, float dt)
        {
            Time = outside ? Time + dt : Mathf.Max(0f, Time - dt * RecoveryRate);
            if (outside && Time >= Limit) return Effect.Knockout;
            if (!outside || !Laughing) return Effect.None;
            m_LaughTimer -= dt;
            if (m_LaughTimer > 0f) return Effect.None;
            m_LaughTimer = LaughInterval;
            return Effect.Laugh;
        }

        public void Reset()
        {
            Time = 0f;
            m_LaughTimer = 0f;
        }
    }

    /// <summary>Tuning of footstep noise (PlayerConfig): how far robots with microphones hear you.</summary>
    [System.Serializable]
    public class NoiseSettings
    {
        [SerializeField] internal float WalkRadius = 6f;
        [SerializeField] internal float SprintRadius = 13f;
        [SerializeField] internal float CrouchRadius = 2f;
        [UnityEngine.Tooltip("How far robots hear a rung of a ladder being climbed, metres (0 = a climb is silent to them)")]
        public float LadderRadius = 5f;

        [Header("Work (heard again and again while it goes on)")]
        [UnityEngine.Tooltip("A safe's dial being turned, metres.")]
        public float DialRadius = 5f;
        [UnityEngine.Tooltip("Keys: a terminal, a vault's panel, a code safe's keypad, metres.")]
        public float KeysRadius = 6f;
        [UnityEngine.Tooltip("Hacking at a hacking terminal, metres (by hand it is silent: the robot being hacked would hear it).")]
        public float HackRadius = 5f;
        [UnityEngine.Tooltip("Working at a door's lock, metres.")]
        public float PickRadius = 4f;
        [UnityEngine.Tooltip("Unscrewing a grille or a grate, metres.")]
        public float ScrewRadius = 9f;

        [Header("Things used (heard once; a walking step is WalkRadius)")]
        [UnityEngine.Tooltip("A drawer, a cupboard, a wardrobe opened or shut, clothes taken, a seat taken, metres.")]
        [SerializeField] internal float FurnitureRadius = 5f;
        [UnityEngine.Tooltip("A whole piece of furniture knocked open with one blow, metres: quicker than drawer by drawer, and louder.")]
        [SerializeField] internal float FurnitureHitRadius = 11f;
        [UnityEngine.Tooltip("A door opened or shut by hand, the car's too; a lock or a padlock coming off; a safe unlocked, metres.")]
        [SerializeField] internal float DoorRadius = 6f;
        [UnityEngine.Tooltip("A light switch, a lamp, a button, metres.")]
        [SerializeField] internal float SwitchRadius = 3f;
        [UnityEngine.Tooltip("A crate rummaged through, something crafted, metres.")]
        [SerializeField] internal float RummageRadius = 7f;
        [UnityEngine.Tooltip("Heavy metal: the vault's door, a cage, a shaft's lid, a grille coming off, the car's shredder, metres.")]
        [SerializeField] internal float HeavyRadius = 9f;
        [UnityEngine.Tooltip("A thing picked up, dropped or stowed; a bandage, a drink, metres.")]
        public float ItemRadius = 3f;
        [UnityEngine.Tooltip("The push of a jump (the landing has its own, by how hard it is), metres.")]
        public float JumpRadius = 4f;
        [UnityEngine.Tooltip("Pulling oneself up into a duct by its edge: the sheet metal takes the weight, metres.")]
        public float PullUpRadius = 4f;
        [UnityEngine.Tooltip("The car's horn, metres.")]
        public float HornRadius = 20f;
    }

    /// <summary>Tuning of holding E: reviving teammates and hacking robots (PlayerConfig).</summary>
    [System.Serializable]
    public class InteractionSettings
    {
        [Tooltip("How far from the eyes an object can be used: you must look right at it (doors, safes, terminals, " +
                 "drawers and lockers, robots and devices to hack), metres.")]
        public float LookReach = 2.2f;
        [Tooltip("How thick the look ray is: how precisely you must aim at the object, metres.")]
        public float LookRadius = 0.06f;
        [Tooltip("Devices without a body to hit (cameras, motion sensors, plates): how far off the crosshair they may be, degrees.")]
        public float LookAngle = 10f;
        public float ReviveTime = 2f;
        public float ReviveDistance = 2.2f;
        [Tooltip("Seconds to hold E to hack.")]
        public float HackHoldTime = 1.75f;
        [Tooltip("Seconds to hold E to take what a worker carries out of its bed (no hack: it drives on and finds out at the storage).")]
        public float TakeCargoTime = 0.4f;
        [Tooltip("Seconds a hacked robot / device stays off; 0 = for good (until a hack over the limit wakes it, MaxHacked).")]
        public float HackDuration = 0f;
        [Tooltip("Robots and devices the team can keep switched off at once: hacking one more wakes the first.")]
        public int MaxHacked = 2;
        [Tooltip("How close you must be to hack, meters.")]
        public float HackReach = 1.9f;
        [Tooltip("Seconds to hold E to hack the lock of a door.")]
        public float DoorHackTime = 3f;
        [Tooltip("Seconds to hold E to work a crawl way's grille loose (every vent starts shut).")]
        public float VentGrilleTime = 4f;
        [Tooltip("Seconds between two uses of \"I'm stuck\" (it moves you to the nearest free spot).")]
        public float UnstuckCooldown = 8f;
        [Tooltip("Hacks a hacking terminal can make per house.")]
        public int TerminalHacks = 3;
        [Tooltip("Seconds to hold E at a hacking terminal to hack the robot on its screen.")]
        public float TerminalHackTime = 0.5f;
    }

    /// <summary>
    /// Footstep noise (pure, unit tested): how often a step is heard and how far, by gait.
    /// Crouching is nearly silent, sprinting is loud. Standing still or in the air makes no steps.
    /// </summary>
    public sealed class FootstepNoise
    {
        readonly NoiseSettings m_S;

        public FootstepNoise(NoiseSettings settings = null) => m_S = settings ?? new NoiseSettings();

        public float WalkRadius => m_S.WalkRadius;
        public float SprintRadius => m_S.SprintRadius;
        public float CrouchRadius => m_S.CrouchRadius;

        public const float MinSpeed = 0.6f;

        float m_Timer;

        public static float Interval(bool crouching, bool sprinting) => crouching ? 0.6f : sprinting ? 0.32f : 0.45f;

        public float Radius(bool crouching, bool sprinting) => crouching ? CrouchRadius : sprinting ? SprintRadius : WalkRadius;

        /// <summary>Returns the radius of a step made this frame, or 0.</summary>
        public float Tick(float speed, bool grounded, bool crouching, bool sprinting, float dt)
        {
            if (speed < MinSpeed || !grounded)
            {
                m_Timer = 0f;
                return 0f;
            }
            m_Timer += dt;
            if (m_Timer < Interval(crouching, sprinting)) return 0f;
            m_Timer = 0f;
            return Radius(crouching, sprinting);
        }

        /// <summary>Landing noise: a normal jump (~4 m/s) is audible nearby, falling from a floor above is loud.</summary>
        public static float LandingRadius(float impactSpeed) =>
            impactSpeed < 3.5f ? 0f : Mathf.Lerp(4f, 14f, Mathf.InverseLerp(3.5f, 10f, impactSpeed));
    }

    /// <summary>Small rules of the player's body (pure, unit tested).</summary>
    public static class PlayerRules
    {
        /// <summary>
        /// Share of a flashlight's intensity with a surface this close in front of it: light falls off with the square of
        /// the distance, so held against a drawer the spot burned white and bloomed over the screen; closer than
        /// <paramref name="near"/> the lamp dims by the same square, the spot stays as bright as at that distance.
        /// </summary>
        public static float FlashlightNear(float distance, float near) =>
            near <= 0f ? 1f : Mathf.Clamp(distance * distance / (near * near), 0.01f, 1f);

        /// <summary>
        /// Whether the hands hold what is in the hand slot (any thing, the shelter map too): not lying, not in a hatch, not
        /// at a terminal, not at the wheel (both hands on it), not on a ladder (both on its rungs), not pulling itself up, not in a net (both in it).
        /// </summary>
        public static bool HandsHold(bool downed, bool inHatch, bool atTerminal, bool driving, BodyPose pose, bool netted) =>
            !downed && !inHatch && !atTerminal && !driving && pose is not (BodyPose.Ladder or BodyPose.PullUp) && !netted;

        /// <summary>How fast a watched teammate's view is followed between its network updates, 1/s (they come ~30 a second).</summary>
        public const float WatchEase = 30f;
        /// <summary>A view this far from the shown one is a cut (a terminal's picture, another camera on it), metres: no glide.</summary>
        public const float WatchCut = 1f;

        /// <summary>
        /// A knocked-out player's camera through a teammate's eyes (pure): the shown view (in the teammate's body space) eased
        /// toward the last one that came over the network — smooth between updates, a cut taken at once.
        /// </summary>
        public static void FollowView(ref Vector3 offset, ref Quaternion turn, Vector3 wantOffset, Quaternion wantTurn, float dt)
        {
            if ((wantOffset - offset).sqrMagnitude > WatchCut * WatchCut)
            {
                offset = wantOffset;
                turn = wantTurn;
                return;
            }
            float k = 1f - Mathf.Exp(-WatchEase * Mathf.Max(0f, dt));
            offset = Vector3.Lerp(offset, wantOffset, k);
            turn = Quaternion.Slerp(turn, wantTurn, k);
        }
    }
}
