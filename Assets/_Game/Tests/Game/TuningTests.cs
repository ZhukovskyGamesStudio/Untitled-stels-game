using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The tuning assets exist and are wired, and every rule actually follows its settings.</summary>
    public class TuningTests
    {
        [Test]
        public void GameConfigIsFoundAtRuntimeAndComplete()
        {
            var root = GameConfig.Load();
            Assert.IsNotNull(root, "Data/Config/GameConfig.asset");
            Assert.IsNotNull(root.Player);
            Assert.IsNotNull(root.Run);
            Assert.IsNotNull(root.Level);
            Assert.IsNotNull(root.Items);
            Assert.AreSame(root.Player, Tuning.Player);
            Assert.Greater(root.Items.Colors.Length, 1);
        }

        [Test]
        public void EveryRobotAndDeviceHasItsConfigNextToThePrefab()
        {
            int count = 0;
            // another look of a kind (the nurse's second) is the same robot: its config is its kind's, counted once
            var looks = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Network/Session.prefab").GetComponent<GameManager>().RobotLooks;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (looks.Contains(go)) continue;
                ScriptableObject profile = BehaviourOf(go);
                if (go.GetComponent<LaserGate>() != null) profile = go.GetComponent<LaserGate>().Profile;
                if (go.GetComponent<Detector>() == null && go.GetComponent<LaserGate>() == null) continue;
                count++;
                Assert.IsNotNull(profile, $"{path} has a config");
                var configPath = AssetDatabase.GetAssetPath(profile);
                Assert.AreEqual(System.IO.Path.GetDirectoryName(path), System.IO.Path.GetDirectoryName(configPath), $"{path}: config lies next to the prefab");
                Assert.AreEqual(System.IO.Path.GetFileNameWithoutExtension(path) + "Config", System.IO.Path.GetFileNameWithoutExtension(configPath));
            }
            Assert.AreEqual(RobotRoster.Kinds.Length + 1, count, "every kind and the laser gate");
        }

        /// <summary>A robot's or device's config: one made of parts names it in its definition (its shell holds none).</summary>
        static ScriptableObject BehaviourOf(GameObject go)
        {
            if (MadeOfParts.Is(go)) return MadeOfParts.BehaviourOf(go);
            var detector = go.GetComponent<Detector>();
            return detector != null ? detector.ProfileBase : null;
        }

        [Test]
        public void PrefabsHoldNoTuningNumbers()
        {
            // Robots and devices keep only references on the prefab; numbers belong to their config.
            foreach (var type in new[] { typeof(SentryTurret), typeof(SpiderBot), typeof(CeilingVacuum), typeof(LidarScanner),
                         typeof(MotionSensor), typeof(PressurePlate), typeof(SecurityCamera), typeof(LaserGate), typeof(RobotController), typeof(RobotAnimator) })
            {
                var numbers = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Where(f => f.IsPublic || f.IsDefined(typeof(SerializeField), false)) // what the prefab saves
                    .Where(f => f.FieldType == typeof(float) || f.FieldType == typeof(int)).Select(f => f.Name).ToArray();
                CollectionAssert.IsEmpty(numbers, $"{type.Name} has tuning fields on the prefab: {string.Join(", ", numbers)}");
            }
        }

        [Test]
        public void EveryMobileRobotHasItsOwnProfile()
        {
            var profiles = AssetDatabase.FindAssets("t:RobotProfile", new[] { "Assets/_Game/Prefabs/Robots" });
            Assert.GreaterOrEqual(profiles.Length, 6, "guard, listener, drone, thumper, worker, sweeper");
            RobotProfile Load(string name) => (RobotProfile)BehaviourOf(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Robots/{name}.prefab"));
            var guard = Load("RobotGuard");
            var listener = Load("RobotListener");
            Assert.AreNotSame(guard, listener);
            Assert.IsTrue(guard.Senses.HasEyes);
            Assert.Greater(listener.Senses.HearingMultiplier, 0f);
            var repairman = Load("RobotRepairman");
            Assert.IsTrue(repairman.Senses.HasEyes, "the repairman sees…");
            Assert.AreEqual(0f, repairman.Senses.HearingMultiplier, "…but never hears a player");
        }

        [Test]
        public void BuildingFollowsItsSettings()
        {
            var b = new BuildingSettings { Sizes = HouseSize.Every(1600f, 4), VentsPerRoom = 0f, AutoDoorChance = 0f };
            int seed0 = Enumerable.Range(5, 50).First(x => HouseKinds.Of(x, 0) == HouseKind.Office); // an office: a hospital and a shop choose their floors
            var l = TestHouses.Make(seed0, 0, b);
            Assert.AreEqual(4, l.Floors);
            Assert.That(l.RoomUnits / l.Floors, Is.InRange(2.5f, 6f), "a small house (4 rooms' worth per floor)");
            Assert.IsFalse(l.Doorways.Any(d => d.Kind == EdgeType.Vent), "no vents");
            // no chance of a door: only the doors a doorway always has (toilets, the plant room…), the key doors, the vault's and the storage room's
            var must = new HashSet<Vector3>(l.Doorways.Where(d => DoorRules.Always(l, d)).Select(d => d.Position));
            foreach (var k in l.KeyDoors) must.Add(l.AutoDoors[k.Door].position);
            if (l.VaultDoor >= 0) must.Add(l.AutoDoors[l.VaultDoor].position);
            if (l.StorageDoor >= 0) must.Add(l.AutoDoors[l.StorageDoor].position);
            CollectionAssert.AreEquivalent(must, l.AutoDoors.Select(p => p.position), "only the doors that must be there");

            var onlyServers = new BuildingSettings { RoomWeights = new[] { new RoomWeight(RoomType.Server, 1) } };
            // an office (a hospital and a garage have programs of their own)
            int officeSeed = Enumerable.Range(5, 50).First(x => HouseKinds.Of(x, 1) == HouseKind.Office);
            var s = TestHouses.Make(officeSeed, 1, onlyServers);
            // the locked storage room comes from the house's features, not from the weights
            // (the plant room off the lobby is one of them, and the robots' charging room and prison, taken over)
            // (an office of blocks cuts its rooms before it types them: a room no server room's rule fits — too big, too
            // small — is plain: an office or open space)
            int servers = 0, plain = 0;
            foreach (var room in s.Rooms)
            {
                Assert.IsTrue(room.Type is RoomType.Server or RoomType.Office or RoomType.OpenSpace or RoomType.Lobby or RoomType.Corridor or RoomType.Hall or RoomType.Storage
                    or RoomType.Utility or RoomType.ChargingStation or RoomType.Prison, room.Type.ToString());
                if (room.Type == RoomType.Server) servers++;
                else if (room.Type is RoomType.Office or RoomType.OpenSpace) plain++;
            }
            Assert.Greater(servers, 2 * plain, $"{servers} server rooms, {plain} plain ones: the weights ask for servers only");
        }

        [Test]
        public void DefaultSettingsKeepTheBalanceOfTheCode()
        {
            // The same seed with explicit defaults and without settings: identical houses.
            var a = TestHouses.Get(1, 0);
            var b = TestHouses.Make(1, 0, new BuildingSettings(), new SecuritySettings());
            Assert.AreEqual(a.Floors, b.Floors);
            CollectionAssert.AreEqual(a.Rooms.Select(r => (r.Type, r.Area)), b.Rooms.Select(r => (r.Type, r.Area)));
            Assert.AreEqual(a.RobotSpawns.Count, b.RobotSpawns.Count);
        }

        [Test]
        public void SecurityCountsAndRosterFollowTheSettings()
        {
            var calm = new SecuritySettings { Robots = 0, GreenPer1000 = 0f, GreenPer1000PerHouse = 0f, YellowPer1000 = 0f, YellowPer1000PerHouse = 0f, RedPer1000 = 0f, RedPer1000PerHouse = 0f, Devices = 0, DevicesPer1000PerHouse = 0f, Cameras = 0, CamerasPer1000PerHouse = 0f, Lasers = 0, LasersPer1000PerHouse = 0f,
                SleepingGuards = 0, Wards = new WardSettings { Rooms = 0, RoomsPerHouse = 0, MaxRooms = 0 } };
            var l = TestHouses.Make(9, 1, null, calm);
            // only the traps of the vault or the hidden room (Wards, they are always guarded)
            Assert.AreEqual(0, l.RobotSpawns.Count(r => !l.WardedRooms.Contains(l.Plan.RoomAt(new Vector3(r.Position.x, LevelLayout.FloorY(r.Floor) + 0.3f, r.Position.z))?.Id ?? -1)), "only wards");
            Assert.AreEqual(0, l.CameraSpots.Count);
            Assert.AreEqual(0, l.LaserSpots.Count);

            var drones = new SecuritySettings { SleepingGuards = 0, Roster = new RosterSettings { Robots = new[] { new RosterEntry(RobotKind.Drone, 0, 1f) } } };
            var d = TestHouses.Make(9, 0, null, drones);
            foreach (var spawn in d.RobotSpawns.Where(s => !RobotRoster.IsDevice(s.Kind))) Assert.AreEqual(RobotKind.Drone, spawn.Kind);
        }

        [Test]
        public void LootCountFollowsTheSettings()
        {
            var l = TestHouses.Get(1, 0);
            Assert.Greater(LootPlanner.ItemCount(l, new LootSettings { BaseItems = 20 }), LootPlanner.ItemCount(l));
            Assert.AreEqual(0, LootPlanner.Plan(l, new System.Random(1), new LootSettings { BaseItems = 0, ItemsPerHouse = 0, RoomsPerExtraItem = 1000 }).Count);
        }

        [Test]
        public void RunRulesFollowTheSettings()
        {
            var run = new RunState(new RunSettings { AlarmDuration = 1f });
            run.RaiseAlarm(0.0);
            Assert.IsFalse(run.AlarmActive(1.5));
        }

        [Test]
        public void PlayerRulesFollowTheSettings()
        {
            var stamina = new Stamina(new StaminaSettings { Enabled = true, SprintDuration = 1f });
            for (int i = 0; i < 11; i++) stamina.Tick(true, 0.1f);
            Assert.IsTrue(stamina.Exhausted, "a short sprint bar empties in a second");

            var gas = new GasExposure(new GasSettings { Limit = 2f });
            var last = GasExposure.Effect.None;
            for (int i = 0; i < 25 && last != GasExposure.Effect.Knockout; i++) last = gas.Tick(true, 0.1f);
            Assert.AreEqual(GasExposure.Effect.Knockout, last);

            var h = HealthState.Fresh(0f, new HealthSettings { LevelStartGrace = 0f, ReviveGrace = 0f });
            Assert.IsTrue(h.TryHit(0f), "no grace at the house's start");
            h.Revive(0.1f);
            Assert.IsTrue(h.TryHit(0.1f), "no grace after a revive");

            Assert.AreEqual(0.5f, TraumaRules.SpeedScale(Trauma.Legs, new TraumaSettings { LegSpeed = 0.5f }));

            Assert.AreEqual(20f, new FootstepNoise(new NoiseSettings { SprintRadius = 20f }).Radius(false, true));
        }

        [Test]
        public void ItemValuesComeFromTheConfig()
        {
            var original = ItemCatalog.Colors;
            int points = ItemCatalog.PointsPerCell;
            try
            {
                var colors = ItemCatalog.DefaultColors();
                colors[0].Multiplier = 10;
                ItemCatalog.Configure(colors, 2);
                Assert.AreEqual(1 * 10 * 2, ItemCatalog.Value(0, 0), "a single grey cell");
            }
            finally
            {
                ItemCatalog.Configure(original, points);
            }
        }
    }
}
