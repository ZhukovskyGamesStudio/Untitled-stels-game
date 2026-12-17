using System.Collections.Generic;
using Stealth.Level;

namespace Stealth.Enemies
{
    /// <summary>What a robot that may turn on the servants sees of another robot this frame.</summary>
    public struct SeenRobot
    {
        public Faction Faction;
        /// <summary>Switched off: hacked or knocked out.</summary>
        public bool Off;
        /// <summary>Hovers: a blow from the floor does not reach it.</summary>
        public bool Flies;
        /// <summary>It has hold of a knocked-out player (<see cref="RescueRules.Holds"/>).</summary>
        public bool Drags;
        /// <summary>How far it is, metres.</summary>
        public float Distance;
    }

    /// <summary>
    /// A renegade that takes the servants' captives from them (<see cref="RobotTraits.FightsServants"/>: the nurse) — pure,
    /// unit tested. It leaves the other robots alone until it sees a servant drag a knocked-out player; that turns it on
    /// the servants for the rest of the house: it knocks the carrier out, takes the body to its own place, and from then on
    /// strikes every servant it sees on the floor. The servants fight back (<see cref="Answers"/>).
    /// </summary>
    public static class RescueRules
    {
        /// <summary>A carrier has hold of a body: taking it by the ankle, or dragging and putting down the one it holds.</summary>
        public static bool Holds(HaulStep step, bool held) => step == HaulStep.Lift || (held && step is HaulStep.Carry or HaulStep.Put);

        /// <summary>The sight that turns it on the servants: one of them, switched on, with a body in its hand.</summary>
        public static bool Provokes(in SeenRobot r) => r.Faction == Faction.Servant && r.Drags && !r.Off;

        /// <summary>
        /// A robot it goes for: a servant that is switched on and stands on the floor — any of them once it is
        /// <paramref name="hostile"/>, before that only the one that drags a body.
        /// </summary>
        public static bool Foe(in SeenRobot r, bool hostile) => r.Faction == Faction.Servant && !r.Off && !r.Flies && (hostile || r.Drags);

        /// <summary>Whom of those it sees it goes for: one that drags a body before the rest, the nearer first; −1: nobody.</summary>
        public static int Pick(IReadOnlyList<SeenRobot> seen, bool hostile)
        {
            int best = -1;
            for (int i = 0; i < seen.Count; i++)
            {
                var r = seen[i];
                if (!Foe(r, hostile)) continue;
                if (best < 0 || (r.Drags && !seen[best].Drags) || (r.Drags == seen[best].Drags && r.Distance < seen[best].Distance)) best = i;
            }
            return best;
        }

        /// <summary>
        /// A robot before a player it senses at <paramref name="playerRate"/>: the one that drags a body always (the rescue
        /// first), any other servant only when it senses no player — its patients come before its grudge.
        /// </summary>
        public static bool BeforePlayers(bool drags, float playerRate) => drags || playerRate <= 0f;

        /// <summary>
        /// What it strikes a target with: a player the attack of its kind (the nurse's syringe), a robot a blow (her hammer) —
        /// a shooter shoots it (a servant answering her from across the room).
        /// </summary>
        public static AttackKind Blow(bool atRobot, AttackKind own) => !atRobot || own == AttackKind.Shoot ? own : AttackKind.Hit;

        /// <summary>
        /// Who answers her (<see cref="RobotBrain.FightBack"/>), a servant switched on: one that can strike her from the floor —
        /// a blow or a shot (<see cref="CanStrike"/>) — whether she goes for it (<paramref name="mine"/>) or it sees her going
        /// for any robot; alone she wins the fight she starts, but its radio brings the others. A snitch only when she goes for
        /// it (it raises the alarm, not again for every blow it watches). One whose attack does not reach a robot (a net, gas, a
        /// flyer) keeps out of it, as does another renegade.
        /// </summary>
        public static bool Answers(Faction own, bool off, bool canAttack, AttackKind attack, bool flies, bool mine) =>
            own == Faction.Servant && !off && (canAttack ? CanStrike(attack, flies) : mine);

        /// <summary>An attack that reaches a robot: a blow from the floor (hit, syringe) or a shot.</summary>
        public static bool CanStrike(AttackKind attack, bool flies) => !flies && attack is AttackKind.Hit or AttackKind.Sedate or AttackKind.Shoot;
    }
}
