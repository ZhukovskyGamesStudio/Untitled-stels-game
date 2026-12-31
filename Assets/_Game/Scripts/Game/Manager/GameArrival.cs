using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The arrival at the next house, in one unbroken drive of the real car with the team in its seats
    /// (<see cref="DrivePath"/>). The car drives off down the tunnel it was chosen in (<see cref="DepartServer"/>): every
    /// peer moves it by the server's clock and keeps the endless tunnel round it, and at once starts generating the house
    /// the car goes to on a worker thread — every peer can tell which one (the route's lane the car took). The sewer stays
    /// where it is (deep under the house, <see cref="SewerLocation.Origin"/>) while the server puts the house up a piece a
    /// frame (<see cref="StartLevelSteps"/>) and then says when the car changes into the basement's approach
    /// (<see cref="DriveUntil"/>, at the same place of the tunnel's pattern: nothing changes on screen) and when it stops
    /// beside the alcove (<see cref="ArriveAt"/>). The other peers build the same house as soon as they hear of it; each
    /// takes its sewer away once its car is in the basement.
    /// </summary>
    public sealed class GameArrival
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;
        static SewerLocation TheSewer => SewerLocation.Active;
        static DriveTunnel TheApproach => DriveTunnel.Approach;

        readonly GameManager m_Game;

        internal GameArrival(GameManager owner)
        {
            m_Game = owner;
        }

        // the next house generated in the background during the drive (every peer predicts it the same way)
        LevelInfo m_PreparedFor;

        internal Task<LevelLayout> Prepared;

        /// <summary>Server: the house is being put up (over several frames).</summary>
        internal bool Arriving;

        /// <summary>A client: its house is being put up (over several frames), and which house.</summary>
        Coroutine m_LocalBuild;

        LevelInfo m_LocalFor;

        Coroutine m_ArriveRoutine;

        DriveTunnel m_Approach;

        /// <summary>The house the car drives to, as every peer can tell it: the next column, the lane the car took.</summary>
        LevelInfo PredictNext()
        {
            int index = m_Game.Level.Index + 1;
            int lane = Mathf.Clamp(m_Game.ChosenLane, 0, m_Game.Route.LanesAt(index) - 1);
            return new LevelInfo
            {
                Seed = m_Game.Route.Node(index, lane).Seed, Index = index, Players = GameManager.TeamSize, Lane = lane, RunSeed = m_Game.Level.RunSeed, Terms = m_Game.Level.Terms,
            };
        }

        /// <summary>A house's security as the run's terms make it (every peer the same: they come with the house).</summary>
        internal static SecuritySettings SecurityOf(LevelConfig level, LevelInfo info) =>
            level.Security.For(info.Terms, Tuning.Run.Rules.ShareOf(info.Terms.Difficulty));

        /// <summary>Every peer, on the drive: the next house's layout starts generating on a worker thread (it is pure).</summary>
        internal void PrepareNextHouse()
        {
            // as soon as the way is chosen (the car standing in its tunnel), not only on the drive: the team may still go
            // back up for more, the house it will drive to is known already
            if (m_Game.Route == null || m_Game.ChosenLane < 0 || m_Game.Phase is not (RunPhase.Sewer or RunPhase.Playing)) return;
            var info = PredictNext();
            if (info.Seed == 0) return;
            if (Prepared != null)
            {
                if (m_PreparedFor.Equals(info) || m_Game.DriveUntil > 0) return;
                Prepared = null; // another way chosen meanwhile (or the team changed): that one finishes unused
            }
            m_PreparedFor = info;
            Prepared = Generate(info);
        }

        /// <summary>This house's layout, generated on a worker thread: the one prepared for it, or started now (null in it: it failed there).</summary>
        internal Task<LevelLayout> TaskFor(LevelInfo info)
        {
            var task = Prepared != null && m_PreparedFor.Equals(info) ? Prepared : Generate(info);
            Prepared = null;
            return task;
        }

        static Task<LevelLayout> Generate(LevelInfo info)
        {
            var level = Tuning.LevelOf(HouseKinds.Of(info.Seed, info.Index));
            var (building, security, features) = (level.Building, SecurityOf(level, info), level.Features);
            return Task.Run(() =>
            {
                try
                {
                    var made = LevelGenerator.Generate(info.Seed, info.Index, building, security, Mathf.Max(1, info.Players), features, info.Conspiracy);
                    _ = made.OpenAir; // (measured here, not in the frame the house is first seen)
                    return made;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[Game] House {info.Seed} did not generate in the background ({e.Message}): it is generated when it is built");
                    return null;
                }
            });
        }

        /// <summary>Server, on the drive: the next house is generated — put it up now.</summary>
        internal void UpdateDriveServer()
        {
            if (Arriving || Session.ServerTime < m_Game.DepartAt + Arrival.BuildAfter) return;
            if (Prepared != null && !Prepared.IsCompleted && Session.ServerTime < m_Game.DepartAt + Arrival.GiveUpWaiting) return;
            Arriving = true;
            m_ArriveRoutine = m_Game.StartCoroutine(ArriveRoutine());
        }

        /// <summary>Server: a house starts some other way (the cheat, a new run) — the arrival being built is dropped.</summary>
        internal void CancelArrival()
        {
            m_Game.Moves.CancelServer();
            AwaitingPeers = false;
            ArrivalLayout = null;
            if (m_ArriveRoutine != null) m_Game.StopCoroutine(m_ArriveRoutine);
            m_ArriveRoutine = null;
            Arriving = false;
            Prepared = null;
            m_Game.ArriveAt = 0;
            m_Game.DriveBranch = -1;
            m_Game.CampSite.CampHousePending = false;
        }

        IEnumerator ArriveRoutine()
        {
            int next = m_Game.Level.Index + 1, lane = m_Game.ChosenLane;
            // (a house that fails while it goes up: once more, then another of its kind — else the car would drive on for ever)
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int seed = 0;
                if (attempt == 2)
                {
                    int broken = m_Game.Route.Node(next, Mathf.Clamp(lane, 0, m_Game.Route.LanesAt(next) - 1)).Seed;
                    seed = HouseKinds.SeedOf(HouseKinds.Of(broken, next), next, broken);
                }
                bool failed = false;
                var steps = Timed(m_Game.Starts.StartLevelSteps(next, lane, seed, true, true), "the next house (server)");
                while (Step(steps, () => failed = true)) yield return null;
                if (!failed)
                {
                    Arriving = false;
                    m_ArriveRoutine = null;
                    yield break;
                }
                m_Game.BuiltSeed = 0; // (half a house stands: built anew)
                yield return null;
            }
            Debug.LogError($"[Game] House {next} could not be built: the drive does not end, the run goes on from its save");
        }

        /// <summary>Server: the car drives off down the tunnel it stands in, from where it stands.</summary>
        internal void DepartCarServer(Car car)
        {
            var sewer = TheSewer;
            int branch = sewer != null && car != null ? sewer.BranchAt(car.transform.position) : -1;
            var frame = sewer != null ? sewer.BranchFrame(branch) : null;
            m_Game.DepartAt = Session.ServerTime;
            m_Game.DriveBranch = frame != null ? branch : -1;
            if (frame == null) return;
            var local = frame.InverseTransformPoint(car.transform.position);
            var forward = frame.InverseTransformDirection(car.transform.forward);
            float heading = Mathf.Atan2(forward.z, forward.x);
            m_Game.DriveFrom = new Vector4(local.x, heading, local.z, Mathf.Max(0f, car.Speed));
        }

        /// <summary>
        /// Server, the house stands: when the car changes into the basement's approach and when it stops (the same place of
        /// the pattern in both tunnels, late enough for every peer to have built the house).
        /// </summary>
        /// <summary>Server: the house stands on the server; the car arrives once every peer has built it too (<see cref="Arrival.PeersReady"/>).</summary>
        internal bool AwaitingPeers;

        internal LevelLayout ArrivalLayout;

        internal double ArrivalBuiltAt;

        /// <summary>Server, every frame of a drive whose house stands here: the car's arrival set once every peer has built it.</summary>
        internal void UpdateArrivalServer()
        {
            if (!AwaitingPeers) return;
            if (m_Game.Phase != RunPhase.Playing) { AwaitingPeers = false; ArrivalLayout = null; return; } // (the run ended meanwhile)
            double waited = Session.ServerTime - ArrivalBuiltAt;
            s_Built.Clear();
            foreach (var p in PlayerController.All) if (p != null) s_Built.Add(p.BuiltSeed);
            if (!Arrival.PeersReady(m_Game.Level.Seed, s_Built, waited)) return;
            AwaitingPeers = false;
            if (waited >= Arrival.MostPeerWait) Debug.LogWarning($"[Game] a peer has not built house {m_Game.Level.Seed} after {waited:0} s: the car arrives all the same");
            else if (waited > 1.0) Debug.Log($"[Game] every peer built the house {waited:0.0} s after the server");
            ArriveCarServer(ArrivalLayout);
            ArrivalLayout = null;
        }

        static readonly System.Collections.Generic.List<int> s_Built = new();

        void ArriveCarServer(LevelLayout layout)
        {
            if (m_Game.DriveBranch < 0 || TheCar == null)
            {
                // nothing drove (the car was missing): it stands in the basement
                SpawnBasementCarServer(layout);
                m_Game.DriveUntil = 0;
                m_Game.CampSite.NoteArrivalForCampServer();
                m_Game.Saves.SaveServer();
                return;
            }
            double swap = Arrival.SwapAt(m_Game.DepartAt, Session.ServerTime, m_Game.Run.Settings.DriveTime);
            m_Game.ArriveAt = DrivePath.ArriveAtFor(m_Game.DepartAt, From3, m_Game.DriveFrom.w, swap + DrivePath.SwapLead);
            m_Game.DriveUntil = m_Game.ArriveAt - DrivePath.SwapLead;
        }

        internal Vector3 From3 => new(m_Game.DriveFrom.x, m_Game.DriveFrom.y, m_Game.DriveFrom.z);

        /// <summary>Server: the team's car standing beside the alcove in the basement (a house started without a drive).</summary>
        internal Car SpawnBasementCarServer(LevelLayout layout)
        {
            m_Game.Sewer.DespawnCarServer();
            var prefab = m_Game.TeamCarPrefab;
            if (prefab == null || layout == null) return null;
            var pose = Basement.CarPose(layout.Cellar);
            m_Game.Sewer.TeamCar = Session.Spawn(prefab, pose.position, pose.rotation);
            return m_Game.Sewer.TeamCar != null ? m_Game.Sewer.TeamCar.GetComponent<Car>() : null;
        }

        /// <summary>
        /// Every peer: the car on its drive — where it is now and how fast it goes, and whether it is in the basement's
        /// approach yet (else in the sewer's tunnel). False when it is not driving (a driver has it, or it stands).
        /// </summary>
        public bool Driving(out Pose pose, out float speed, out bool basement)
        {
            pose = default;
            speed = 0f;
            basement = false;
            if (m_Game.DriveUntil <= 0 || m_Game.DriveBranch < 0 || m_Game.DepartAt <= 0) return false;
            double now = Session.ServerTime;
            var l = ActiveLevel.Layout;
            if (m_Game.ArriveAt > 0 && now >= m_Game.DriveUntil && l != null && ActiveLevel.Ready && l.Seed == m_Game.Level.Seed)
            {
                var at = DrivePath.InBasement((float)(m_Game.ArriveAt - now), out speed);
                pose = new Pose(l.Cellar.ToWorld(at.position), l.Cellar.Rotation * at.rotation);
                basement = true;
                return true;
            }
            var frame = m_Game.SewerSite != null ? m_Game.SewerSite.BranchFrame(m_Game.DriveBranch) : null;
            if (frame == null) return false;
            var p = DrivePath.InBranch(From3, m_Game.DriveFrom.w, (float)(now - m_Game.DepartAt), out speed);
            pose = new Pose(frame.TransformPoint(p.position), frame.rotation * p.rotation);
            return true;
        }

        /// <summary>
        /// Every peer, on the drive: the endless tunnel round the car (in the sewer after the branch's reducer; in the
        /// basement its approach, put round where the car will come before it does), and the sewer taken away once the
        /// car is in the basement.
        /// </summary>
        internal void UpdateDrive()
        {
            UpdateProgress();
            if (m_Game.DriveUntil <= 0 || m_Game.DriveBranch < 0)
            {
                if (m_Approach != null) m_Approach.Clear();
                m_Approach = null;
                return;
            }
            m_Game.SewerScene.ShiftSewerForDrive();
            if (!Driving(out var pose, out _, out bool basement)) return;
            var l = ActiveLevel.Layout;
            if (m_Approach == null && l != null && ActiveLevel.Ready && ActiveLevel.Root != null)
            {
                // (the house's basement approach registers itself: no search of the house every frame till it is there)
                var approach = TheApproach;
                if (approach != null && approach.transform.IsChildOf(ActiveLevel.Root.transform)) m_Approach = approach;
            }
            if (basement)
            {
                m_Approach?.Follow(l.Cellar.ToLocal(pose.position).x);
                if (m_Game.SewerSite != null && Session.ServerTime > m_Game.DriveUntil + 1.0) m_Game.SewerScene.LeaveSewerLocal(); // out of sight behind the car
                return;
            }
            var frame = m_Game.SewerSite.BranchFrame(m_Game.DriveBranch);
            m_Game.SewerSite.FollowDrive(m_Game.DriveBranch, frame.InverseTransformPoint(pose.position).x);
            if (m_Approach != null && m_Game.ArriveAt > 0 && l != null && l.Seed == m_Game.Level.Seed)
                m_Approach.Follow(DrivePath.InBasement((float)(m_Game.ArriveAt - Session.ServerTime), out _).position.x);
        }

        /// <summary>How far the drive is, 0..1 (<see cref="DriveProgress"/>): the car's place on the map of its screens; 0 when it does not drive.</summary>
        internal float Progress { get; private set; }

        DriveStage m_Stage;
        float m_StageSince = -1f;       // -1: not on a drive
        float m_ArriveFrom;             // the share shown when the stop became known, and when that was (server time)
        double m_ArriveKnownAt;

        /// <summary>Every peer, every frame: what is done here for the next house, as a share of the drive.</summary>
        void UpdateProgress()
        {
            if (m_Game.DriveUntil <= 0)
            {
                Progress = 0f;
                m_StageSince = -1f;
                return;
            }
            float now = Time.realtimeSinceStartup;
            var stage = StageNow();
            if (m_StageSince < 0f || stage != m_Stage)
            {
                m_Stage = stage;
                m_StageSince = now;
                (m_ArriveFrom, m_ArriveKnownAt) = (Progress, Session.ServerTime);
            }
            Progress = stage == DriveStage.Arriving
                ? Mathf.Max(Progress, DriveProgress.Arriving(m_ArriveFrom, m_ArriveKnownAt, Session.ServerTime, m_Game.ArriveAt))
                : LoadingSteps.Glide(Progress, DriveProgress.Reached(stage, DoneOf(stage), now - m_StageSince, m_Game.IsServerSide), Time.unscaledDeltaTime, ProgressRate);
        }

        /// <summary>How fast the car on the map closes in on the share reached, a second: slowly, it drives and does not jump.</summary>
        const float ProgressRate = 1.5f;

        DriveStage StageNow()
        {
            if (Arriving || m_Building) return DriveStage.Building;
            // (until the server has the house, the run's level is still the one the car left)
            int seed = m_Game.Level.Seed;
            if (m_Game.ChosenLane >= 0 || seed == 0 || ActiveLevel.Layout == null || ActiveLevel.Layout.Seed != seed || !ActiveLevel.Ready) return DriveStage.Waiting;
            if (m_Game.ArriveAt > 0) return DriveStage.Arriving;
            if (!RoomGIField.LightReady(seed)) return DriveStage.Light;
            return RoomProbeField.PicturesReady(seed) ? DriveStage.Peers : DriveStage.Pictures;
        }

        static float DoneOf(DriveStage stage) => stage switch
        {
            DriveStage.Building => LoadingSteps.Reached(HouseStep.Despawn, HouseStep.Content, FrameBudget.Step, FrameBudget.Seconds),
            DriveStage.Pictures => RoomProbeField.PicturesShare,
            _ => -1f,
        };

        /// <summary>A client: its house is going up with no drive around it — behind the loading screen (<see cref="GameMoves"/>).</summary>
        internal bool BuildsAside => m_Building && m_Aside;

        bool m_Building, m_Aside;

        /// <summary>A client: the house being put up is dropped (another one came, or the sewer).</summary>
        internal void DropLocalBuild()
        {
            if (!m_Building) return;
            if (m_LocalBuild != null) m_Game.StopCoroutine(m_LocalBuild);
            m_LocalBuild = null;
            m_Building = false;
            m_Game.BuiltSeed = 0;
        }

        /// <summary>A client: the house it heard of is put up a piece a frame — during the drive, else behind the loading screen.</summary>
        internal void BuildLocal()
        {
            if (m_Building && m_LocalFor.Equals(m_Game.Level)) return;
            DropLocalBuild(); // another house came meanwhile (the cheat)
            if (!Application.isPlaying)
            {
                var all = m_Game.BuildLocalSteps(m_Game.Level, false);
                while (all.MoveNext()) { }
                return;
            }
            m_LocalFor = m_Game.Level;
            m_Building = true;
            m_Aside = m_Game.DriveUntil <= 0;
            m_LocalBuild = m_Game.StartCoroutine(BuildSpread(m_Game.Level));
        }

        IEnumerator BuildSpread(LevelInfo info)
        {
            var steps = Timed(m_Game.BuildLocalSteps(info, true), "the next house");
            while (Step(steps, () => m_Game.BuiltSeed = 0)) yield return null; // (failed: the next word of the server's tries again)
            m_LocalBuild = null;
            m_Building = false;
        }

        /// <summary>One step of a job (<paramref name="budget"/>: a frame's share of its steps, for a job that is not <see cref="Timed"/>); one that throws is over (told in the log) — it must not leave the loading screen up for good.</summary>
        internal static bool Step(IEnumerator steps, System.Action failed = null, bool budget = false)
        {
            try { return budget ? FrameBudget.Run(steps) : steps.MoveNext(); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                failed?.Invoke();
                return false;
            }
        }

        /// <summary>A frame's share of a house built on the drive that took longer than this is logged (development builds): the drive stalled there.</summary>
        const double SlowStepMs = 30.0;

        /// <summary>
        /// A piece-by-piece job, a frame's share of it a step (<see cref="FrameBudget.Run"/>), timed: a development build
        /// writes the slow shares to the log with what was being done, and at the end how even the shares and the frames
        /// round them were, so a stall on the drive can be found in a playtest's log.
        /// </summary>
        internal static IEnumerator Timed(IEnumerator steps, string what)
        {
            var watch = new System.Diagnostics.Stopwatch();
            FrameLog work = new(), frames = new();
            double total = 0;
            while (true)
            {
                watch.Restart();
                bool more = FrameBudget.Run(steps);
                double ms = watch.Elapsed.TotalMilliseconds;
                total += ms;
                if (ms > (FrameBudget.Covered ? 2.0 * SlowStepMs : SlowStepMs) && Debug.isDebugBuild) Debug.Log($"[Perf] {what}: frame {work.Count} of it took {ms:0} ms ({LoadingSteps.Text(FrameBudget.Step)})");
                work.Add((float)ms);
                if (!more) break;
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
            }
            if (Debug.isDebugBuild) Debug.Log($"[Perf] {what}: {total:0} ms of work ({work}); the game's frames meanwhile: {frames}");
        }
    }
}
