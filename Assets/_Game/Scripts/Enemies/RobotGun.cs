using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The gunner's rotary gun on every peer (the user, 2026-12-18): the arm is aimed by its own two joints
    /// (<see cref="GunArmMath"/>) so its bore lies on the target, and the laser sight runs on along the bore — a thin,
    /// half-transparent line to the first thing it meets, into the player's body when it is on them. Over the windup the
    /// barrels spin up; the burst (<see cref="MinigunRules"/>) spins them at full and throws a stream of rounds into the point
    /// the aim stopped on, scattered round it; then they spin down and the arm goes back to rest. Only a show: the server
    /// decides who is hit (<see cref="RobotTelegraph"/>).
    /// </summary>
    [DefaultExecutionOrder(150)] // (after RobotAnimator: the model's lean and lunge first, then the arm on it)
    public sealed class RobotGun : MonoBehaviour
    {
        [Tooltip("The model the arm belongs to: the joints below are in its space.")]
        [SerializeField] internal Transform Model;
        [Tooltip("The upper arm's pivot (at the shoulder) and the forearm's (at the elbow; it carries the gun and the muzzle) — children of the model.")]
        [SerializeField] internal Transform Upper, Fore;
        [Tooltip("The barrels' pivot on the gun's axis (a child of the forearm): it spins about the bore.")]
        [SerializeField] internal Transform Barrels;
        [Tooltip("The muzzle (a child of the forearm, forward along the bore): the laser and the rounds come out of it.")]
        [SerializeField] internal Transform Muzzle;
        [Tooltip("The joints as modelled, the model's space: shoulder, elbow, a point on the bore and its direction.")]
        [SerializeField] internal Vector3 Shoulder, Elbow, Bore, BoreDir = Vector3.forward;
        [Tooltip("The laser sight (world space, two points) and the spot it makes where it ends.")]
        [SerializeField] internal LineRenderer Laser;
        [SerializeField] internal Transform Dot;
        [Tooltip("The rounds in flight (world space lines, reused in turn) and the muzzle's flash.")]
        [SerializeField] internal LineRenderer[] Rounds;
        [SerializeField] internal Transform Flash;

        /// <summary>The barrels' turns a second at full spin (the eye sees a blur, not the count).</summary>
        const float FullSpin = 9f;

        /// <summary>How fast the arm goes to its aim and back to rest, share a second.</summary>
        const float AimRate = 4f, RestRate = 1.6f;

        /// <summary>How far the laser reaches, metres.</summary>
        const float LaserReach = 30f;

        /// <summary>A round's streak, metres, and its speed, metres a second.</summary>
        const float RoundLength = 0.7f, RoundSpeed = 160f;

        /// <summary>How long the flash shows after each round, seconds.</summary>
        const float FlashTime = 0.035f;

        RobotController m_Robot;
        Vector3 m_Aim;
        float m_AimWeight, m_WindupFrom = -1f, m_WindupTime = 1f, m_Spin, m_Angle;
        float m_BurstFrom = -1f, m_BurstTime, m_Rate, m_Spread;
        Vector3 m_BurstAim;
        int m_Seed, m_Fired, m_NextRound;
        float m_FlashUntil;
        float[] m_RoundFrom;
        Vector3[] m_RoundA, m_RoundB;
        Quaternion m_UpperRest = Quaternion.identity, m_ForeRest = Quaternion.identity;
        Vector3 m_ForeAt;
        /// <summary>What was last put on the joints: the barrels' angle (none yet: NaN), the arm at rest.</summary>
        float m_BarrelsAt = float.NaN;
        bool m_ArmAtRest;

        void Awake()
        {
            m_Robot = GetComponent<RobotController>();
            int n = Rounds?.Length ?? 0;
            m_RoundFrom = new float[n];
            m_RoundA = new Vector3[n];
            m_RoundB = new Vector3[n];
            for (int i = 0; i < n; i++) { m_RoundFrom[i] = -1f; Rounds[i].enabled = false; }
            if (Upper != null) m_UpperRest = Upper.localRotation;
            if (Fore != null) { m_ForeRest = Fore.localRotation; m_ForeAt = Fore.localPosition; }
            Show(false);
            if (Flash != null) Flash.gameObject.SetActive(false);
        }

        /// <summary>The windup began: the laser comes on, the barrels spin up over <paramref name="windup"/> seconds.</summary>
        internal void Ready(float windup)
        {
            m_WindupFrom = Time.time;
            m_WindupTime = Mathf.Max(windup, 0.05f);
            m_BurstFrom = -1f;
        }

        /// <summary>Where the windup aims now (every frame of it: the player, then the spot the aim stopped on).</summary>
        internal void AimAt(Vector3 point) => m_Aim = point;

        /// <summary>The burst: <paramref name="seconds"/> of fire at <paramref name="aim"/> (the same rounds as the server's for the same seed).</summary>
        internal void Burst(Vector3 aim, float seconds, float rate, float spread, int seed)
        {
            m_WindupFrom = -1f;
            m_BurstFrom = Time.time;
            m_BurstTime = Mathf.Max(seconds, 0.05f);
            m_BurstAim = m_Aim = aim;
            m_Rate = rate;
            m_Spread = spread;
            m_Seed = seed;
            m_Fired = 0;
        }

        /// <summary>The seed of a burst every peer and the server agree on: the robot and where it fires.</summary>
        internal static int SeedOf(ulong robot, Vector3 aim) => LevelRandom.Mix((int)robot, Mathf.RoundToInt(aim.x * 10f), Mathf.RoundToInt(aim.z * 10f));

        bool Windup => m_WindupFrom >= 0f && Time.time - m_WindupFrom < m_WindupTime + 0.5f;

        bool Firing => m_BurstFrom >= 0f && Time.time - m_BurstFrom < m_BurstTime;

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("RobotGun.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            if (Model == null || Upper == null || Fore == null) return;
            float dt = Time.deltaTime, now = Time.time;
            bool off = m_Robot != null && m_Robot.IsHacked;
            if (off) { m_WindupFrom = -1f; m_BurstFrom = -1f; }
            bool aiming = Windup || Firing;

            // the barrels: up to speed over the windup, full through the burst, slowing after
            float want = Firing ? 1f : Windup ? Mathf.Clamp01((now - m_WindupFrom) / m_WindupTime) : 0f;
            m_Spin = want > m_Spin ? want : Mathf.MoveTowards(m_Spin, 0f, dt * 0.7f);
            m_Angle = Mathf.Repeat(m_Angle + m_Spin * FullSpin * 360f * dt, 360f);
            // (still barrels keep their angle: not written again every frame)
            if (Barrels != null && m_Angle != m_BarrelsAt)
            {
                Barrels.localRotation = Quaternion.AngleAxis(m_Angle, BoreDir);
                m_BarrelsAt = m_Angle;
            }

            // the arm: to the aim, and back to rest after
            m_AimWeight = Mathf.MoveTowards(m_AimWeight, aiming ? 1f : 0f, dt * (aiming ? AimRate : RestRate));
            float w = Mathf.SmoothStep(0f, 1f, m_AimWeight);
            if (w > 0.0001f)
            {
                var (upper, elbowAt, fore) = GunArmMath.Aim(Shoulder, Elbow, Bore, BoreDir, Model.InverseTransformPoint(m_Aim));
                Upper.localRotation = Quaternion.Slerp(m_UpperRest, upper * m_UpperRest, w);
                Fore.localPosition = Vector3.Lerp(m_ForeAt, elbowAt, w);
                Fore.localRotation = Quaternion.Slerp(m_ForeRest, fore * m_ForeRest, w);
                m_ArmAtRest = false;
            }
            else if (!m_ArmAtRest)
            {
                // (at rest it stays so: put once, not every frame)
                Upper.localRotation = m_UpperRest;
                Fore.localPosition = m_ForeAt;
                Fore.localRotation = m_ForeRest;
                m_ArmAtRest = true;
            }

            // the laser along the bore, to the first thing it meets
            Show(aiming && !off && Muzzle != null);
            if (aiming && !off && Muzzle != null)
            {
                var from = Muzzle.position;
                var dir = Muzzle.forward;
                var end = Physics.Raycast(from, dir, out var hit, LaserReach, Perception.SightMask, QueryTriggerInteraction.Ignore) ? hit.point : from + dir * LaserReach;
                Laser.SetPosition(0, from);
                Laser.SetPosition(1, end);
                if (Dot != null)
                {
                    Dot.position = end - dir * 0.01f;
                    var cam = SceneQuery.ViewCamera();
                    if (cam != null) Dot.rotation = Quaternion.LookRotation(Dot.position - cam.transform.position);
                }
            }

            // the burst's rounds, as many as have left by now
            if (m_BurstFrom >= 0f && !off && Muzzle != null)
            {
                int total = MinigunRules.ShotsBy(m_BurstTime - 1e-4f, m_Rate);
                int due = Mathf.Min(MinigunRules.ShotsBy(now - m_BurstFrom, m_Rate), total);
                for (; m_Fired < due; m_Fired++) Fire(m_Fired, now);
            }
            ShowRounds(now);
            bool flash = now < m_FlashUntil && !off;
            if (Flash != null && Flash.gameObject.activeSelf != flash) Flash.gameObject.SetActive(flash);
        }

        void Fire(int shot, float now)
        {
            var from = Muzzle.position;
            var to = MinigunRules.PointOf(from, m_BurstAim, m_Seed, shot, m_Spread);
            var dir = (to - from).normalized;
            var end = Physics.Raycast(from, dir, out var hit, LaserReach, Perception.SightMask, QueryTriggerInteraction.Ignore) ? hit.point : from + dir * LaserReach;
            if (Rounds != null && Rounds.Length > 0)
            {
                int k = m_NextRound++ % Rounds.Length;
                m_RoundFrom[k] = now;
                m_RoundA[k] = from;
                m_RoundB[k] = end;
            }
            m_FlashUntil = now + FlashTime;
            if (Flash != null) Flash.localRotation = Quaternion.AngleAxis(shot * 47f, Vector3.forward);
            // every other round heard (the shared one-shots are few): a rattle, not a queue of single shots
            if (shot % 2 == 0) Audio.Sfx.At(Audio.Sfx.Bank?.GunShot, from, 0.55f, Audio.Sfx.Group.Robots, 1.15f + (shot % 3) * 0.06f);
        }

        void ShowRounds(float now)
        {
            if (Rounds == null) return;
            for (int k = 0; k < Rounds.Length; k++)
            {
                if (m_RoundFrom[k] < 0f) continue;
                var line = m_RoundB[k] - m_RoundA[k];
                float length = line.magnitude, flown = (now - m_RoundFrom[k]) * RoundSpeed;
                if (flown - RoundLength > length || length < 1e-3f)
                {
                    m_RoundFrom[k] = -1f;
                    Rounds[k].enabled = false;
                    continue;
                }
                var dir = line / length;
                Rounds[k].SetPosition(0, m_RoundA[k] + dir * Mathf.Clamp(flown - RoundLength, 0f, length));
                Rounds[k].SetPosition(1, m_RoundA[k] + dir * Mathf.Clamp(flown, 0f, length));
                Rounds[k].enabled = true;
            }
        }

        void Show(bool on)
        {
            if (Laser != null && Laser.enabled != on) Laser.enabled = on;
            if (Dot != null && Dot.gameObject.activeSelf != on) Dot.gameObject.SetActive(on);
        }
    }
}
