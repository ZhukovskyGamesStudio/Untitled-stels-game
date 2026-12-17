using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A renegade's quarrel with the servants (server; <see cref="RescueRules"/>, <see cref="RobotTraits.FightsServants"/>:
    /// the nurse). Its eye looks at the other robots too: the sight of a servant dragging a knocked-out player turns it on
    /// the servants for the rest of the house, and the robot it goes for is handed to the brain as a sighting
    /// (<see cref="RobotTarget"/>) — it warns, chases and strikes it like an intruder, with a blow
    /// (<see cref="RobotRoles.AttackServer"/>). A servant's side of it: the servant she goes for, and any that sees her
    /// going for a robot, fights back (<see cref="RescueRules.Answers"/>, <see cref="RobotBrain.FightBack"/>).
    /// </summary>
    public sealed class RobotFeud
    {
        readonly RobotController m_Robot;

        internal RobotFeud(RobotController owner)
        {
            m_Robot = owner;
        }

        readonly List<SeenRobot> m_Seen = new();
        readonly List<RobotController> m_Who = new();

        /// <summary>Server: it has turned on the servants (until the house ends).</summary>
        public bool Hostile { get; private set; }

        /// <summary>Server: it is after a robot right now (warning it or chasing it), its hands free: the weapon is out.</summary>
        internal bool Armed
        {
            get
            {
                var brain = m_Robot.Brain;
                if (brain == null || m_Robot.Profile == null || !m_Robot.Traits.FightsServants || m_Robot.Hauling || m_Robot.IsHacked) return false;
                return (brain.State == RobotState.Chase && brain.Target is RobotTarget)
                    || (brain.State == RobotState.Alerted && brain.Suspect is RobotTarget);
            }
        }

        /// <summary>
        /// Server: the frame's sighting with the robots in it — <paramref name="best"/> is the strongest contact with a
        /// player; the servant it goes for takes its place when it drags a body or no player is sensed.
        /// </summary>
        internal Sighting Sense(Sighting best)
        {
            if (!m_Robot.Traits.FightsServants) return AnswerSense(best);
            var brain = m_Robot.Brain;
            var busy = brain.State == RobotState.Chase ? brain.Target : brain.State == RobotState.Alerted ? brain.Suspect : null;
            // the servant she warns or chases answers her even with its back to her: it knows it is being gone for
            if (busy is RobotTarget gone) gone.Robot.Feud.Provoke(m_Robot, true);
            if (!m_Robot.Senses.HasEyes) return best;
            m_Seen.Clear();
            m_Who.Clear();
            foreach (var other in RobotController.Robots)
            {
                if (other == null || other == m_Robot || other.Profile == null) continue;
                var seen = new SeenRobot
                {
                    Faction = other.Faction,
                    Off = other.IsHacked,
                    Flies = other.Traits.HoverHeight > 0f,
                    Drags = other.Carrier.Prey != null,
                    Distance = Vector3.Distance(other.Feet, m_Robot.Feet),
                };
                // (rays only at those it could go for at all: a servant, switched on, on the floor)
                if (!RescueRules.Foe(seen, true) || !Sees(other)) continue;
                if (RescueRules.Provokes(seen)) Hostile = true;
                m_Seen.Add(seen);
                m_Who.Add(other);
            }
            int pick = RescueRules.Pick(m_Seen, Hostile);
            // the carrier she is already after stays hers while she sees it with its body: with two of them in sight she
            // does not turn from one to the other and back, starting her warning over each time
            if (busy is RobotTarget carrier && carrier.Robot.Carrier.Prey != null && m_Who.Contains(carrier.Robot)) return SightingOf(carrier.Robot);
            if (pick >= 0 && m_Seen[pick].Drags)
            {
                // a body in a servant's hand comes before whoever she is busy with: she lets that one go, and a blow
                // already raised at them does not land
                var foe = m_Who[pick].AsTarget;
                var telegraph = m_Robot.Telegraph;
                if (telegraph.AttackTarget != null && telegraph.AttackTarget != foe) telegraph.CancelAttackServer();
                brain.TurnOn(foe, Time.time);
                return SightingOf(m_Who[pick]);
            }
            // busy (the brain takes sightings of its own target only): a robot she is after stays hers while she sees it,
            // a player she is after is not left for a servant that drags nobody
            if (busy is RobotTarget mine) return m_Who.Contains(mine.Robot) ? SightingOf(mine.Robot) : best;
            if (busy != null || pick < 0 || !RescueRules.BeforePlayers(false, best.Rate)) return best;
            return SightingOf(m_Who[pick]);
        }

        /// <summary>
        /// Server, a servant: the renegade it fights back against stays in its sight like an intruder; one seen going for a
        /// robot (<see cref="Armed"/>) makes it answer — unless it is after a player (the one she goes for answers her anyway:
        /// <see cref="Sense"/>). Only renegades that fight the servants are looked at: rays only when
        /// one of them is after a robot or is this one's foe.
        /// </summary>
        Sighting AnswerSense(Sighting best)
        {
            if (m_Robot.Faction != Stealth.Level.Faction.Servant || !m_Robot.Senses.HasEyes) return best;
            var brain = m_Robot.Brain;
            var busy = brain.State == RobotState.Chase ? brain.Target : brain.State == RobotState.Alerted ? brain.Suspect : null;
            var foe = busy is RobotTarget t ? t.Robot : null;
            foreach (var other in RobotController.Robots)
            {
                if (other == null || other == m_Robot || other.Profile == null || !other.Traits.FightsServants || other.IsHacked) continue;
                if (other != foe && !other.Feud.Armed) continue;
                if (!Sees(other)) continue;
                if (other.Feud.Armed && busy is null or RobotTarget) Provoke(other, false);
                if (other == foe) return SightingOf(other);
            }
            return best;
        }

        /// <summary>
        /// Server, a servant: <paramref name="attacker"/> goes for it (<paramref name="mine"/>) or was seen going for a robot —
        /// it fights back (<see cref="RescueRules.Answers"/>). Not while it drags a body (busy taking it away) or is switched off.
        /// </summary>
        internal void Provoke(RobotController attacker, bool mine)
        {
            if (attacker == null || attacker.IsHacked || m_Robot.Brain == null || m_Robot.Hauling) return;
            var t = m_Robot.Traits;
            if (!RescueRules.Answers(m_Robot.Faction, m_Robot.IsHacked, t.CanAttack, t.Attack, t.HoverHeight > 0f, mine)) return;
            m_Robot.Brain.FightBack(attacker.AsTarget, Time.time);
        }

        Sighting SightingOf(RobotController foe) => new() { Target = foe.AsTarget, Rate = m_Robot.Traits.FoeNotice, ChasePoint = foe.Feet };

        /// <summary>Its eye sees the robot's middle: in range, in the cone (or right beside it), no wall between.</summary>
        bool Sees(RobotController other)
        {
            var senses = m_Robot.Senses;
            var eye = m_Robot.EyePosition;
            var aim = Perception.AimPoint(other.AsTarget, 0.6f);
            float distance = Vector3.Distance(eye, aim);
            if (distance > senses.ViewDistance) return false;
            var forward = m_Robot.transform.forward;
            var to = aim - eye;
            forward.y = 0f;
            to.y = 0f;
            float angle = to.sqrMagnitude < 1e-4f ? 0f : Vector3.Angle(forward, to);
            if (angle > senses.ViewAngle / 2f && distance > senses.PeripheralDistance) return false;
            return !Perception.WallBetween(eye, aim);
        }
    }
}
