using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System.Collections;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// Where a run and a house begin on the server (the boundaries of <see cref="Scope.Run"/> and the server's side of
    /// <see cref="Scope.House"/>): what is reset there — the state the server sends to clients, which is not a
    /// <see cref="Scoped{T}"/> — what is despawned and spawned, and the order of it. A run: the camp, a fresh seed, empty
    /// stash and bed. A house: built, stocked, the team in its basement. The cheat's house of a chosen kind and the
    /// restart after a failed run start here too.
    /// </summary>
    public sealed class GameStarts
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;

        readonly GameManager m_Game;

        internal GameStarts(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Server: the cheat's houses so far (each its own seed).</summary>
        int m_CheatHouses;

        /// <summary>A house at once, in one frame (<paramref name="builtFor"/>: a saved house, for the team size it was built for; 0 — for the team here).</summary>
        internal void StartLevel(int index, int lane, int houseSeed = 0, int builtFor = 0)
        {
            var all = StartLevelSteps(index, lane, houseSeed, false, false, builtFor);
            while (all.MoveNext()) { }
        }

        /// <summary>
        /// Server: a house starts — built (a piece per step when <paramref name="spread"/>: the drive scene is on, or the
        /// loading screen), its
        /// content spawned, the team's car in its basement. Arriving, the team rides in in the seats it left in
        /// (<see cref="ArriveCarServer"/>); else everyone stands up in the basement and the car stands at the gate. The house's
        /// info and the phase go out together in the last step (a client builds it when it hears of it).
        /// </summary>
        internal IEnumerator StartLevelSteps(int index, int lane, int houseSeed, bool arriving, bool spread, int builtFor = 0)
        {
            m_Game.m_HouseEntered = false;
            m_Game.HouseClockAt = 0;
            m_Game.Danger.BeginHouseDangerServer();
            m_Game.Captives.BeginHouseCaptivesServer();
            m_Game.Roles.BeginHouseRolesServer();
            Hazards.Clear();
            FrameBudget.Begin(HouseStep.Despawn);
            m_Game.Stats.BeginHouseStatsServer();
            foreach (var obj in m_Game.Spawned.ToArray())
            {
                Session.Despawn(obj);
                if (spread && FrameBudget.Over) yield return null;
            }
            m_Game.Spawned.Clear();
            foreach (var item in WorldItem.All.ToArray())
            {
                Session.Despawn(item.gameObject);
                if (spread && FrameBudget.Over) yield return null;
            }
            m_Game.m_RunSeed = RunMap.SeedFor(m_Game.m_RunSeed, DevFlags.TakeSeed(), () => new System.Random().Next(1, int.MaxValue));
            m_Game.EnsureRoute(m_Game.m_RunSeed, Session.Terms);
            lane = Mathf.Clamp(lane, 0, m_Game.Route.LanesAt(index) - 1);
            int seed = houseSeed != 0 ? houseSeed : m_Game.Route.Node(index, lane).Seed;
            // The house is sized for the team that is here now (friends who join later raise only the quota).
            int players = builtFor > 0 ? builtFor : GameManager.TeamSize;
            var info = new LevelInfo { Seed = seed, Index = index, Players = players, Lane = lane, RunSeed = m_Game.m_RunSeed, Terms = Session.Terms };
            m_Game.m_Run.Difficulty = info.Terms.Difficulty;
            if (!arriving) m_Game.Arrivals.Prepared = null; // (a house started some other way: nothing generated for it)
            var build = m_Game.BuildLocalSteps(info, spread);
            while (build.MoveNext()) if (spread) yield return null;
            var layout = ActiveLevel.Layout;

            // The level root prefab carries a configured NavMeshSurface (children, physics colliders, no ceiling layer).
            // Spread over frames, it is baked on worker threads (the whole house in one frame was the drive's longest stall).
            var surface = ActiveLevel.Root.GetComponent<NavMeshSurface>();
            if (spread)
            {
                FrameBudget.Begin(HouseStep.NavSources);
                AsyncOperation bake = null;
                foreach (var _ in NavBake.Steps(surface, op => bake = op)) yield return null;
                FrameBudget.Begin(HouseStep.NavBake);
                while (bake != null && !bake.isDone) { FrameBudget.EndFrame(); yield return null; }
                yield return null;
            }
            else surface.BuildNavMesh();

            foreach (var obj in m_Game.Spawned) Session.Despawn(obj);
            m_Game.Spawned.Clear();
            foreach (var item in WorldItem.All.ToArray()) Session.Despawn(item.gameObject);
            m_Game.OpenedKeys.Clear();
            m_Game.Hacks.Hacked.Clear();
            m_Game.CodeSafes.ClearSafeEntries();
            // a new house: the lift stands open on the street's floor (it never goes down into the apartment block's basement)
            for (int i = 0; i < LiftRules.Most; i++) m_Game.SetLift(i, LiftState.ParkedAt(ActiveLevel.Layout != null ? ActiveLevel.Layout.Ground : 0));
            m_Game.LeaveAt = 0;
            m_Game.GoAt = 0;
            m_Game.ChosenLane = -1;
            m_Game.Votes.Clear();
            m_Game.Level = info;
            var counted = new int[1];
            FrameBudget.Begin(HouseStep.Content);
            foreach (var _ in m_Game.Stocking.SpawnContentSteps(layout, seed, counted)) if (spread) yield return null; // (a piece of a frame at a time)
            int totalValue = counted[0];
            m_Game.m_Run.BeginLevel(index, players);
            GameManager.LevelStartTime = Time.time;
            m_Game.m_Reinforcements = 0;
            // Linus rides in the car's trunk: arriving, he is there once the car stops; the first house's car is parked already
            m_Game.UpgradeBench.MuleInKennel = arriving;
            foreach (var p in PlayerController.All) p.Vitals.ResetForLevelServer(); // (the team arrives down in the basement)
            // arriving: the car drives on until every peer has built the house too (UpdateArrivalServer)
            if (arriving) { m_Game.Arrivals.AwaitingPeers = true; m_Game.Arrivals.ArrivalLayout = layout; m_Game.Arrivals.ArrivalBuiltAt = Session.ServerTime; }
            else m_Game.Arrivals.SpawnBasementCarServer(layout);
            if (!m_Game.UpgradeBench.MuleInKennel) m_Game.Sewer.SpawnStorageBotServer(layout);
            m_Game.SewerScene.SyncLocation();
            Debug.Log($"[Game] Level {index} (lane {lane}) started (run seed {m_Game.m_RunSeed}, house seed {seed}): items worth {totalValue}, quota {m_Game.Quota}, robots {layout.RobotSpawns.Count}, cameras {layout.CameraSpots.Count}, lasers {layout.LaserSpots.Count}");
        }

        /// <summary>
        /// Server: a new run — fresh seed, empty stash and backpacks, the team in the sewer before the first fork.
        /// </summary>
        internal void StartRunServer()
        {
            Scopes.Begin(Scope.Run); // (and a new house: the old one is left behind)
            m_Game.Saves.BeginRunServer();
            foreach (var obj in m_Game.Spawned) Session.Despawn(obj);
            m_Game.Spawned.Clear();
            foreach (var item in WorldItem.All.ToArray()) Session.Despawn(item.gameObject);
            int forcedSeed = DevFlags.TakeSeed();
            m_Game.m_RunSeed = forcedSeed != 0 ? forcedSeed : new System.Random().Next(1, int.MaxValue);
            m_Game.EnsureRoute(m_Game.m_RunSeed, Session.Terms);
            m_Game.m_Run.Difficulty = Session.Terms.Difficulty;
            m_Game.m_Run.BeginRun();
            m_Game.OpenedKeys.Clear();
            m_Game.Hacks.Hacked.Clear();
            m_Game.CodeSafes.ClearSafeEntries();
            m_Game.Reconnects.ForgetLeavers();
            m_Game.LeaveAt = 0;
            m_Game.GoAt = 0;
            m_Game.ChosenLane = -1;
            m_Game.Votes.Clear();
            m_Game.Level = new LevelInfo { Seed = 0, Index = RunMap.StartDepth, Players = GameManager.TeamSize, Lane = 0, RunSeed = m_Game.m_RunSeed, Terms = Session.Terms };
            m_Game.Cargo.Clear();
            m_Game.Stash.Clear();
            m_Game.Crafting.ClearCraftingServer();
            m_Game.UpgradeBench.ClearUpgradesServer();
            m_Game.PartHouse = -1; // a part carried when the run ended is gone: it lies in a house again later
            m_Game.Arrivals.CancelArrival();
            m_Game.DriveUntil = 0;
            m_Game.OpenedKeys.Add(OpenKeys.Gate); // the start of the run: no gate to open
            foreach (var p in PlayerController.All)
            {
                // left lying in the house: back with the team, but whatever they carried stayed there
                if (p.Downed) p.GetComponent<PlayerInventory>()?.ClearServer();
                p.Callouts.LeaveHatchServer();
                p.Vitals.ResetForRunServer();
            }
            m_Game.SewerScene.SyncLocation();
            m_Game.Sewer.SpawnCarServer();
            m_Game.Choosing.PlaceTeamInCampServer();
            Debug.Log($"[Game] Run started in the sewer (run seed {m_Game.m_RunSeed}): {m_Game.RouteOptions.Count} ways");
        }

        /// <summary>
        /// Server, the autopilot: a house of <paramref name="kind"/> starts now, in this frame (the F4 panel: <see cref="GameMoves.SwitchHouseServer"/>), whatever is going on — in a house, in the
        /// sewer, on the drive, after the run failed: the drive and the countdowns stop, the car's seats and the hatches empty,
        /// everyone stands up and comes up in the new house's entry hatch (its number stays: the same depth of the run).
        /// </summary>
        public void StartHouseServer(HouseKind kind)
        {
            LeaveForCheat();
            int index = Mathf.Max(0, m_Game.Level.Index);
            int seed = CheatSeed(kind, index);
            if (seed == 0) return;
            StartLevel(index, Mathf.Max(0, m_Game.Level.Lane), seed);
            m_Game.Banner(Loc.Pack("banner.house", index + 1));
        }

        /// <summary>The same house a piece a step, behind the loading screen (<see cref="GameMoves.SwitchHouseServer"/> has let everything go).</summary>
        internal IEnumerator CheatHouseSteps(HouseKind kind)
        {
            int index = Mathf.Max(0, m_Game.Level.Index);
            int seed = CheatSeed(kind, index);
            if (seed == 0) yield break;
            var steps = StartLevelSteps(index, Mathf.Max(0, m_Game.Level.Lane), seed, false, true);
            while (steps.MoveNext()) yield return null;
        }

        int CheatSeed(HouseKind kind, int index) => HouseKinds.SeedOf(kind, index, LevelRandom.Mix(m_Game.m_RunSeed, m_Game.Level.Seed, ++m_CheatHouses));

        /// <summary>
        /// The autopilot's way into the conspiracy theorist's house (scenario "basement"): a house of <paramref name="kind"/>
        /// at the first depth the route map gives him (<see cref="RunMap.ConspiracyFrom"/>, or this house's), on his lane.
        /// </summary>
        public void StartConspiracyHouseServer(HouseKind kind)
        {
            var map = new RunMap(m_Game.m_RunSeed);
            int index = Mathf.Max(RunMap.ConspiracyFrom, m_Game.Level.Index), lane = map.ConspiracyLane(index);
            int seed = HouseKinds.SeedOf(kind, index, LevelRandom.Mix(m_Game.m_RunSeed, m_Game.Level.Seed, ++m_CheatHouses));
            if (seed == 0 || lane < 0) return;
            LeaveForCheat();
            StartLevel(index, lane, seed);
        }

        /// <summary>A cheat's new house: the drive, the car's seats and the hatches let go.</summary>
        internal void LeaveForCheat()
        {
            m_Game.Arrivals.CancelArrival();
            m_Game.DriveUntil = 0;
            m_Game.GoAt = 0;
            m_Game.LeaveAt = 0;
            TheCar?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
        }

        public void RestartRunServer()
        {
            if (!m_Game.m_Run.Restart()) return;
            foreach (var p in PlayerController.All) p.GetComponent<PlayerInventory>().ClearServer();
            m_Game.Stash.Clear();
            StartRunServer();
        }
    }
}
