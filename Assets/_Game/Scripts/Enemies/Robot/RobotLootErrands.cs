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
    /// Workers move loot around the house (<see cref="RobotTraits.MovesLoot"/>), server side. Empty on patrol a worker —
    /// a little truck with an arm — drives up to loot lying nearby, on the floor or on a table, a counter, a shelf its arm
    /// reaches over (<see cref="SwingKind.Lift"/>), and the arm puts it into its bed. Loaded, it goes straight to the house's storage room
    /// (<see cref="LevelLayout.StorageRoom"/>) — through its locked door, which opens for robots — and leaves it on a rack
    /// or in the pile (<see cref="LevelLayout.StorageDrops"/>); in a house without one, or when it cannot get there (wheels
    /// and another floor) or the room is full, it sets it down at some patrol stop. Every peer plays the swing from a pulse (<see cref="RobotAnimator.HandleCargo"/>,
    /// <see cref="CargoMotion"/>). Anything else — a suspicion, a chase, a hack — cuts the errand short.
    /// </summary>
    public sealed class RobotLootErrands
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IItemSpawner Items => Run.Items;
        static IRunView View => Run.View;

        readonly RobotController m_Robot;

        internal RobotLootErrands(RobotController owner)
        {
            m_Robot = owner;
        }

        enum LootErrand : byte { None, Fetch, Haul, Swing }

        LootErrand m_Errand;

        SwingKind m_Swing;

        float m_ErrandStart, m_ErrandUntil, m_NextErrand, m_NextSeek;

        bool m_Touched;

        /// <summary>A player took the thing out of its bed and it has not found out yet: it still thinks it is loaded.</summary>
        internal bool WasRobbed;

        WorldItem m_Fetch;

        Vector3 m_ErrandSpot, m_ErrandFace;

        /// <summary>Hauling: where the loot goes (a storage drop); none: the floor in front.</summary>
        Vector3? m_DropAt;

        /// <summary>Fetching from a surface: its height over the floor (a lift); 0: the floor.</summary>
        float m_FetchSurface;

        /// <summary>The last haul found no drop it can reach: it leaves its load at a patrol stop instead.</summary>
        bool m_NoStorage;

        bool m_WasArrived;

        internal System.Random LootRng;

        static readonly List<WorldItem> s_Candidates = new();

        static readonly List<Vector3> s_CandidateSpots = new();

        static readonly List<int> s_Drops = new();

        /// <summary>Hauls give up after this long (a long way round, a blocked door), seconds.</summary>
        const float HaulTimeout = 60f;

        /// <summary>A storage drop is taken if loot lies this close to it, metres.</summary>
        const float DropTaken = 0.4f;

        /// <summary>A lift's pulse: this plus the surface's height in 2 cm steps (the height rides in the byte to every peer).</summary>
        internal const byte PulseLiftFrom = 64;

        const float LiftStep = 0.02f;

        static byte LiftPulse(float surface) => (byte)Mathf.Clamp(PulseLiftFrom + Mathf.RoundToInt(surface / LiftStep), PulseLiftFrom, 255);

        internal static float LiftSurface(byte pulse) => (pulse - PulseLiftFrom) * LiftStep;

        /// <summary>Server: runs the errand; true while it drives the body (the brain's patrol waits).</summary>
        internal bool UpdateLootErrandServer(float now, float dt)
        {
            bool patrol = m_Robot.State == RobotState.Patrol;
            bool arrived = m_Robot.Arrived, newStop = arrived && !m_WasArrived;
            m_WasArrived = arrived;
            switch (m_Errand)
            {
                case LootErrand.Swing:
                    return Swing(now, patrol);
                case LootErrand.Fetch:
                    return Approach(now, dt, patrol, BeginTakeServer);
                case LootErrand.Haul:
                    return Approach(now, dt, patrol, BeginLowerServer);
            }
            if (!patrol || now < m_NextErrand) return false;
            if (!LootErrands.BelievesLoaded(m_Robot.Cargo, WasRobbed))
            {
                if (now < m_NextSeek) return false;
                m_NextSeek = now + 0.5f;
                return Seek(now);
            }
            if (m_Robot.Cargo >= 0 && !LootErrands.CanTake(Detector.DecodeCargo(m_Robot.Cargo).shape)) return false; // a key it guards stays with it
            var layout = ActiveLevel.Layout;
            if (layout != null && layout.StorageRoom >= 0 && now >= m_NextSeek)
            {
                // loaded: straight to the storage room (no patrol in between); nowhere to put it there — try again a bit later
                if (Haul(now, layout)) { m_NoStorage = false; return true; }
                m_NoStorage = true;
                m_NextSeek = now + 4f;
            }
            if (layout != null && layout.StorageRoom >= 0 && !m_NoStorage) return false;
            // no storage room (or none it can get to): it leaves its load at some patrol stop
            if (newStop && LootRng.NextDouble() < m_Robot.Traits.PutDownChance && CanSetDown())
            {
                m_DropAt = null;
                BeginLowerServer(now);
                return true;
            }
            return false;
        }

        internal void EndLootErrand()
        {
            m_Errand = LootErrand.None;
            m_Fetch = null;
            m_DropAt = null;
            m_FetchSurface = 0f;
        }

        /// <summary>Driving to where the swing starts, then turning to face the spot; then <paramref name="begin"/>.</summary>
        bool Approach(float now, float dt, bool patrol, System.Action<float> begin)
        {
            bool gone = m_Errand == LootErrand.Fetch && (m_Fetch == null || !m_Fetch.isActiveAndEnabled || m_Fetch.Taking);
            if (!patrol || gone || now > m_ErrandUntil)
            {
                EndLootErrand();
                m_NextErrand = now + 2f; // gave up (or something else came up): look again a bit later
                return false;
            }
            var flat = m_ErrandSpot - m_Robot.transform.position;
            flat.y = 0f;
            // right up to the spot: the gripper comes down where the item lies (Arrived alone stops half a metre short)
            if (flat.magnitude > 0.12f && (m_Robot.Agent.pathPending || m_Robot.Agent.remainingDistance > 0.08f))
            {
                m_Robot.Move(m_Robot.Traits.PatrolSpeed); // the path was set when it chose the errand
                return true;
            }
            m_Robot.Agent.isStopped = true;
            m_Robot.Face(m_Robot.transform.position + m_ErrandFace, dt * 2f);
            if (Vector3.Angle(m_Robot.Forward, m_ErrandFace) >= 6f) return true;
            if (m_Errand == LootErrand.Haul && m_DropAt is Vector3 at && DropTakenAt(at))
            {
                // someone (another worker, a player) left something there first: another drop, soon
                EndLootErrand();
                m_NextSeek = now + 0.5f;
                return false;
            }
            begin(now);
            return true;
        }

        void StartErrand(LootErrand errand, Vector3 spot, Vector3 face, float until)
        {
            m_Errand = errand;
            m_ErrandSpot = spot;
            m_ErrandFace = face.sqrMagnitude > 1e-4f ? face.normalized : m_Robot.Forward;
            m_ErrandUntil = until;
            m_Robot.MoveTo(spot, m_Robot.Traits.PatrolSpeed);
        }

        /// <summary>The nearest loot on the floor it can drive straight up to (not in the storage room); starts fetching it.</summary>
        bool Seek(float now)
        {
            var layout = ActiveLevel.Layout;
            s_Candidates.Clear();
            s_CandidateSpots.Clear();
            foreach (var w in WorldItem.Around(m_Robot.transform.position, m_Robot.Traits.LootSeekRadius + CargoMotion.LiftMax))
            {
                if (w.Taking || !LootErrands.CanTake(w.Shape)) continue;
                var at = w.transform.position;
                if (InRun && View.CanTradeAt(at)) continue; // the team's stash at the hatches is not the house's loot
                if (layout != null && layout.StorageRoom >= 0 && layout.Plan.RoomAt(at + Vector3.up * 0.3f)?.Id == layout.StorageRoom) continue; // stored already
                s_Candidates.Add(w);
                s_CandidateSpots.Add(at);
            }
            var from = m_Robot.transform.position;
            for (int tries = 0; tries < 4 && s_Candidates.Count > 0; tries++)
            {
                int i = LootErrands.Nearest(from, s_CandidateSpots, m_Robot.Traits.LootSeekRadius);
                if (i < 0) break;
                var item = s_CandidateSpots[i];
                if (FetchFrom(from, item, out var stand, out var face, out float surface))
                {
                    m_Fetch = s_Candidates[i];
                    m_FetchSurface = surface;
                    StartErrand(LootErrand.Fetch, stand, face, now + 6f + 2f * m_Robot.Traits.LootSeekRadius / Mathf.Max(m_Robot.Traits.PatrolSpeed, 0.3f));
                    return true;
                }
                s_Candidates.RemoveAt(i);
                s_CandidateSpots.RemoveAt(i);
            }
            return false;
        }

        static readonly Vector3[] s_Sides =
        {
            new(0, 0, 1), new(0, 0, -1), new(1, 0, 0), new(-1, 0, 0),
            new(0.7071f, 0, 0.7071f), new(-0.7071f, 0, 0.7071f), new(0.7071f, 0, -0.7071f), new(-0.7071f, 0, -0.7071f),
        };

        /// <summary>
        /// Where it stops to take the item and which way it faces. From the floor: straight from where it is (it drives
        /// right up). Off a surface: from a side it can stand at within its arm's reach, the side towards the robot first,
        /// and it can drive there.
        /// </summary>
        bool FetchFrom(Vector3 from, Vector3 item, out Vector3 stand, out Vector3 face, out float surface)
        {
            stand = face = default;
            float height = item.y - from.y;
            surface = LootErrands.SurfaceOf(height);
            if (LootErrands.TakeKind(height) == SwingKind.Pickup)
            {
                surface = 0f;
                var spot = LootErrands.Approach(from, item);
                if (!NavMesh.SamplePosition(spot, out var hit, 0.3f, m_Robot.Agent.areaMask) || NavMesh.Raycast(from, hit.position, out _, m_Robot.Agent.areaMask)) return false;
                stand = hit.position;
                face = item - hit.position;
                face.y = 0f;
                return true;
            }
            float off = CargoMotion.StandOff(SwingKind.Lift);
            var toward = item - from;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.forward;
            var path = new NavMeshPath();
            // the side facing the robot first, then the rest by how well they face it
            System.Array.Sort(s_Sides, (a, b) => Vector3.Dot(b, toward).CompareTo(Vector3.Dot(a, toward)));
            foreach (var side in s_Sides)
            {
                var at = new Vector3(item.x, from.y, item.z) - side * off;
                if (!NavMesh.SamplePosition(at, out var hit, 0.25f, m_Robot.Agent.areaMask)) continue;
                if (!m_Robot.Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete || Length(path) > m_Robot.Traits.LootSeekRadius * 2f) continue;
                stand = hit.position;
                face = side;
                return true;
            }
            return false;
        }

        static float Length(NavMeshPath path)
        {
            float d = 0f;
            var c = path.corners;
            for (int i = 1; i < c.Length; i++) d += (c[i] - c[i - 1]).magnitude;
            return d;
        }

        /// <summary>From the floor, or off a surface (its height in the pulse).</summary>
        void BeginTakeServer(float now)
        {
            if (m_FetchSurface > 0f) BeginSwing(SwingKind.Lift, LiftPulse(m_FetchSurface), now, m_FetchSurface);
            else BeginSwing(SwingKind.Pickup, Detector.PulseLift, now);
        }

        /// <summary>The gripper closes on the item: the world item goes, the cargo shows in the gripper and rides to the bed.</summary>
        void TakeFetchedServer()
        {
            var item = m_Fetch;
            m_Fetch = null;
            if (item == null || !item.isActiveAndEnabled || item.Taking || m_Robot.Cargo >= 0) return; // a player was quicker
            m_Robot.SetCargo(Detector.EncodeCargo(item.Shape, item.Color));
            Session.Despawn(item.gameObject);
        }

        /// <summary>A free drop in the storage room it can reach (wheels: its floor only); drives there — the locked door opens for it.</summary>
        bool Haul(float now, LevelLayout layout)
        {
            s_Drops.Clear();
            for (int i = 0; i < layout.StorageDrops.Count; i++) s_Drops.Add(i);
            for (int i = s_Drops.Count - 1; i > 0; i--) { int j = LootRng.Next(i + 1); (s_Drops[i], s_Drops[j]) = (s_Drops[j], s_Drops[i]); }
            var room = layout.Plan.Rooms[layout.StorageRoom];
            var path = new NavMeshPath();
            foreach (int i in s_Drops)
            {
                var d = layout.StorageDrops[i];
                if (DropTakenAt(d.Spot)) continue;
                var kind = d.Shelf ? SwingKind.Shelve : SwingKind.PutDown;
                // a shelf is faced square on; a pile spot from the middle of the room
                var face = d.Facing;
                if (face.sqrMagnitude < 1e-4f) face = d.Spot - room.Center;
                face.y = 0f;
                if (face.sqrMagnitude < 0.01f) face = Vector3.forward;
                face.Normalize();
                var stand = d.Spot - face * CargoMotion.StandOff(kind);
                stand.y = LevelLayout.FloorY(room.Floor);
                if (!NavMesh.SamplePosition(stand, out var hit, 0.3f, m_Robot.Agent.areaMask)) continue;
                // a pile spot: open floor up to it (a shelf's board is reached over its front)
                if (!d.Shelf)
                {
                    var end = d.Spot;
                    end.y = hit.position.y;
                    if (NavMesh.Raycast(hit.position, end, out _, m_Robot.Agent.areaMask)) continue;
                }
                if (!m_Robot.Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                m_DropAt = d.Spot;
                m_Swing = kind;
                StartErrand(LootErrand.Haul, hit.position, face, now + HaulTimeout);
                return true;
            }
            return false; // the storage room is full or out of reach (the caller decides)
        }

        static bool DropTakenAt(Vector3 spot)
        {
            foreach (var w in WorldItem.Around(spot, DropTaken))
                if ((w.transform.position - spot).sqrMagnitude < DropTaken * DropTaken) return true;
            return false;
        }

        /// <summary>The floor in front of it is free: navmesh there, no wall between, nothing standing there, not at a hatch.</summary>
        bool CanSetDown()
        {
            var spot = m_Robot.transform.TransformPoint(CargoMotion.FloorSpot);
            if (!NavMesh.SamplePosition(spot, out var hit, 0.3f, NavMesh.AllAreas)) return false;
            if (NavMesh.Raycast(m_Robot.transform.position, hit.position, out _, NavMesh.AllAreas)) return false;
            if (Physics.CheckSphere(spot + Vector3.up * 0.25f, 0.18f, LevelMetrics.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            return !InRun || !View.CanTradeAt(spot);
        }

        void BeginLowerServer(float now)
        {
            if (LootErrands.NoticesTheft(m_Robot.Cargo, WasRobbed)) { NoticeTheftServer(now); return; }
            var kind = m_DropAt.HasValue ? m_Swing : SwingKind.PutDown;
            BeginSwing(kind, kind == SwingKind.Shelve ? Detector.PulseShelve : Detector.PulseLower, now);
        }

        /// <summary>The gripper lets the cargo go on the floor or the shelf: it becomes a world item there.</summary>
        void FinishLowerServer()
        {
            if (LootErrands.NoticesTheft(m_Robot.Cargo, WasRobbed)) { NoticeTheftServer(Time.time); return; } // (taken out of the gripper's way mid-swing)
            if (m_Robot.Cargo < 0 || !InRun) return;
            var (shape, color) = Detector.DecodeCargo(m_Robot.Cargo);
            m_Robot.SetCargo(-1);
            Vector3 at;
            if (m_DropAt is Vector3 drop) at = drop;
            else
            {
                at = m_Robot.transform.TransformPoint(CargoMotion.FloorSpot);
                if (NavMesh.SamplePosition(at, out var hit, 0.3f, NavMesh.AllAreas)) at.y = hit.position.y + CargoMotion.FloorHeight;
            }
            Items.SpawnItemServer(shape, color, at, m_Robot.transform.eulerAngles.y);
        }

        void BeginSwing(SwingKind kind, byte pulse, float now, float surface = 0f)
        {
            m_Robot.Agent.isStopped = true;
            m_Robot.Pulse(pulse);
            m_Swing = kind;
            m_Errand = LootErrand.Swing;
            m_Touched = false;
            m_ErrandStart = now;
            m_ErrandUntil = now + CargoMotion.TimeOf(kind, m_Robot.Traits.LootHandleTime);
            // loaded, it sets off for the storage room right away; the rest after leaving something
            bool taking = kind is SwingKind.Pickup or SwingKind.Lift;
            m_NextErrand = m_ErrandUntil + (taking ? 0f : m_Robot.Traits.LootErrandCooldown);
            if (taking) { m_NextSeek = m_ErrandUntil; m_NoStorage = false; }
        }

        bool Swing(float now, bool patrol)
        {
            // anything else (a suspicion, a chase) cuts the swing short; before the gripper closed nothing changes hands —
            // the arm on every peer just finishes its swing
            if (!patrol || now >= m_ErrandUntil) { EndLootErrand(); return false; }
            float t = (now - m_ErrandStart) / Mathf.Max(CargoMotion.TimeOf(m_Swing, m_Robot.Traits.LootHandleTime), 0.1f);
            if (!m_Touched && t >= CargoMotion.TouchAt)
            {
                m_Touched = true;
                if (m_Swing is SwingKind.Pickup or SwingKind.Lift) TakeFetchedServer();
                else FinishLowerServer();
            }
            m_Robot.Agent.isStopped = true;
            return true;
        }

        /// <summary>
        /// Server: its arm reached into the bed and found it empty. It starts (every peer: the arm pats the bed, the body
        /// jolts) and, a snitch, raises the alarm where it stands — far from where it was robbed.
        /// </summary>
        void NoticeTheftServer(float now)
        {
            WasRobbed = false;
            EndLootErrand();
            m_NextErrand = now + m_Robot.Traits.LootErrandCooldown;
            m_Robot.Agent.isStopped = true;
            m_Robot.Pulse(RobotController.PulseRobbed);
            m_Robot.RaiseAlarm(m_Robot.transform.position, m_Robot.Traits.AlarmRadius);
        }

        internal void PlayCargoMotion(SwingKind kind, float surface = -1f)
        {
            var anim = m_Robot.GetComponent<RobotAnimator>();
            if (anim != null) anim.HandleCargo(kind, CargoMotion.TimeOf(kind, m_Robot.Traits.LootHandleTime), surface);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Candidates.Clear();
            s_CandidateSpots.Clear();
            s_Drops.Clear();
        }
    }
}
