using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// «Ready — act» (<see cref="TelegraphRules"/>): no attack of a robot lands at once. The server starts the windup
    /// (<see cref="RobotTraits.Windup"/>) and every peer shows it — the body draws back (<see cref="RobotAnimator.Telegraph"/>),
    /// a gun's sight line follows the player and stops, a shriek's ring is drawn in; the robot stands meanwhile, turned to
    /// its target until the aim stops. When the windup is over the attack acts (<see cref="AttackServer"/>) and harms only
    /// a player who is still where it goes. The point a shot or a net stopped on is replicated (<see cref="Detector.Anchor"/>).
    /// </summary>
    public partial class RobotController
    {
        IIntruder m_AttackTarget;
        float m_AttackStart, m_AttackStandUntil;
        Vector3 m_AttackAim;
        bool m_AimStopped;

        /// <summary>Server: in the middle of an attack (or just after it): it stands and does not turn after its target.</summary>
        public bool Attacking => m_AttackTarget != null || Time.time < m_AttackStandUntil;

        /// <summary>Server: the brain decided to attack — the windup starts on every peer (without one: the attack acts now).</summary>
        void BeginAttackServer(IIntruder target)
        {
            if (m_AttackTarget != null || target == null) return;
            var kind = Traits.Attack;
            var from = Muzzle != null ? Muzzle.position : Feet + Vector3.up * 1.1f;
            var at = Perception.AimPoint(target, 0.6f);
            // nothing to start: a wall between them, a player already in a net
            if (RoleRules.NeedsLine(kind) && Perception.WallBetween(from, at)) return;
            if (kind == AttackKind.Net && (target is not PlayerController player || player.Netted)) return;
            if (Traits.Windup <= 0f)
            {
                AttackServer(target, at);
                return;
            }
            m_AttackTarget = target;
            m_AttackStart = Time.time;
            m_AttackAim = at;
            m_AimStopped = false;
            if (TelegraphRules.Aimed(kind)) SetAnchor(NoAnchor);
            Pulse(PulseReady);
        }

        /// <summary>Server, every frame after the brain: the windup runs — it stands, follows its target until the aim stops, then acts.</summary>
        void UpdateAttackServer(float now, float dt)
        {
            if (m_AttackTarget == null)
            {
                if (now < m_AttackStandUntil) m_Agent.isStopped = true;
                return;
            }
            var target = m_AttackTarget;
            m_Agent.isStopped = true;
            float t = now - m_AttackStart;
            if (TelegraphRules.Follows(t, Traits.Windup))
            {
                m_AttackAim = Perception.AimPoint(target, 0.6f);
                FaceNow(target.Position, dt);
            }
            else if (!m_AimStopped)
            {
                m_AimStopped = true;
                if (TelegraphRules.Aimed(Traits.Attack)) SetAnchor(m_AttackAim); // every peer: where the shot will go
            }
            if (t < Traits.Windup) return;
            m_AttackTarget = null;
            m_AttackStandUntil = now + TelegraphRules.StandAfter;
            AttackServer(target, m_AttackAim);
        }

        /// <summary>Server: switched off (or the game stopped) in the middle of a windup — nothing lands.</summary>
        void CancelAttackServer()
        {
            m_AttackTarget = null;
            m_AttackStandUntil = 0f;
        }

        // ------------------------------------------------------------------ every peer

        float m_ShownAt = -1f;
        Vector3 m_ShownAim;
        bool m_ShownAct;
        float m_TracerWidth = -1f;

        /// <summary>The sight line of an aiming gun and the flash of its shot are this wide, of the tracer's own width.</summary>
        const float SightWidth = 0.3f, SightHeldWidth = 0.55f;
        /// <summary>The sight line stops this far short of the player it is on (inside their camera it would fill the screen), metres.</summary>
        const float SightShort = 0.5f;
        /// <summary>The flash of a shot stays this long, seconds.</summary>
        const float ShotFlash = 0.08f;

        /// <summary>Every peer: the pulse that starts a windup. True if the effect was that.</summary>
        bool OnAttackPulse(byte effect)
        {
            if (effect != PulseReady) return false;
            var kind = Traits.Attack;
            float windup = Mathf.Max(Traits.Windup, 0.05f);
            m_ShownAt = Time.time;
            m_ShownAct = false;
            m_ShownAim = Muzzle != null ? Muzzle.position + Muzzle.forward * Traits.AttackRange : Position;
            var anim = GetComponent<RobotAnimator>();
            if (anim != null) anim.Telegraph(kind, windup);
            if (Tripod != null) Tripod.Strike(windup / TripodGait.StrikeHit); // (the boom comes down as the windup ends)
            var bank = Audio.Sfx.Bank;
            // a rising servo for what is drawn back; the faster the windup, the higher
            float pitch = Mathf.Clamp(0.75f / windup, 0.9f, 2.2f);
            switch (kind)
            {
                case AttackKind.Shoot:
                    Audio.Sfx.At(bank?.CameraBeep, Position, 0.9f, Audio.Sfx.Group.Robots, 1.3f);
                    break;
                case AttackKind.Gas:
                    Audio.Sfx.At(bank?.GasHiss, Position, 0.45f, Audio.Sfx.Group.Robots, 1.6f);
                    break;
                case AttackKind.Shriek:
                    Audio.Sfx.At(bank?.MotorTurbine, Position, 0.9f, Audio.Sfx.Group.Robots, 1.8f);
                    if (RadioRipplePrefab != null)
                    {
                        // the ring of its reach, drawn in to it: who stands inside when it closes is stunned
                        var ring = Instantiate(RadioRipplePrefab, transform.position, Quaternion.identity);
                        ring.StartRadius = Traits.RoleRadius;
                        ring.EndRadius = 0.3f;
                        ring.Duration = windup;
                    }
                    break;
                default:
                    Audio.Sfx.At(bank?.MotorServo, Position, 0.8f, Audio.Sfx.Group.Robots, pitch);
                    break;
            }
            return true;
        }

        /// <summary>Every peer, every frame: the windup shown — a gun's sight line on the player, then on the spot it stopped on; the whoosh of a blow.</summary>
        void ShowAttack()
        {
            if (m_ShownAt < 0f) return;
            float windup = Mathf.Max(Traits.Windup, 0.05f);
            float t = Time.time - m_ShownAt;
            var kind = Traits.Attack;
            if (IsHacked) t = float.MaxValue; // switched off: the show is over
            if (!m_ShownAct && t >= windup && t < windup + 1f)
            {
                m_ShownAct = true;
                if (TelegraphRules.Melee(kind)) Audio.Sfx.At(Audio.Sfx.Bank?.NetThrow, Position, 0.9f, Audio.Sfx.Group.Robots); // a whoosh
            }
            if (Tracer != null && kind == AttackKind.Shoot && t < windup)
            {
                if (m_TracerWidth < 0f) m_TracerWidth = Tracer.widthMultiplier;
                bool follows = TelegraphRules.Follows(t, windup);
                if (follows)
                {
                    var seen = FocusClient != Nobody ? PlayerController.Find(FocusClient) : null;
                    if (seen != null) m_ShownAim = Perception.AimPoint(seen, 0.6f);
                }
                else if (HasAnchor) m_ShownAim = Anchor;
                AimTracer(m_ShownAim, SightShort);
                Tracer.widthMultiplier = m_TracerWidth * (follows ? SightWidth : SightHeldWidth);
                Tracer.enabled = true;
            }
            if (t >= windup + ShotFlash)
            {
                if (Tracer != null && kind == AttackKind.Shoot)
                {
                    Tracer.enabled = false;
                    if (m_TracerWidth >= 0f) Tracer.widthMultiplier = m_TracerWidth;
                }
                m_ShownAt = -1f;
            }
        }

        /// <summary>Every peer: the shot — the tracer at its full width from the muzzle to where it was aimed.</summary>
        void ShowShot()
        {
            if (Tracer == null) return;
            if (m_TracerWidth < 0f) m_TracerWidth = Tracer.widthMultiplier;
            if (m_ShownAt >= 0f)
            {
                if (HasAnchor) m_ShownAim = Anchor;
                AimTracer(m_ShownAim, 0f);
                m_ShownAt = Time.time - Mathf.Max(Traits.Windup, 0.05f); // (the flash is counted from the shot heard, not from the windup's own clock)
                m_ShownAct = true;
            }
            Tracer.widthMultiplier = m_TracerWidth;
            Tracer.enabled = true;
            CancelInvoke(nameof(HideTracer));
            Invoke(nameof(HideTracer), ShotFlash);
        }

        void HideTracer()
        {
            if (Tracer != null) Tracer.enabled = false;
        }

        /// <summary>The tracer (a line in the muzzle's frame) from the muzzle towards <paramref name="point"/>, ending <paramref name="shortBy"/> before it.</summary>
        void AimTracer(Vector3 point, float shortBy)
        {
            var from = Tracer.transform.position;
            var to = point - from;
            float length = Mathf.Max(to.magnitude - shortBy, 0.1f);
            Tracer.SetPosition(0, Vector3.zero);
            Tracer.SetPosition(1, Tracer.transform.InverseTransformPoint(from + to.normalized * length));
        }
    }
}
