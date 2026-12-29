using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Stealth.Tests
{
    /// <summary>
    /// The game instantiates pre-built prefabs, so a broken reference in a prefab is a runtime bug.
    /// These checks catch them in the editor: missing scripts, unassigned references, unregistered network prefabs.
    /// </summary>
    public class PrefabIntegrityTests
    {
        const string Prefabs = "Assets/_Game/Prefabs";
        const string ScenePath = "Assets/_Game/Scenes/Game.unity";

        /// <summary>References that are allowed to stay empty (optional by design).</summary>
        static readonly HashSet<string> Optional = new()
        {
            "Car.Crates",                   // only the van has a stack of crates: the pickup's open at its workbench
            "SecurityCamera.Status.Light",  // the spot light shows the camera's status instead
            "SentryTurret.Status.Light", "MotionSensor.Status.Light", "LidarScanner.Status.Light", "CeilingVacuum.Status.Light",
            "SpiderBot.Status.Light", "LiveFloor.Status.Light", "LureRelay.Status.Light", // a device shows itself by its lamps (FieldBeamTests)
            "RobotController.Status.Light", // a blind robot shines none (FieldBeamTests: every seeing one has its light)
            "RobotBody.StatusLight",
            "TripodRig.Robot",              // the listener's body on its own: RobotParts.Wire gives it its robot
            "SafeKey.Safe",                 // only a safe's keys: the conspiracy hatch's locks are not safes (SafeKey.Pad is set by its keypad)
            "WaySign.Foot",                 // a steel sign has no lower rail
            "GlowLamp.Picture",             // only a lamp with one shade has the eye's light in it
            "RoomLight.Halo",               // a ceiling grid's panel has no glow on the ceiling round it
            "RoomLight.ShadowAnchor",       // only the panel's is put away (the big lamp is always a light)
            "HumanRig.OwnSkin",             // only an older person (head and hands in one part): a newer one's head is a part of its own
            "RobotController.PatchPrefab",  // only the robots that leave smoke or gas
            "RobotController.Tracer",       // only the robot with a gun
            "RobotController.Muzzle",
            "RobotController.Gun",          // only the gunner's arm aims itself
            "GameNetwork.SteamTransport",
            "CheatPanel.Items.Array.data[0]", "CheatPanel.Items.Array.data[1]", "CheatPanel.Items.Array.data[2]", "CheatPanel.Items.Array.data[3]",
            "CheatPanel.Items.Array.data[4]", "CheatPanel.Items.Array.data[5]", "CheatPanel.Items.Array.data[6]", "CheatPanel.Items.Array.data[7]", // (no buttons for the old tetris pieces)
            "RobotController.Lidar",         // only the sweeper has a floor lidar
            "PropFiller.Frame",              // only a bookcase's filler hides behind a style's own frame
            "RobotController.CargoSlot",     // only workers carry loot
            "RobotController.CargoVisuals",
            "RobotAnimator.ArmUpper",        // only workers have an arm
            "RobotAnimator.DragUpper",       // only the robots that drag bodies away have that arm
            "RobotAnimator.DragFore",
            "RobotAnimator.ArmFore",
            "RobotAnimator.ArmHand",
            "RobotBody.ArmUpper", "RobotBody.ArmFore", "RobotBody.ArmHand",
            "RobotController.Tripod",        // only the listener is a tripod
            "Resident.Pack",                 // only the camp's people carry a rucksack (not the courier)
            "Car.Grinder2",                  // the pickup's shredder has one drum, the minibus's two
            "CarDash.Gas.Pad", "CarDash.Brake.Pad", "CarDash.Clutch.Pad", // the pickup's pedals are part of its cab
            "Car.Shell",                     // only the minibus is walked into
            "Car.Terminal",                  // only the minibus has the Bunker's terminal
            "CarDash.Tank", "CarDash.Need",  // only the minibus has the big fuel dial over the windscreen
            "Car.Den",                       // only the minibus gives Linus a den (the pickup: the bed)
            "Blob.m_Material",               // a UI graphic: empty is Unity's default UI material
            "AutoDoor.Swing",                // sliding doors have panels, the vault's round door a hinge instead
            "AutoDoor.PanelA",
            "AutoDoor.PanelB",
            "AutoDoor.SwingB",               // only the street doors have a second leaf
            "AutoDoor.Wheel",                // only the vault's door has a wheel to spin
            "AutoDoor.LockedPicture",        // only the storage room's door shows its terminal's picture
            "AutoDoor.OpenPicture",
            "AutoDoor.Barrier",              // only the vault's door keeps robots out by itself
            "AutoDoor.LeafB",                // the vault's door is one leaf
            "LiftButton.Cab",                // a call button on a landing is not in the cab
            "AutoDoor.Number",               // only a flat's entry door carries its number
            "PropVariants.Frame",            // only shelves swap their books for a style's own model
            "SecurityTerminal.Pictures",     // the kiosk's screen (set when it stands as one): the console's monitors have their own
            "VoicePlayback.Twin",            // nor from a second place
            "VoicePlayback.Owner",           // the relay's loudspeaker plays a voice that is nobody's own
            "RobotBody.DragUpper",           // a body: only the robots that drag bodies away have that arm
            "RobotBody.DragFore",
            "RobotBody.WeaponStowed",        // a body: only the nurse has a weapon beside what she holds
            "RobotBody.WeaponDrawn",
            "RobotAnimator.WeaponStowed",
            "RobotAnimator.WeaponDrawn",
            "GuardSounds.Charging",          // a shell's voice loops are its sound set's: a robot with none (the nurse) keeps quiet
            "GuardSounds.Patrolling",
            "GuardSounds.Chasing",
            "RobotTakes.Hips",               // a body with takes: the guards have feet and a staff in the other hand, the nurse a wheel
            "RobotTakes.StaffUpperArm",
            "RobotTakes.StaffForearm",
            "RobotTakes.StaffHand",
            "RobotTakes.Wheel",
            "RobotBody.Muzzle",              // a body: only the robots that throw or shoot something
            "RobotBody.CargoSlot",           // a body: only the robots that carry something show it
            "BatteryGauge.Robot",            // on a body, given its robot as the robot is put together (RobotParts; checked assembled)
        };

        static IEnumerable<string> AllPrefabPaths() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs }).Select(AssetDatabase.GUIDToAssetPath);

        static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        [Test]
        public void TheSewersBunkerKitHasAPrefabForEveryRoomPieceAndTheStandItsNotice()
        {
            // a kit built before a kind was added skips it silently in the camp (no floors: the hall's are dropped there)
            var sewer = Load("Assets/_Game/Prefabs/Level/Sewer.prefab").GetComponent<SewerLocation>();
            Assert.AreEqual((int)CampPieceKind.RigBare, sewer.Camp.Pieces.Length, "a prefab per room piece kind: rebuild with REBUILD=Sewer");
            for (int k = 0; k < sewer.Camp.Pieces.Length; k++) Assert.IsNotNull(sewer.Camp.Pieces[k], ((CampPieceKind)k).ToString());
            Assert.AreEqual(Stealth.Game.MetaProgress.BuildingCount, sewer.Camp.Buildings.Length, "a station per camp building: rebuild with REBUILD=Sewer");
            for (int b = 0; b < sewer.Camp.Buildings.Length; b++) Assert.AreEqual((Stealth.Game.CampBuilding)b, sewer.Camp.Buildings[b]?.Building, "each in its place");
            Assert.IsNotNull(sewer.CampStandPrefab, "the stand");
            Assert.IsNotNull(sewer.CampStandPrefab.Notice, "the stand's notice: rebuild with REBUILD=CampStand");
            Assert.IsEmpty(sewer.CampStandPrefab.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger), "the stand blocks nothing");
        }

        [Test]
        public void TheScreensAreDrawnOverTheViewNotInTheWorld()
        {
            // (a nested canvas's renderMode is its root's: setting it on a child once made the whole HUD a world-space canvas)
            foreach (var name in new[] { "HUD", "Menu", "Inventory" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/UI/{name}.prefab");
                Assert.IsNotNull(prefab, name);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, prefab.GetComponent<Canvas>().renderMode, name);
            }
        }

        [Test]
        public void EveryNetworkTransformSendsUnreliableDeltas()
        {
            // (2026-12-17/18 co-op: reliable deltas of every robot, item and player at tick 30 queued up behind a client's
            // lossy link until his house was tens of seconds behind and he left to rejoin; a lost delta is outdated by the next)
            int count = 0;
            foreach (var path in AllPrefabPaths())
                foreach (var nt in Load(path).GetComponentsInChildren<Unity.Netcode.Components.NetworkTransform>(true))
                {
                    count++;
                    Assert.IsTrue(nt.UseUnreliableDeltas, $"{path}: {nt.name}");
                }
            Assert.Greater(count, 0);
        }

        [Test]
        public void NoMissingScripts([ValueSource(nameof(AllPrefabPaths))] string path)
        {
            var go = Load(path);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), $"{path}: {t.name}");
        }

        [Test]
        public void GameComponentsHaveTheirReferences([ValueSource(nameof(AllPrefabPaths))] string path)
        {
            using var robot = new AssembledRobot(Load(path)); // (a robot's shell is checked as put together from its parts)
            var go = robot.Go;
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (c == null || c.GetType().Namespace == null || !c.GetType().Namespace.StartsWith("Stealth")) continue;
                var so = new SerializedObject(c);
                var p = so.GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.name == "m_Script") continue;
                    string id = $"{c.GetType().Name}.{p.propertyPath}";
                    if (Optional.Contains(id) || IsGap(id) || !OurField(c.GetType(), p.propertyPath)) continue;
                    Assert.IsNotNull(p.objectReferenceValue, $"{path}: {c.name}/{id} is not assigned");
                }
            }
        }

        /// <summary>
        /// Whether the property's field is one of ours, not one a Unity base class declares (a ChoiceList is uGUI's Dropdown:
        /// its navigation links and the like are optional by design).
        /// </summary>
        static bool OurField(System.Type type, string propertyPath)
        {
            string name = propertyPath.Split('.')[0];
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
            for (var t = type; t != null; t = t.BaseType)
                if (t.GetField(name, F) != null) return t.Namespace != null && t.Namespace.StartsWith("Stealth");
            return true; // (not found by reflection: checked as before)
        }

        /// <summary>A slot of a table by robot kind whose number no robot has any more (<see cref="RobotRoster.KindCount"/>).</summary>
        static bool IsGap(string id)
        {
            var m = System.Text.RegularExpressions.Regex.Match(id, @"^(GameManager.RobotPrefabs|GameHUD.HackKindIcons|GameHUD.HackKindPictures|TerminalScreens.HackKindPictures|MapView.KindIcons)\.Array\.data\[(\d+)\]$");
            return m.Success && !RobotRoster.Kinds.Contains((RobotKind)int.Parse(m.Groups[2].Value));
        }

        [Test]
        public void EveryKindHasAPrefabOfThatKind()
        {
            var gm = Load($"{Prefabs}/Network/Session.prefab").GetComponent<GameManager>();
            Assert.AreEqual(RobotRoster.KindCount, gm.RobotPrefabs.Length);
            foreach (var kind in RobotRoster.Kinds)
            {
                var robot = gm.RobotPrefabs[(int)kind];
                Assert.IsNotNull(robot, $"{kind} has a prefab");
                Assert.AreEqual(kind, robot.GetComponent<Detector>().Kind, $"{robot.name} is tagged with its kind");
            }
            // the other looks of a kind (the nurse's second): tagged with a kind that has its own prefab, and spawnable
            var network = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/_Game/Data/NetworkPrefabs.asset");
            Assert.IsTrue(gm.RobotLooks.Any(l => l.GetComponent<Detector>().Kind == RobotKind.Nurse), "the nurse has a second look");
            foreach (var look in gm.RobotLooks)
            {
                Assert.IsNotNull(look, "an empty look");
                var kind = look.GetComponent<Detector>().Kind;
                Assert.IsNotNull(gm.RobotPrefabs[(int)kind], $"{look.name} is a look of {kind}, which has no prefab of its own");
                Assert.AreNotSame(gm.RobotPrefabs[(int)kind], look, $"{look.name} is listed twice");
                Assert.IsTrue(network.Contains(look), $"{look.name} is not a network prefab: clients could not spawn it");
            }
            Assert.IsNotNull(gm.ItemPrefab);
            Assert.IsNotNull(gm.LaserPrefab);
            Assert.IsNotNull(gm.Art);
        }

        [Test]
        public void NetworkPrefabsAreRegisteredWithHashes()
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/_Game/Data/NetworkPrefabs.asset");
            var registered = list.PrefabList.Select(p => p.Prefab).ToList();
            foreach (var path in AllPrefabPaths())
            {
                var no = Load(path).GetComponent<NetworkObject>();
                if (no == null) continue;
                Assert.Contains(no.gameObject, registered, $"{path} is in the network prefab list");
                Assert.AreNotEqual(0u, no.PrefabIdHash, $"{path} has a hash");
            }
        }

        [Test]
        public void LevelArtIsComplete()
        {
            var art = TestAssets.LevelArt;
            var so = new SerializedObject(art);
            var p = so.GetIterator();
            while (p.NextVisible(true))
                if (p.propertyType == SerializedPropertyType.ObjectReference && p.name != "m_Script")
                    Assert.IsNotNull(p.objectReferenceValue, $"LevelArt.{p.name}");
            foreach (PropKind k in System.Enum.GetValues(typeof(PropKind)))
                Assert.IsNotNull(art.Prop(k), $"prop {k}");
        }

        [Test]
        public void MovingPartsHavePivots()
        {
            foreach (var path in AllPrefabPaths().Where(p => p.Contains("/Robots/") || p.Contains("/Sensors/")))
                foreach (var t in Load(path).GetComponentsInChildren<Transform>(true))
                {
                    bool moving = t.name.StartsWith("AccentLeg") || t.name.StartsWith("AccentWheel") || t.name.StartsWith("AccentRotor");
                    if (!moving || t.name.EndsWith("Pivot")) continue; // (…_Pivot: turned by RobotAnimator; …Pivot: by the body's own component, RigidRobot)
                    Assert.IsTrue(t.parent.name.EndsWith("Pivot"), $"{path}: {t.name} hangs on a pivot");
                }
        }

        [Test]
        public void InventoryScreenHasACellPerSlot()
        {
            var ui = Load($"{Prefabs}/UI/Inventory.prefab").GetComponent<InventoryUI>();
            int slots = 0;
            for (int y = 0; y < InventoryLayout.Height; y++)
                for (int x = 0; x < InventoryLayout.Width; x++)
                    if (InventoryLayout.IsCell(x, y)) slots++;
            Assert.AreEqual(slots, ui.Cells.Length);
        }

        [Test]
        public void InventoryScreenHasASlotPerOneThingPlace()
        {
            // the hand, the quick slots, the head, the belt, the feet: each drawn and reachable exactly once
            var ui = Load($"{Prefabs}/UI/Inventory.prefab").GetComponent<InventoryUI>();
            var places = new List<byte> { Stealth.Player.Backpack.HandX, Stealth.Player.Backpack.HeadX, Stealth.Player.Backpack.WornX, Stealth.Player.Backpack.FeetX };
            for (int q = 0; q < Stealth.Player.Backpack.QuickSlots; q++) places.Add((byte)(Stealth.Player.Backpack.QuickX0 + q));
            CollectionAssert.AreEquivalent(places, ui.Slots.Select(s => s.X).ToList());
            foreach (var slot in ui.Slots)
            {
                Assert.IsNotNull(slot.Root, $"slot {slot.X}: its rect");
                Assert.IsNotNull(slot.Items, $"slot {slot.X}: where its thing is drawn");
                Assert.IsNotNull(slot.Background, $"slot {slot.X}: its frame");
            }
            Assert.IsNotNull(ui.BodyPanel, "the body panel");
            Assert.IsNotNull(ui.LegsMark);
            Assert.IsNotNull(ui.LungsMark);
        }

        [Test]
        public void TheBenchAndTheCratesStandOverTheQuickSlots()
        {
            var ui = Load($"{Prefabs}/UI/Inventory.prefab").GetComponent<InventoryUI>();
            float top = ui.Panel.anchoredPosition.y + ui.Panel.sizeDelta.y;
            foreach (var panel in new[] { ui.BenchPanel, ui.CratesPanel })
                Assert.GreaterOrEqual(((RectTransform)panel.transform).anchoredPosition.y, top, $"{panel.name}: covers the backpack's quick slots");
            // both open at the car: the crates over the bench, still on a 720 px high screen
            float both = top + ((RectTransform)ui.BenchPanel.transform).sizeDelta.y + ((RectTransform)ui.CratesPanel.transform).sizeDelta.y;
            Assert.Less(both, 700f, "the bench and the crates over it leave the screen");
        }

        [Test]
        public void TheHudHasAnIconForEveryCondition()
        {
            var hud = Load($"{Prefabs}/UI/HUD.prefab").GetComponent<GameHUD>();
            Assert.AreEqual(Stealth.Player.StatusRules.Kinds, hud.StatusSprites.Length);
            for (int i = 0; i < hud.StatusSprites.Length; i++) Assert.IsNotNull(hud.StatusSprites[i], $"{(Stealth.Player.Condition)i}: its icon");
            Assert.AreEqual(Stealth.Player.StatusRules.Kinds, hud.StatusIcons.Length, "room in the row for every condition at once");
        }

        [Test]
        public void GameSceneOnlyBootsAndTheContentRootHoldsTheGame()
        {
            // (P27: the scene links to no prefab — every asset is built once, into the content; Boot makes the screens)
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var boot = roots.Select(r => r.GetComponent<Stealth.Game.Boot>()).FirstOrDefault(b => b != null);
                Assert.IsNotNull(boot, "the scene boots the game");
                Assert.IsNotNull(boot.Screen, "a boot screen: the only picture before the game's content is in");
                Assert.IsNotNull(boot.Screen.GetComponentInChildren<Stealth.UI.LocText>(true), "its word follows the language");
                Assert.IsFalse(roots.Any(PrefabUtility.IsPartOfPrefabInstance), "no prefab instance in the scene: it would be built into the player as well");
                Assert.IsTrue(roots.Any(r => r.GetComponent<UnityEngine.EventSystems.EventSystem>() != null), "an event system for the menu");
                var nm = roots.Select(r => r.GetComponent<NetworkManager>()).FirstOrDefault(n => n != null);
                Assert.IsNotNull(nm);
                Assert.IsNull(nm.NetworkConfig.PlayerPrefab, "the player prefab comes from the content root");
                Assert.IsEmpty(nm.NetworkConfig.Prefabs.NetworkPrefabsLists, "the networked prefabs come from the content root");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
            var root = AssetDatabase.LoadAssetAtPath<Stealth.Game.GameRoot>(Stealth.Game.GameRoot.AssetPath);
            Assert.IsNotNull(root, "the whole game's root (build the assets)");
            Assert.IsNotNull(root.Session);
            Assert.IsNotNull(root.Session.GetComponent<GameManager>());
            Assert.IsNotNull(root.Player);
            Assert.IsTrue(root.NetworkPrefabs is NetworkPrefabsList);
            foreach (var screen in new[] { "HUD", "Inventory", "StashBoard" })
                Assert.IsTrue(root.Screens.Any(s => s != null && s.name == screen), $"{screen} is made once the game is in");
        }

        /// <summary>
        /// Every robot and device, hacked any way (the state comes the same to every peer): its own hum goes quiet, and comes
        /// back when it wakes; and every sound source on it belongs to something that falls silent while it is hacked (its
        /// loop, a guard's voice loop, a relay's loudspeaker) — a new sound on a robot cannot go on humming after a hack.
        /// </summary>
        [Test]
        public void EveryRobotAndDeviceFallsSilentWhenHacked()
        {
            int robots = 0;
            var folders = new[] { "Assets/_Game/Prefabs/Robots", "Assets/_Game/Prefabs/Sensors" };
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", folders).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || prefab.GetComponent<Detector>() == null) continue;
                var loops = prefab.GetComponentsInChildren<Stealth.Audio.LoopSound>(true);
                var owned = new HashSet<AudioSource>(loops.Select(l => l.Source));
                foreach (var g in prefab.GetComponentsInChildren<Stealth.Audio.GuardSounds>(true)) owned.Add(g.Source);
                foreach (var v in prefab.GetComponentsInChildren<Stealth.Audio.VoicePlayback>(true)) owned.Add(v.Source);
                foreach (var v in prefab.GetComponentsInChildren<Stealth.Audio.VoiceTwin>(true)) owned.Add(v.Source);
                foreach (var m in prefab.GetComponentsInChildren<Stealth.Audio.RobotMouth>(true)) owned.Add(m.Source); // (silent hacked: RobotMouth.Update)
                foreach (var source in prefab.GetComponentsInChildren<AudioSource>(true))
                    Assert.IsTrue(owned.Contains(source), $"{path}: {source.name}'s sound is nobody's — it would play on after a hack");

                var robot = new AssembledRobot(prefab);
                var go = robot.Go != prefab ? robot.Go : Object.Instantiate(prefab);
                try
                {
                    var detector = go.GetComponent<Detector>();
                    var mine = go.GetComponentsInChildren<Stealth.Audio.LoopSound>(true);
                    var state = DetectorSnapshot.Initial;
                    state.Hacked = true;
                    detector.ApplyReplicated(state);
                    foreach (var loop in mine) Assert.IsFalse(loop.On, $"{path}: hacked, {loop.name} still hums");
                    state.Hacked = false;
                    detector.ApplyReplicated(state);
                    foreach (var loop in mine) Assert.IsTrue(loop.On, $"{path}: awake again, {loop.name} hums again");
                    robots++;
                }
                finally { Object.DestroyImmediate(go); }
            }
            Assert.Greater(robots, 20, "every robot and device was looked at");
        }

        /// <summary>
        /// No robot hums standing still (the play of 2026-12-17: the motors and «sensor» hums of every robot in earshot piled
        /// into one noise): a wheel, rotor or track loop sounds only while the robot moves (<see cref="Stealth.Audio.LoopSound.OnlyMoving"/>),
        /// the guard's voice loop only while it chases, and the laser gate does not hum.
        /// </summary>
        [Test]
        public void NoRobotHumsStandingStill()
        {
            int robots = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Robots", "Assets/_Game/Prefabs/Sensors" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || prefab.GetComponent<Detector>() == null && !path.EndsWith("LaserGate.prefab")) continue;
                using (var robot = new AssembledRobot(prefab))
                {
                    var go = robot.Go;
                    bool mobile = go.GetComponent<RobotController>() != null;
                    foreach (var loop in go.GetComponentsInChildren<Stealth.Audio.LoopSound>(true))
                    {
                        if (loop.Source == null || loop.Source.clip == null) continue;
                        Assert.IsTrue(mobile && loop.OnlyMoving, $"{path}: {loop.name} hums standing still ({loop.Source.clip.name})");
                    }
                    foreach (var g in go.GetComponentsInChildren<Stealth.Audio.GuardSounds>(true))
                        Assert.IsTrue(g.Charging == null && g.Patrolling == null, $"{path}: the guard hums resting or on its rounds");
                    robots++;
                }
            }
            Assert.Greater(robots, 20, "every robot and device was looked at");
        }

        /// <summary>
        /// Both cars: the floor things lie on (an area at least), and everything inside under the body, so it rides its
        /// bounce; the van has its stack of crates (the pickup's are opened at its workbench).
        /// </summary>
        [Test]
        public void TheCarsFloorAndCratesRideTheBody()
        {
            foreach (var path in new[] { "Assets/_Game/Prefabs/Vehicles/Car.prefab", "Assets/_Game/Prefabs/Vehicles/Van.prefab" })
            {
                var car = AssetDatabase.LoadAssetAtPath<Stealth.Vehicles.Car>(path);
                Assert.IsNotNull(car, path);
                Assert.Greater(car.Floor.Count, 0, $"{car.name}: its floor");
                Assert.IsNotNull(car.Body, $"{car.name}: its body");
                foreach (var part in car.Seats.Concat(new[] { car.Bed, car.CargoRoot }))
                    Assert.IsTrue(part.IsChildOf(car.Body), $"{car.name}: {part.name} under the body");
            }
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Stealth.Vehicles.Car>("Assets/_Game/Prefabs/Vehicles/Van.prefab").Crates, "the van's crates");
        }
    }
}
