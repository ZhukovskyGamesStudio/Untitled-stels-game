using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What a mobile robot does besides its rounds (RobotTraits.Role; saved in configs: append only). The numbers of a
    /// role are <see cref="RobotTraits.RolePeriod"/>, <see cref="RobotTraits.RoleRadius"/>,
    /// <see cref="RobotTraits.RoleDuration"/> and <see cref="RobotTraits.RoleLimit"/>.
    /// </summary>
    public enum RobotRole : byte
    {
        None,
        /// <summary>Shuts the doors players left open and sets hacked locks again (Limit: locks per house).</summary>
        Warden,
        /// <summary>Screws the crawl-way grilles players took off back on.</summary>
        Repairman,
        /// <summary>Every Period puffs a cloud of smoke of Radius for Duration: players see a few steps.</summary>
        Smoker,
        /// <summary>Pours out sticky goo for a puddle of Radius every Period while it rolls; it lies for Duration (the polluter: a washing machine gone wrong).</summary>
        Mopper,
        /// <summary>Breaks the shut and locked doors in its way for good while it is after someone.</summary>
        Driller,
        /// <summary>Stands still as a crate until a player tries to search it; then hunts them, loses them, and freezes in another room.</summary>
        Mimic,
        /// <summary>Picks one player and stalks them (every Period it learns roughly where they are); caught, they go to its lair and it picks the next.</summary>
        Maniac,
    }

    /// <summary>What a robot does to the player it has caught up with (RobotTraits.Attack; saved in configs: append only).</summary>
    public enum AttackKind : byte
    {
        /// <summary>A hit: the player goes down.</summary>
        Hit,
        /// <summary>Throws a net: the player stands held until they tear out of it.</summary>
        Net,
        /// <summary>A shot from a distance, when nothing is between them.</summary>
        Shoot,
        /// <summary>A sedative: the player is out whatever their health (the nurse then carries them to a bed).</summary>
        Sedate,
        /// <summary>Talks at them, loudly: a noise of Radius that every robot with ears comes to.</summary>
        Pester,
        /// <summary>Sprays a cloud of laughing gas of Radius round itself for Duration.</summary>
        Gas,
        /// <summary>An ultrasonic shriek: every player within Radius is stunned for Duration.</summary>
        Shriek,
    }

    /// <summary>What a warden does with a door.</summary>
    public enum DoorJob : byte { None, Relock, HangLock }

    /// <summary>The rules of the roles and the attacks (pure, unit tested).</summary>
    /// <summary>What a role does this moment (<see cref="RoleRules.Act"/>); Patch, the doors and the grilles restart its period.</summary>
    public enum RoleAct : byte { None, Patch, SeekDoor, SeekGrille, Break, Stalk }

    public static class RoleRules
    {
        /// <summary>Attacks that work from a distance and need a clear line; the robot stands to make them.</summary>
        public static bool Ranged(AttackKind kind) => kind is AttackKind.Net or AttackKind.Shoot or AttackKind.Shriek or AttackKind.Gas or AttackKind.Pester;

        /// <summary>A wall between them stops it (a shriek, gas and talk go round corners).</summary>
        public static bool NeedsLine(AttackKind kind) => kind is AttackKind.Hit or AttackKind.Net or AttackKind.Shoot or AttackKind.Sedate;

        /// <summary>How often a driller on a chase looks for doors and walls to break, seconds.</summary>
        public const float DrillEvery = 0.4f;

        /// <summary>
        /// What a robot's role does now, between its errands: the smoker puffs and the mopper (while it rolls) leaves a
        /// patch every period of its rounds; the warden goes looking for a door and the repairman for a grille; the driller
        /// breaks what is in its way while it hunts; the maniac stalks all the time. Calm is on its rounds and not resting.
        /// </summary>
        public static RoleAct Act(RobotRole role, RobotState state, bool resting, bool rolling, float now, float last, float period)
        {
            bool calm = state == RobotState.Patrol && !resting;
            return role switch
            {
                RobotRole.Smoker when calm && Due(now, last, period) => RoleAct.Patch,
                RobotRole.Mopper when calm && rolling && Due(now, last, period) => RoleAct.Patch,
                RobotRole.Warden when calm && Due(now, last, period) => RoleAct.SeekDoor,
                RobotRole.Repairman when calm && Due(now, last, period) => RoleAct.SeekGrille,
                RobotRole.Driller when state is RobotState.Chase or RobotState.Investigate && Due(now, last, DrillEvery) => RoleAct.Break,
                RobotRole.Maniac => RoleAct.Stalk,
                _ => RoleAct.None,
            };
        }

        /// <summary>The periodic thing is due (the first one a period after the start).</summary>
        public static bool Due(float now, float last, float period) => period > 0f && now - last >= period;

        /// <summary>
        /// What a warden does with a door: only a shut one is its business — an open door it leaves open (the user's rule,
        /// 2026-12-18). A lock the team hacked it sets again; now and then (<paramref name="hangDue"/>) it hangs a padlock on
        /// a door that has no lock at all; each costs one of its charges (<paramref name="locksLeft"/>, then it goes to
        /// recharge: <see cref="WardenRecharges"/>). A vault, a key door — not its business.
        /// </summary>
        public static DoorJob Warden(bool open, bool hasLock, bool lockHacked, bool special, int locksLeft, bool hangDue = false)
        {
            if (special || open || locksLeft <= 0) return DoorJob.None;
            if (hasLock && lockHacked) return DoorJob.Relock;
            if (!hasLock && hangDue) return DoorJob.HangLock;
            return DoorJob.None;
        }

        /// <summary>A warden that has set <paramref name="used"/> of its <paramref name="perCharge"/> locks (0: no limit) is empty: off to a charging dock.</summary>
        public static bool WardenRecharges(int used, int perCharge) => perCharge > 0 && used >= perCharge;

        /// <summary>The nearest of the spots within <paramref name="radius"/> on the robot's floor, −1 if none.</summary>
        public static int Nearest(Vector3 from, IReadOnlyList<Vector3> spots, float radius)
        {
            int best = -1;
            float bestDistance = radius;
            for (int i = 0; i < spots.Count; i++)
            {
                if (Mathf.Abs(spots[i].y - from.y) > 1.6f) continue;
                float d = Vector3.Distance(spots[i], from);
                if (d <= bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Whom a maniac stalks next: the first of the players (in the order of their ids, starting at a seeded place) who is
        /// up and about; none up — nobody (−1).
        /// </summary>
        public static int NextPrey(IReadOnlyList<bool> up, int start)
        {
            int n = up.Count;
            for (int k = 0; k < n; k++)
            {
                int i = ((start % n) + n + k) % n;
                if (up[i]) return i;
            }
            return -1;
        }

        /// <summary>Work this high above its feet (metres) a repairman goes up the wall for.</summary>
        public static bool Climbs(float height) => height > 1.2f;

        /// <summary>Seconds a robot spends at its work once it is there (longer up a wall).</summary>
        public static float WorkTime(bool climbing) => climbing ? 4f : 1.2f;

        /// <summary>How far up the wall a climbing body is, <paramref name="t"/> 0 … 1 of the climb eased (pure): 0 on the floor, 1 at the top.</summary>
        public static float ClimbEase(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        /// <summary>
        /// A driller breaks the wall ahead when the way round is much longer than the way through (or there is none):
        /// <paramref name="straight"/> metres to where its prey is, <paramref name="path"/> metres by the floor.
        /// </summary>
        public static bool WorthBreaking(float straight, float path, bool noWay) =>
            straight < 14f && (noWay || float.IsInfinity(path) || path > straight * 2f + 4f);

        /// <summary>Whom a shriek or a cloud reaches: within the radius on the same floor.</summary>
        public static bool Reaches(Vector3 from, Vector3 to, float radius) =>
            Mathf.Abs(to.y - from.y) <= Player.Hazards.Height && new Vector2(to.x - from.x, to.z - from.z).sqrMagnitude <= radius * radius;
    }
}
