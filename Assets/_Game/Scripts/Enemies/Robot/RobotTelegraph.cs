using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Enemies
{
    /// <summary>
    /// «Ready — act» (<see cref="TelegraphRules"/>): no attack of a robot lands at once. The server starts the windup
    /// (<see cref="RobotTraits.Windup"/>) and every peer shows it — the body draws back (<see cref="RobotAnimator.Telegraph"/>),
    /// a gun's sight line follows the player and stops, a shriek's ring is drawn in; the robot stands meanwhile, turned to
    /// its target until the aim stops. When the windup is over the attack acts (<see cref="RobotRoles.AttackServer"/>) and harms only
    /// a player who is still where it goes. The point a shot or a net stopped on is replicated (<see cref="Detector.Anchor"/>).
    /// </summary>
    public sealed class RobotTelegraph
    {
        readonly RobotController m_Robot;

        internal RobotTelegraph(RobotController owner)
        {
            m_Robot = owner;
        }

        internal IIntruder AttackTarget;

        internal float m_AttackStart, AttackStandUntil;

        Vector3 m_AttackAim;

        bool m_AimStopped;

        // this attack's kind and windup: a robot is struck with a blow of its own time (RescueRules.Blow), a player with the kind's
        AttackKind m_AttackKind;

        float m_AttackWindup;

        /// <summary>Server: the blow of its staff it strikes now (null: the common one of its kind).</summary>
        internal BlowSettings Blow { get; private set; }

        System.Random m_BlowRng;

        /// <summary>What it strikes <paramref name="target"/> with and how long it shows it first.</summary>
        internal (AttackKind kind, float windup) AttackFor(IIntruder target)
        {
            bool atRobot = target is RobotTarget;
            return (RescueRules.Blow(atRobot, m_Robot.Traits.Attack), atRobot ? m_Robot.Traits.FoeWindup : m_Robot.Traits.Windup);
        }

        /// <summary>Server: the brain decided to attack — the windup starts on every peer (without one: the attack acts now).</summary>
        internal void BeginAttackServer(IIntruder target)
        {
            if (AttackTarget != null || Bursting || target == null) return;
            var (kind, windup) = AttackFor(target);
            var from = m_Robot.Muzzle != null ? m_Robot.Muzzle.position : m_Robot.Feet + Vector3.up * 1.1f;
            var at = Perception.AimPoint(target, 0.6f);
            // nothing to start: a wall between them, a player already in a net
            if (RoleRules.NeedsLine(kind) && Perception.WallBetween(from, at)) return;
            if (kind == AttackKind.Net && (target is not PlayerController player || player.Netted)) return;
            Blow = kind == AttackKind.Hit
                ? BlowRules.Pick(m_Robot.Traits.Blows, Blow?.Blow ?? StaffBlow.None, m_BlowRng ??= new System.Random(LevelRandom.Mix(LevelRandom.Seed, Salt.StaffBlows, (int)m_Robot.NetId))) : null;
            if (Blow != null) windup = Blow.Windup;
            if (windup <= 0f)
            {
                m_Robot.Roles.AttackServer(target, at);
                return;
            }
            AttackTarget = target;
            m_AttackKind = kind;
            m_AttackWindup = windup;
            m_AttackStart = Time.time;
            m_AttackAim = AimAt(target, at, windup);
            m_AimStopped = false;
            if (TelegraphRules.Aimed(kind)) m_Robot.SetAnchor(Detector.NoAnchor);
            bool atRobot = target is RobotTarget;
            m_Robot.Pulse(Blow != null ? BlowRules.Pulse(Blow.Blow, atRobot) : atRobot ? RobotController.PulseReadyFoe : RobotController.PulseReady);
        }

        /// <summary>Where the attack goes at a target now: a net flies a while, so it is aimed ahead of who walks (not through a wall).</summary>
        Vector3 AimAt(IIntruder target, Vector3 at, float wait)
        {
            if (m_AttackKind != AttackKind.Net) return at;
            var from = m_Robot.Muzzle != null ? m_Robot.Muzzle.position : m_Robot.transform.position;
            var ahead = NetThrow.Aim(from, at, target.GroundVelocity, wait);
            return Perception.WallBetween(at, ahead) ? at : ahead;
        }

        /// <summary>Server, every frame after the brain: the windup runs — it stands, follows its target until the aim stops, then acts.</summary>
        internal void UpdateAttackServer(float now, float dt)
        {
            if (Bursting)
            {
                UpdateBurstServer(now);
                return;
            }
            if (AttackTarget == null)
            {
                if (now < AttackStandUntil) m_Robot.Agent.isStopped = true;
                return;
            }
            var target = AttackTarget;
            m_Robot.Agent.isStopped = true;
            float t = now - m_AttackStart;
            if (TelegraphRules.Follows(t, m_AttackWindup))
            {
                m_AttackAim = AimAt(target, Perception.AimPoint(target, 0.6f), m_AttackWindup - t);
                m_Robot.FaceNow(target.Position, dt);
            }
            else if (!m_AimStopped)
            {
                m_AimStopped = true;
                if (TelegraphRules.Aimed(m_AttackKind)) m_Robot.SetAnchor(m_AttackAim); // every peer: where the shot will go
            }
            if (t < m_AttackWindup) return;
            AttackTarget = null;
            AttackStandUntil = now + (Blow != null ? BlowRules.After : TelegraphRules.StandAfter); // (a staff's blow is seen through: the player's moment)
            if (m_AttackKind == AttackKind.Shoot && m_Robot.Traits.BurstTime > 0f && target is PlayerController) BeginBurstServer(now);
            else m_Robot.Roles.AttackServer(target, m_AttackAim);
        }

        /// <summary>Server: switched off (or the game stopped) in the middle of a windup or a burst — nothing more lands.</summary>
        internal void CancelAttackServer()
        {
            AttackTarget = null;
            AttackStandUntil = 0f;
            m_BurstStart = -1f;
        }

        // the burst of a rotary gun (MinigunRules): when it began, where it goes, its rounds
        float m_BurstStart = -1f;

        Vector3 m_BurstAim;

        int m_BurstSeed, m_BurstFired, m_BurstTotal;

        /// <summary>Server: its gun is firing a burst (it stands, and starts nothing else).</summary>
        internal bool Bursting => m_BurstStart >= 0f;

        /// <summary>A player's body for a round: a capsule this wide over their feet, this far short of their height's ends, metres.</summary>
        const float BodyRadius = 0.3f, BodyInset = 0.15f;

        /// <summary>Server: the windup is over — the burst into the point the aim stopped on begins (every peer shows it: <see cref="RobotController.PulseBurst"/>).</summary>
        void BeginBurstServer(float now)
        {
            m_BurstStart = now;
            m_BurstAim = m_AttackAim;
            m_BurstSeed = RobotGun.SeedOf(m_Robot.NetId, m_AttackAim);
            m_BurstFired = 0;
            m_BurstTotal = MinigunRules.ShotsBy(m_Robot.Traits.BurstTime - 1e-4f, m_Robot.Traits.BurstRate);
            m_Robot.SetAnchor(m_AttackAim);
            m_Robot.Pulse(RobotController.PulseBurst);
        }

        /// <summary>Server, every frame of a burst: the rounds due by now fly; the last one sent, it goes to a dock to reload.</summary>
        void UpdateBurstServer(float now)
        {
            m_Robot.Agent.isStopped = true;
            var traits = m_Robot.Traits;
            int due = Mathf.Min(MinigunRules.ShotsBy(now - m_BurstStart, traits.BurstRate), m_BurstTotal);
            for (; m_BurstFired < due; m_BurstFired++) RoundServer(m_BurstFired);
            if (m_BurstFired < m_BurstTotal || now - m_BurstStart < traits.BurstTime) return;
            m_BurstStart = -1f;
            AttackStandUntil = now + TelegraphRules.StandAfter;
            // its ammunition spent: off to a charging dock to reload, blind and deaf to players on the way (RobotBrain.Spend)
            m_Robot.Brain.Spend(m_Robot.Roles.ChargeSpotServer(), now);
        }

        /// <summary>Server: one round of the burst — the first player's body it passes through (no wall before it) is hit.</summary>
        void RoundServer(int shot)
        {
            var from = m_Robot.Muzzle != null ? m_Robot.Muzzle.position : m_Robot.Feet + Vector3.up * 1.1f;
            var to = MinigunRules.PointOf(from, m_BurstAim, m_BurstSeed, shot, m_Robot.Traits.BurstSpread);
            PlayerController first = null;
            float nearest = float.MaxValue;
            foreach (var p in PlayerController.All)
            {
                if (p == null || p.IsDown) continue;
                var feet = p.Position;
                if (!MinigunRules.Hits(from, to, m_Robot.Traits.AttackRange, feet + Vector3.up * (BodyRadius + BodyInset),
                        feet + Vector3.up * Mathf.Max(p.Height - BodyRadius - BodyInset, BodyRadius + BodyInset), BodyRadius, out var at)) continue;
                float d = (at - from).sqrMagnitude;
                if (d >= nearest || Perception.WallBetween(from, at)) continue;
                nearest = d;
                first = p;
            }
            if (first != null) first.HitServer(m_Robot.transform.position, m_Robot.Cause);
        }

        float m_ShownAt = -1f;

        Vector3 m_ShownAim;

        bool m_ShownAct;

        // the attack shown: its kind and windup (a blow at a robot: PulseReadyFoe)
        AttackKind m_ShownKind;

        float m_ShownWindup = 0.5f;

        float m_TracerWidth = -1f;

        /// <summary>The sight line of an aiming gun and the flash of its shot are this wide, of the tracer's own width.</summary>
        const float SightWidth = 0.3f, SightHeldWidth = 0.55f;

        /// <summary>The sight line stops this far short of the player it is on (inside their camera it would fill the screen), metres.</summary>
        const float SightShort = 0.5f;

        /// <summary>The flash of a shot stays this long, seconds.</summary>
        const float ShotFlash = 0.08f;

        /// <summary>Every peer: the pulse that starts a windup or a gun's burst. True if the effect was that.</summary>
        internal bool OnAttackPulse(byte effect)
        {
            if (effect == RobotController.PulseBurst)
            {
                var aim = m_Robot.HasAnchor ? m_Robot.Anchor : m_ShownAim;
                var traits = m_Robot.Traits;
                if (m_Robot.Gun != null) m_Robot.Gun.Burst(aim, traits.BurstTime, traits.BurstRate, traits.BurstSpread, RobotGun.SeedOf(m_Robot.NetId, aim));
                m_ShownAt = -1f;
                return true;
            }
            bool staff = BlowRules.OfPulse(effect, out var blow, out bool atRobot);
            if (!staff && effect != RobotController.PulseReady && effect != RobotController.PulseReadyFoe) return false;
            atRobot |= effect == RobotController.PulseReadyFoe;
            var kind = RescueRules.Blow(atRobot, m_Robot.Traits.Attack);
            var settings = BlowRules.Of(m_Robot.Traits.Blows, blow);
            float windup = Mathf.Max(settings != null ? settings.Windup : atRobot ? m_Robot.Traits.FoeWindup : m_Robot.Traits.Windup, 0.05f);
            m_ShownKind = kind;
            m_ShownWindup = windup;
            m_ShownAt = Time.time;
            m_ShownAct = false;
            m_ShownAim = m_Robot.Muzzle != null ? m_Robot.Muzzle.position + m_Robot.Muzzle.forward * m_Robot.Traits.AttackRange : m_Robot.Position;
            var anim = m_Robot.GetComponent<RobotAnimator>();
            if (anim != null) anim.Telegraph(kind, windup, atRobot, blow);
            if (kind == AttackKind.Shoot && m_Robot.Gun != null) m_Robot.Gun.Ready(windup); // (its laser sight comes on, the barrels spin up)
            if (m_Robot.Tripod != null) m_Robot.Tripod.Strike(windup / TripodGait.StrikeHit); // (the boom comes down as the windup ends)
            var bank = Audio.Sfx.Bank;
            // a rising servo for what is drawn back; the faster the windup, the higher
            float pitch = Mathf.Clamp(0.75f / windup, 0.9f, 2.2f);
            // by the kind of attack; a robot made of parts plays its sound set's windup instead (the shriek's ring stays)
            AudioClip clip;
            float volume = 0.8f, clipPitch = pitch;
            switch (kind)
            {
                case AttackKind.Shoot:
                    clip = bank?.CameraBeep; volume = 0.9f; clipPitch = 1.3f;
                    break;
                case AttackKind.Gas:
                    clip = bank?.GasHiss; volume = 0.45f; clipPitch = 1.6f;
                    break;
                case AttackKind.Shriek:
                    clip = bank?.MotorTurbine; volume = 0.9f; clipPitch = 1.8f;
                    if (m_Robot.RadioRipplePrefab != null)
                    {
                        // the ring of its reach, drawn in to it: who stands inside when it closes is stunned
                        var ring = Object.Instantiate(m_Robot.RadioRipplePrefab, m_Robot.transform.position, Quaternion.identity);
                        ring.StartRadius = m_Robot.Traits.RoleRadius;
                        ring.EndRadius = 0.3f;
                        ring.Duration = windup;
                    }
                    break;
                default:
                    clip = bank?.MotorServo;
                    break;
            }
            var own = OwnSounds(kind) ? m_Robot.Sounds.Windup : null;
            if (own != null) Audio.Sfx.At(own, m_Robot.Position, 0.8f, Audio.Sfx.Group.Robots, pitch);
            else Audio.Sfx.At(clip, m_Robot.Position, volume, Audio.Sfx.Group.Robots, clipPitch);
            return true;
        }

        /// <summary>
        /// Its sound set's windup and strike are of its own attack (the nurse's syringe): a blow of another kind (the hammer
        /// it takes to a robot) sounds like the common one.
        /// </summary>
        bool OwnSounds(AttackKind kind) => m_Robot.Sounds != null && kind == m_Robot.Traits.Attack;

        /// <summary>Every peer, every frame: the windup shown — a gun's sight line on the player, then on the spot it stopped on; the whoosh of a blow.</summary>
        internal void ShowAttack()
        {
            if (m_ShownAt < 0f) return;
            float windup = m_ShownWindup;
            float t = Time.time - m_ShownAt;
            var kind = m_ShownKind;
            if (m_Robot.IsHacked || m_Robot.ArmedShown && kind != AttackKind.Hit) t = float.MaxValue; // switched off, or turned on a robot in the middle of an attack on a player (NurseTakes.Drops): the show is over
            if (!m_ShownAct && t >= windup && t < windup + 1f)
            {
                m_ShownAct = true;
                var strike = OwnSounds(kind) ? m_Robot.Sounds.Strike : null;
                if (strike != null) Audio.Sfx.At(strike, m_Robot.Position, 0.9f, Audio.Sfx.Group.Robots);
                else if (TelegraphRules.Melee(kind)) Audio.Sfx.At(Audio.Sfx.Bank?.NetThrow, m_Robot.Position, 0.9f, Audio.Sfx.Group.Robots); // a whoosh
            }
            if (m_Robot.Gun != null && kind == AttackKind.Shoot && t < windup)
            {
                // the arm itself aims: its laser runs along the bore onto the player, then onto the spot the aim stopped on
                if (TelegraphRules.Follows(t, windup))
                {
                    var seen = m_Robot.FocusClient != Detector.Nobody ? PlayerController.Find(m_Robot.FocusClient) : null;
                    if (seen != null) m_ShownAim = Perception.AimPoint(seen, 0.6f);
                }
                else if (m_Robot.HasAnchor) m_ShownAim = m_Robot.Anchor;
                m_Robot.Gun.AimAt(m_ShownAim);
            }
            else if (m_Robot.Tracer != null && kind == AttackKind.Shoot && t < windup)
            {
                if (m_TracerWidth < 0f) m_TracerWidth = m_Robot.Tracer.widthMultiplier;
                bool follows = TelegraphRules.Follows(t, windup);
                if (follows)
                {
                    var seen = m_Robot.FocusClient != Detector.Nobody ? PlayerController.Find(m_Robot.FocusClient) : null;
                    if (seen != null) m_ShownAim = Perception.AimPoint(seen, 0.6f);
                }
                else if (m_Robot.HasAnchor) m_ShownAim = m_Robot.Anchor;
                AimTracer(m_ShownAim, SightShort);
                m_Robot.Tracer.widthMultiplier = m_TracerWidth * (follows ? SightWidth : SightHeldWidth);
                m_Robot.Tracer.enabled = true;
            }
            if (t >= windup + ShotFlash)
            {
                if (m_Robot.Tracer != null && kind == AttackKind.Shoot)
                {
                    m_Robot.Tracer.enabled = false;
                    if (m_TracerWidth >= 0f) m_Robot.Tracer.widthMultiplier = m_TracerWidth;
                }
                m_ShownAt = -1f;
            }
        }

        /// <summary>Every peer: the shot — the tracer at its full width from the muzzle to where it was aimed.</summary>
        internal void ShowShot()
        {
            if (m_Robot.Tracer == null) return;
            if (m_TracerWidth < 0f) m_TracerWidth = m_Robot.Tracer.widthMultiplier;
            if (m_ShownAt >= 0f)
            {
                if (m_Robot.HasAnchor) m_ShownAim = m_Robot.Anchor;
                AimTracer(m_ShownAim, 0f);
                m_ShownAt = Time.time - Mathf.Max(m_Robot.Traits.Windup, 0.05f); // (the flash is counted from the shot heard, not from the windup's own clock)
                m_ShownAct = true;
            }
            m_Robot.Tracer.widthMultiplier = m_TracerWidth;
            m_Robot.Tracer.enabled = true;
            m_Robot.CancelInvoke(nameof(HideTracer));
            m_Robot.Invoke(nameof(HideTracer), ShotFlash);
        }

        void HideTracer()
        {
            if (m_Robot.Tracer != null) m_Robot.Tracer.enabled = false;
        }

        /// <summary>The tracer (a line in the muzzle's frame) from the muzzle towards <paramref name="point"/>, ending <paramref name="shortBy"/> before it.</summary>
        void AimTracer(Vector3 point, float shortBy)
        {
            var from = m_Robot.Tracer.transform.position;
            var to = point - from;
            float length = Mathf.Max(to.magnitude - shortBy, 0.1f);
            m_Robot.Tracer.SetPosition(0, Vector3.zero);
            m_Robot.Tracer.SetPosition(1, m_Robot.Tracer.transform.InverseTransformPoint(from + to.normalized * length));
        }
    }
}
