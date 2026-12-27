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
    /// The roles and the attacks of the mobile robots (server; the rules are <see cref="RoleRules"/>): the warden's doors,
    /// the repairman's grilles, the smoke machine's and the cleaner's patches, the driller's doors, the mimic's sleep, the
    /// maniac's prey — and what each kind does to the player it has caught up with (a hit, a net, a shot, a sedative,
    /// loud talk, gas, a shriek). Effects every peer shows go out as pulses.
    /// </summary>
    public sealed class RobotRoles
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static GameRoles Roles => Run.Roles;
        static GameWalls Walls => Run.Walls;

        readonly RobotController m_Robot;

        internal RobotRoles(RobotController owner)
        {
            m_Robot = owner;
        }

        float m_RoleAt;

        int m_RoleUses;

        Vector3? m_RoleErrand;

        System.Action m_RoleErrandDone;

        float m_RoleErrandUntil;

        internal Vector3 HomeSpot;

        internal ulong PreyId = Detector.Nobody;

        /// <summary>Server, on spawn: the role's start (a mimic goes to sleep where it stands, a lair is remembered).</summary>
        internal void BeginRoleServer()
        {
            HomeSpot = m_Robot.transform.position;
            m_RoleAt = Time.time;
            if (m_Robot.Traits.Role == RobotRole.Mimic) m_Robot.Brain.SetDock(m_Robot.transform.position, m_Robot.transform.forward, Time.time);
        }

        /// <summary>
        /// Server: the attack acts (<see cref="RobotTraits.Attack"/>) — after its windup, see <see cref="BeginAttackServer"/>.
        /// What every peer sees and hears happens whether it lands or not; the harm — only if the player did not use the
        /// windup (<see cref="TelegraphRules.Lands"/>): <paramref name="aim"/> is the point a shot or a net stopped on.
        /// </summary>
        internal void AttackServer(IIntruder target, Vector3 aim)
        {
            if (target is RobotTarget foe)
            {
                StrikeRobotServer(foe, aim);
                return;
            }
            var kind = m_Robot.Traits.Attack;
            var from = m_Robot.Muzzle != null ? m_Robot.Muzzle.position : m_Robot.Feet + Vector3.up * 1.1f;
            var at = Perception.AimPoint(target, 0.6f);
            bool lands = !target.IsDown && Reaches(kind, target, at, aim)
                && !(RoleRules.NeedsLine(kind) && Perception.WallBetween(from, TelegraphRules.Aimed(kind) ? aim : at))
                && (m_Robot.Traits.HeardOnly <= 0f || m_Robot.Brain.Hears(Time.time)); // (the listener strikes only what it still hears)
            var player = target as PlayerController;
            switch (kind)
            {
                case AttackKind.Net:
                    // it flies there: who it catches is seen when it comes down (UpdateNetServer)
                    m_NetAim = aim;
                    m_NetLands = Perception.WallBetween(from, aim) ? -1f : Time.time + NetThrow.Flight(from, aim);
                    NetSpent = true;
                    m_Robot.SetAnchor(aim);
                    m_Robot.Pulse(RobotController.PulseNet);
                    m_Robot.Brain.Spend(ChargeSpotServer(), Time.time); // (a drone's one net: off to recharge)
                    return;
                case AttackKind.Pester:
                    NoiseSystem.EmitServer(m_Robot.transform.position, m_Robot.Traits.RoleRadius);
                    m_Robot.Pulse(RobotController.PulseTalk);
                    return;
                case AttackKind.Gas:
                    m_Robot.Pulse(RobotController.PulsePatch);
                    return;
                case AttackKind.Shriek:
                    foreach (var p in PlayerController.All)
                        if (RoleRules.Reaches(m_Robot.transform.position, p.transform.position, m_Robot.Traits.RoleRadius)) p.Ailments.DeafenServer(); // (deaf, not stunned: the user, 2026-12-17)
                    m_Robot.Pulse(RobotController.PulseShriek);
                    return;
                case AttackKind.Sedate:
                    if (!lands) break;
                    if (player != null) player.Vitals.KnockOutServer(m_Robot.Cause);
                    else target.HitServer(m_Robot.transform.position, m_Robot.Cause);
                    break;
                case AttackKind.Shoot:
                    m_Robot.Pulse(RobotController.PulseGun);
                    if (lands) target.HitServer(m_Robot.transform.position, m_Robot.Cause);
                    break;
                default:
                    if (lands) target.HitServer(m_Robot.transform.position, m_Robot.Cause);
                    break;
            }
            m_Robot.Brain.Spend(ChargeSpotServer(), Time.time);
            // down at once: it takes the body away itself (one on the last of its battery leaves it to another)
            if (lands && !m_Robot.Brain.OnReserve && m_Robot.Traits.CarriesPlayers && player != null && player.CanBeCarried) m_Robot.FetchServer(player);
        }

        Vector3 m_NetAim;

        float m_NetLands = -1f;

        /// <summary>Server: its net is thrown and it has not charged since (<see cref="RobotController.NetSpentShown"/>).</summary>
        internal bool NetSpent { get; private set; }

        /// <summary>Server, every frame: the net in the air comes down — on the player nearest to where it was thrown, if one is still there.</summary>
        internal void UpdateNetServer(float now)
        {
            if (NetSpent && m_NetLands < 0f && !m_Robot.Brain.Recharging) NetSpent = false; // (a new one from the dock)
            if (m_NetLands < 0f || now < m_NetLands) return;
            m_NetLands = -1f;
            PlayerController caught = null;
            float nearest = float.MaxValue;
            foreach (var p in PlayerController.All)
            {
                if (p == null || p.IsDown || p.Netted) continue;
                var at = Perception.AimPoint(p, 0.6f);
                float d = (at - m_NetAim).sqrMagnitude;
                if (d >= nearest || !TelegraphRules.Lands(AttackKind.Net, m_Robot.transform.position, at, m_NetAim, m_Robot.Traits.AttackRange) || Perception.WallBetween(m_NetAim, at)) continue;
                nearest = d;
                caught = p;
            }
            if (caught != null) caught.Ailments.NetServer();
        }

        /// <summary>The attack reaches where the target is now: a blow of a staff by its own reach and way out, any other by its kind.</summary>
        bool Reaches(AttackKind kind, IIntruder target, Vector3 at, Vector3 aim)
        {
            var body = m_Robot.transform;
            return m_Robot.Telegraph.Blow is { } blow
                ? BlowRules.Lands(blow, body.position, body.forward, at, target.IsCrouching)
                : TelegraphRules.Lands(kind, body.position, at, aim, m_Robot.Traits.AttackRange, m_Robot.Traits.HoverHeight);
        }

        /// <summary>
        /// Server: its blow at another robot acts (the nurse's hammer, <see cref="RobotFeud"/>). A robot still in reach, with no
        /// wall between, is knocked out for <see cref="RobotTraits.FoeKnockOut"/>: the body it dragged falls where it stands,
        /// and a carrier takes that body away itself — to its own place.
        /// </summary>
        void StrikeRobotServer(RobotTarget foe, Vector3 aim)
        {
            var victim = foe.Robot;
            if (victim == null || foe.IsDown) return;
            var kind = m_Robot.Telegraph.AttackFor(foe).kind; // (a blow; a servant that shoots shoots back)
            bool shot = kind == AttackKind.Shoot;
            if (shot) m_Robot.Pulse(RobotController.PulseGun);
            var from = shot && m_Robot.Muzzle != null ? m_Robot.Muzzle.position : m_Robot.Feet + Vector3.up * 1.1f;
            var at = Perception.AimPoint(foe, 0.6f);
            bool lands = Reaches(kind, foe, at, aim)
                && !Perception.WallBetween(from, shot ? aim : at);
            if (!lands) return;
            var body = victim.Carrier.Prey; // (taken before the blow: switched off, it lets the body go)
            victim.KnockOutServer(m_Robot.Traits.FoeKnockOut);
            if (body != null && m_Robot.Traits.CarriesPlayers && body.CanBeCarried) m_Robot.FetchServer(body);
        }

        /// <summary>
        /// Server: where it recharges (its attacks, its battery, a warden's locks) — the nearest charging dock of the house it
        /// may charge at (the core's robots only in a core charging room: <see cref="ChargingRooms.MayCharge"/>; one on its own
        /// floor before one on another; a free one before one another robot rests at or is off to — they would crowd one
        /// dock), else where it was put into the house; on the navmesh.
        /// </summary>
        internal Vector3 ChargeSpotServer()
        {
            var layout = ActiveLevel.Layout;
            var at = m_Robot.transform.position;
            var best = HomeSpot;
            float bestScore = float.PositiveInfinity;
            if (layout != null)
                foreach (var dock in layout.ChargingDocks)
                {
                    if (!ChargingRooms.MayCharge(RobotRoster.ZoneOf(m_Robot.Kind), layout.ZoneOf(layout.RoomOfDock(dock)))) continue;
                    if (ChargePower.RateAt(layout, dock.position, World.State.Opened) <= 0f) continue; // (a room switched off or burnt out)
                    float score = Vector3.Distance(dock.position, at) + (Perception.SameFloor(dock.position, at) ? 0f : 25f) + (DockTaken(dock.position) ? 40f : 0f);
                    if (score < bestScore) { bestScore = score; best = dock.position; }
                }
            return NavMesh.SamplePosition(best, out var hit, 2f, m_Robot.Agent.areaMask) ? hit.position : best;
        }

        /// <summary>Server: another robot rests at this dock or is off to charge at it.</summary>
        bool DockTaken(Vector3 dock)
        {
            const float Near = 1f; // (a robot rests 0.7 m in front of its dock: ChargingRooms.DockStandOff)
            foreach (var r in RobotController.Robots)
            {
                if (r == null || r == m_Robot || r.Brain == null) continue;
                bool there = r.Brain.Docked && Near3(r.Brain.DockSpot, dock, Near)
                             || r.Brain.Recharging && Near3(r.Brain.ChargeSpot, dock, Near);
                if (there) return true;
            }
            return false;

            static bool Near3(Vector3 a, Vector3 b, float near) => FlatMath.Distance(a, b) < near && Perception.SameFloor(a, b);
        }

        /// <summary>Server: the role's part of a frame; true while it drives the body (an errand to a door or a grille).</summary>
        internal bool UpdateRoleServer(float now, float dt)
        {
            var role = m_Robot.Traits.Role;
            if (role == RobotRole.None) return false;
            if (m_RoleErrand.HasValue) return RunRoleErrand(now, dt);
            if (role == RobotRole.Warden && UpdateWardenChargeServer(now)) return false; // (the brain walks it to the dock)
            if (m_Robot.Brain.Recharging) return false; // (off to charge: no errands on the way)
            bool rolling = role == RobotRole.Mopper && m_Robot.Agent.velocity.sqrMagnitude > 0.3f;
            switch (RoleRules.Act(role, m_Robot.State, m_Robot.Resting, rolling, now, m_RoleAt, m_Robot.Traits.RolePeriod))
            {
                case RoleAct.Patch: m_RoleAt = now; m_Robot.Pulse(RobotController.PulsePatch); break;
                case RoleAct.SeekDoor: m_RoleAt = now; return SeekDoor();
                case RoleAct.SeekGrille: m_RoleAt = now; return SeekGrille();
                case RoleAct.Break: m_RoleAt = now; BreakDoors(); BreakWall(); break;
                case RoleAct.Stalk: Stalk(now); break;
            }
            return false;
        }

        /// <summary>Server: walk to a spot, stand a moment, do the thing; given up after a while (a blocked way).</summary>
        void StartRoleErrand(Vector3 at, System.Action done)
        {
            m_RoleErrandLook = at;
            m_RoleWorkUntil = -1f;
            if (NavMesh.SamplePosition(at, out var hit, 1.5f, m_Robot.Agent.areaMask)) at = hit.position;
            m_RoleErrand = at;
            m_RoleErrandDone = done;
            m_RoleErrandUntil = Time.time + 25f;
            m_Robot.MoveTo(at, m_Robot.Traits.InvestigateSpeed);
        }

        bool RunRoleErrand(float now, float dt)
        {
            if (m_Robot.State != RobotState.Patrol || now > m_RoleErrandUntil) { EndRoleErrand(); return false; } // noticed someone: that first
            var flat = m_RoleErrand.Value - m_Robot.transform.position;
            flat.y = 0f;
            if (flat.magnitude > 1.3f && !m_Robot.Arrived) { m_Robot.Move(m_Robot.Traits.InvestigateSpeed); return true; }
            // there: it works a moment (a repairman at a high grille goes up the wall to it), then the thing is done
            m_Robot.Stop();
            m_Robot.Face(m_RoleErrandLook, dt);
            if (m_RoleWorkUntil < 0f)
            {
                Climbing = RoleRules.Climbs(m_RoleErrandLook.y - m_Robot.Feet.y);
                m_RoleWorkUntil = now + RoleRules.WorkTime(Climbing);
                return true;
            }
            if (now < m_RoleWorkUntil) return true;
            var done = m_RoleErrandDone;
            EndRoleErrand();
            done?.Invoke();
            m_Robot.Pulse(RobotController.PulseWork);
            m_Robot.PatrolToNextPoint();
            return true;
        }

        internal void EndRoleErrand()
        {
            m_RoleErrand = null;
            m_RoleErrandDone = null;
            m_RoleWorkUntil = -1f;
            Climbing = false;
        }

        internal bool Climbing;

        float m_RoleWorkUntil = -1f;

        Vector3 m_RoleErrandLook;

        static readonly List<Vector3> s_Spots = new();

        static readonly List<AutoDoor> s_Doors = new(), s_DoorsNear = new();

        static readonly List<VentGrille> s_Grilles = new();

        static readonly List<VentGrate> s_Grates = new();

        /// <summary>Server, the warden: the nearest door with something to put right — walk over, shut it, set its lock again.</summary>
        bool SeekDoor()
        {
            if (!InRun) return false;
            s_Spots.Clear();
            s_Doors.Clear();
            int left = m_Robot.Traits.RoleLimit <= 0 ? int.MaxValue : m_Robot.Traits.RoleLimit - m_LocksUsed;
            bool hang = RoleRules.Due(Time.time, m_HungAt, m_Robot.Traits.HangLockPeriod);
            ReachSearch.Near(m_Robot.transform.position, m_Robot.Traits.RoleRadius, s_DoorsNear);
            foreach (var d in s_DoorsNear)
            {
                if (d.Index < 0) continue;
                var job = RoleRules.Warden(d.State.Open, d.HasLock, d.HasLock && !d.Locked, d.Vault || d.Storage || d.NeedsKey, left, hang && d.Spot >= 0);
                if (job == DoorJob.None) continue;
                s_Doors.Add(d);
                s_Spots.Add(d.transform.position);
            }
            int i = RoleRules.Nearest(m_Robot.transform.position, s_Spots, m_Robot.Traits.RoleRadius);
            if (i < 0) return false;
            var door = s_Doors[i];
            // (on its own side of the door: a step back from the leaf)
            var side = m_Robot.transform.position - door.transform.position;
            float sign = Vector3.Dot(side, door.transform.forward) >= 0f ? 1f : -1f;
            StartRoleErrand(door.transform.position + door.transform.forward * sign * 1.1f, () =>
            {
                if (door == null || door.State.Open) return; // (opened meanwhile: an open door is not its business)
                if (!door.HasLock)
                {
                    if (!Roles.HangLockServer(door)) return;
                    m_HungAt = Time.time;
                    m_LocksUsed++;
                    return;
                }
                if (Roles.WardenDoorServer(door)) m_LocksUsed++;
            });
            return true;
        }

        /// <summary>When the warden last hung a padlock (<see cref="RobotTraits.HangLockPeriod"/> counts from the start, too).</summary>
        float m_HungAt;

        /// <summary>The warden's locks set or hung on this charge (<see cref="RobotTraits.RoleLimit"/> per charge).</summary>
        int m_LocksUsed;

        bool m_LocksCharging; // it went to recharge its locks

        bool m_WasRecharging; // (its brain was off to charge last frame)

        /// <summary>
        /// Server, the warden: its locks spent, it goes to a charging dock (seeing on the way: it can still report someone);
        /// charged, it has them all again. True while it is off to charge.
        /// </summary>
        bool UpdateWardenChargeServer(float now)
        {
            bool recharging = m_Robot.Brain.Recharging;
            if (m_WasRecharging && !recharging)
            {
                // back from any charge (its locks' or a flat battery's): it has them all again
                m_LocksCharging = false;
                m_LocksUsed = 0;
            }
            m_WasRecharging = recharging;
            if (m_LocksCharging) return true;
            if (!RoleRules.WardenRecharges(m_LocksUsed, m_Robot.Traits.RoleLimit) || m_Robot.Brain.Recharging || m_Robot.State != RobotState.Patrol) return false;
            m_LocksCharging = true;
            m_Robot.Brain.GoCharge(ChargeSpotServer(), now, sees: true);
            return true;
        }

        /// <summary>Server, the repairman: the nearest grille taken off its crawl way — walk over and screw it back on.</summary>
        bool SeekGrille()
        {
            if (!InRun) return false;
            s_Spots.Clear();
            s_Grilles.Clear();
            s_Grates.Clear();
            // (what the players opened is in the house's state: only those are looked at)
            foreach (int key in World.State.Opened.Of(OpenKind.Crawl))
                if (Interactable.Find(UseKind.VentGrille, OpenKeys.IndexOf(key)) is VentGrille g && g.Open)
                {
                    s_Grilles.Add(g);
                    s_Grates.Add(null);
                    s_Spots.Add(new Vector3(g.transform.position.x, m_Robot.Feet.y, g.transform.position.z));
                }
            // the duct grates in the ceiling players unscrewed: it goes up the wall under one and screws it shut again
            foreach (int key in World.State.Opened.Of(OpenKind.Vent))
                if (Interactable.Find(UseKind.VentGrate, OpenKeys.IndexOf(key)) is VentGrate g && g.Closed && g.Open)
                {
                    s_Grilles.Add(null);
                    s_Grates.Add(g);
                    s_Spots.Add(new Vector3(g.transform.position.x, m_Robot.Feet.y, g.transform.position.z));
                }
            int i = RoleRules.Nearest(m_Robot.transform.position, s_Spots, m_Robot.Traits.RoleRadius);
            if (i < 0) return false;
            var grille = s_Grilles[i];
            var grate = s_Grates[i];
            var target = grille != null ? grille.Point : grate.transform.position;
            StartRoleErrand(s_Spots[i], () =>
            {
                if (grille != null) Roles.ShutGrilleServer(grille.Index);
                else if (grate != null) Roles.ShutGrateServer(grate.Index);
            });
            m_RoleErrandLook = target; // (how high the work is: it climbs to a high one)
            return true;
        }

        /// <summary>Server, the driller: a shut door right in front of it is broken open for good.</summary>
        void BreakDoors()
        {
            if (!InRun) return;
            ReachSearch.Near(m_Robot.Feet, m_Robot.Traits.RoleRadius + 1.6f, s_DoorsNear);
            foreach (var d in s_DoorsNear)
            {
                if (d.Index < 0 || d.Vault || d.IsOpen && !d.HasLock) continue;
                var to = d.transform.position - m_Robot.Feet;
                if (Mathf.Abs(to.y) > 1.6f) continue;
                to.y = 0f;
                if (to.magnitude > m_Robot.Traits.RoleRadius || Vector3.Dot(to.normalized, m_Robot.transform.forward) < 0.3f) continue;
                if (Roles.BreakDoorServer(d)) m_Robot.Pulse(RobotController.PulseBreak);
            }
        }

        /// <summary>
        /// Server, the driller: after someone, with a wall between it and where they are and only a long way round — it
        /// drills straight through (a breach, <see cref="WallBreaks"/>), so many times a house (<see cref="RobotTraits.RoleLimit"/>).
        /// </summary>
        void BreakWall()
        {
            var layout = ActiveLevel.Layout;
            if (!InRun || layout == null || m_Robot.State != RobotState.Chase || m_Robot.Agent.pathPending) return;
            if (m_Robot.Traits.RoleLimit > 0 && m_RoleUses >= m_Robot.Traits.RoleLimit) return;
            var goal = m_Robot.Brain.LastKnown;
            if (!RoleRules.WorthBreaking(Vector3.Distance(m_Robot.Feet, goal), m_Robot.Agent.remainingDistance, m_Robot.Agent.pathStatus != NavMeshPathStatus.PathComplete)) return;
            if (!WallBreaks.Ahead(layout, m_Robot.Feet, goal, m_Robot.Traits.RoleRadius + 0.8f, out int wall, out float at)) return;
            if (WallBreaks.OpenAt(layout.Plan, wall, at) || !Walls.BreakWallServer(wall, at)) return;
            m_RoleUses++;
            m_Robot.Pulse(RobotController.PulseBreak);
        }

        /// <summary>
        /// Server, the maniac: it has one prey at a time (the first from a seeded place who is up); every period it learns
        /// roughly where they are and goes to look. A prey that went down (it carries its own away) — the next one.
        /// </summary>
        static readonly List<bool> s_Up = new();

        void Stalk(float now)
        {
            var prey = PlayerController.Find(PreyId);
            if (prey == null || prey.IsDown)
            {
                var all = PlayerController.All;
                if (all.Count == 0) { PreyId = Detector.Nobody; return; }
                var up = s_Up; // (every frame while nobody is up: no new list each time)
                up.Clear();
                foreach (var p in all) up.Add(!((IIntruder)p).IsDown);
                int next = RoleRules.NextPrey(up, m_Robot.Errands.LootRng.Next(all.Count));
                PreyId = next >= 0 ? all[next].ClientId : Detector.Nobody;
                m_RoleAt = now;
                return;
            }
            if (m_Robot.State == RobotState.Patrol && !m_Robot.Hauling && RoleRules.Due(now, m_RoleAt, m_Robot.Traits.RolePeriod))
            {
                m_RoleAt = now;
                // not the spot itself: somewhere near (it searches, the prey hears it coming)
                var near = prey.transform.position + new Vector3(m_Robot.Errands.LootRng.Range(-1f, 1f), 0f, m_Robot.Errands.LootRng.Range(-1f, 1f)) * m_Robot.Traits.RoleRadius;
                m_Robot.Brain.Investigate(near, false, now);
            }
        }

        /// <summary>Every peer: the pulses of the roles and the attacks. True if the effect was one of them.</summary>
        internal bool OnRolePulse(byte effect)
        {
            var bank = Audio.Sfx.Bank;
            switch (effect)
            {
                case RobotController.PulsePatch:
                {
                    if (m_Robot.Washer != null)
                    {
                        m_Robot.Washer.Pour(m_Robot.Traits.PourTime, m_Robot.Traits.RoleRadius, m_Robot.Traits.RoleDuration);
                        Audio.Sfx.At(bank?.GooSplat, m_Robot.Position, 0.8f);
                        return true;
                    }
                    if (m_Robot.PatchPrefab == null) return true;
                    double until = Session.ServerTime + m_Robot.Traits.RoleDuration;
                    var at = m_Robot.Feet;
                    Hazards.Add(m_Robot.PatchPrefab.Kind, at, m_Robot.Traits.RoleRadius, until);
                    Object.Instantiate(m_Robot.PatchPrefab, at, Quaternion.Euler(0f, m_Robot.NetId % 360, 0f)).Show(m_Robot.Traits.RoleRadius, until);
                    Audio.Sfx.At(bank?.GasHiss, m_Robot.Position, 0.8f);
                    return true;
                }
                case RobotController.PulseShriek:
                    if (m_Robot.RadioRipplePrefab != null)
                    {
                        var ring = Object.Instantiate(m_Robot.RadioRipplePrefab, m_Robot.transform.position, Quaternion.identity);
                        ring.EndRadius = m_Robot.Traits.RoleRadius;
                    }
                    Audio.Sfx.At(bank?.Shriek, m_Robot.Position);
                    return true;
                case RobotController.PulseNet:
                    Audio.Sfx.At(bank?.NetThrow, m_Robot.Position);
                    if (m_Robot.Drone != null && m_Robot.HasAnchor) m_Robot.Drone.Throw(m_Robot.Muzzle.position, m_Robot.Anchor);
                    return true;
                case RobotController.PulseGun:
                    Audio.Sfx.At(bank?.GunShot, m_Robot.Position);
                    m_Robot.Telegraph.ShowShot();
                    return true;
                case RobotController.PulseTalk:
                    Audio.Sfx.At(bank?.SalesPitch, m_Robot.Position, 1f, Audio.Sfx.Group.Robots, 0.9f + (m_Robot.NetId % 5) * 0.05f);
                    return true;
                case RobotController.PulseBreak:
                    Audio.Sfx.At(bank?.DoorBreak, m_Robot.Position);
                    return true;
                case RobotController.PulseWork:
                    Audio.Sfx.At(bank?.LockClack, m_Robot.Position, 0.8f);
                    return true;
            }
            return false;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Spots.Clear();
            s_Doors.Clear();
            s_DoorsNear.Clear();
            s_Up.Clear();
            s_Grilles.Clear();
            s_Grates.Clear();
        }
    }
}
