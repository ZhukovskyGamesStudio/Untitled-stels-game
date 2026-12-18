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
            "SecurityCamera.Status.Light",  // the spot light shows the camera's status instead
            "SafeKey.Safe",                 // only a safe's keys: the conspiracy hatch's locks are not safes (SafeKey.Pad is set by its keypad)
            "GlowLamp.Picture",             // only a lamp with one shade has the eye's light in it
            "RoomLight.Halo",               // a ceiling grid's panel has no glow on the ceiling round it
            "RoomLight.ShadowAnchor",       // only the panel's is put away (the big lamp is always a light)
            "HumanRig.OwnSkin",             // only an older person (head and hands in one part): a newer one's head is a part of its own
            "RobotController.PatchPrefab",  // only the robots that leave goo, smoke or gas
            "RobotController.Tracer",       // only the robot with a gun
            "RobotController.Muzzle",
            "RobotController.Mouth",        // only a robot made of parts (it has lines of its own to say from it)
            "HazardView.Body",              // a puddle has a body, a cloud has particles
            "HazardView.Cloud",
            "GameNetwork.SteamTransport",
            "CheatPanel.Items.Array.data[0]", "CheatPanel.Items.Array.data[1]", "CheatPanel.Items.Array.data[2]", "CheatPanel.Items.Array.data[3]",
            "CheatPanel.Items.Array.data[4]", "CheatPanel.Items.Array.data[5]", "CheatPanel.Items.Array.data[6]", "CheatPanel.Items.Array.data[7]", // (no buttons for the old tetris pieces)
            "RobotController.Lidar",         // only the sweeper has a floor lidar
            "PropFiller.Frame",              // only a bookcase's filler hides behind a style's own frame
            "RobotController.CargoMesh",     // only workers carry loot
            "RobotController.CargoRenderer",
            "RobotController.CargoVisuals",
            "RobotAnimator.ArmUpper",        // only workers have an arm
            "RobotAnimator.DragUpper",       // only the robots that drag bodies away have that arm
            "RobotAnimator.DragFore",
            "RobotAnimator.ArmFore",
            "RobotAnimator.ArmHand",
            "RobotController.Tripod",        // only the listener is a tripod
            "Resident.Pack",                 // only the camp's people carry a rucksack (not the courier, the chief)
            "Car.Grinder2",                  // the pickup's shredder has one drum, the minibus's two
            "CarDash.Gas.Pad", "CarDash.Brake.Pad", "CarDash.Clutch.Pad", // the pickup's pedals are part of its cab
            "Car.Shell",                     // only the minibus is walked into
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
            "AutoDoor.BlockerB",             // only a door-and-a-half's narrow leaf has a blocker of its own
            "LiftButton.Cab",                // a call button on a landing is not in the cab
            "AutoDoor.Number",               // only a flat's entry door carries its number
            "PropVariants.Frame",            // only shelves swap their books for a style's own model
            "SecurityTerminal.Pictures",     // the kiosk's screen (set when it stands as one): the console's monitors have their own
            "VoicePlayback.Owner",           // the relay's loudspeaker plays a voice that is nobody's own
            "RobotBody.DragUpper",           // a body: only the robots that drag bodies away have that arm
            "RobotBody.DragFore",
            "RobotBody.ToolUpper",           // a body: only the nurse has a second arm that holds a tool, and a weapon
            "RobotBody.ToolFore",
            "RobotBody.WeaponStowed",
            "RobotBody.WeaponDrawn",
            "RobotAnimator.ToolUpper",
            "RobotAnimator.ToolFore",
            "RobotAnimator.WeaponStowed",
            "RobotAnimator.WeaponDrawn",
            "GuardSounds.Charging",          // a shell's voice loops are its sound set's: a robot with none (the nurse) keeps quiet
            "GuardSounds.Patrolling",
            "GuardSounds.Chasing",
            "RobotBody.CargoMesh",           // a body: only the robots that carry something show it
            "RobotBody.CargoRenderer",
            "BatteryGauge.Robot",            // on a body, given its robot as the robot is put together (RobotParts; checked assembled)
        };

        static IEnumerable<string> AllPrefabPaths() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs }).Select(AssetDatabase.GUIDToAssetPath);

        static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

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
                    if (!moving || t.name.EndsWith(RobotAnimator.PivotSuffix)) continue;
                    Assert.IsTrue(t.parent.name.EndsWith(RobotAnimator.PivotSuffix), $"{path}: {t.name} hangs on a pivot");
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
            var root = AssetDatabase.LoadAssetAtPath<Stealth.Game.GameRoot>("Assets/_Game/Data/Content/Game.asset");
            Assert.IsNotNull(root, "the game's content root (build the assets)");
            Assert.IsNotNull(root.Config);
            Assert.IsNotNull(root.Session);
            Assert.IsNotNull(root.Session.GetComponent<GameManager>());
            Assert.IsNotNull(root.Player);
            Assert.IsTrue(root.NetworkPrefabs is NetworkPrefabsList);
            foreach (var screen in new[] { "HUD", "Inventory", "Menu", "StashBoard" })
                Assert.IsTrue(root.Screens.Any(s => s != null && s.name == screen), $"{screen} is made at the start");
            Assert.IsNotNull(root.AudioDirector);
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
        /// The car's four shelves (the trunk upgrade): each a shelf of its own number with its grid's corner on its board's
        /// top — the grid runs along the board and lies within it, clear of its ends — and a piece for every cell.
        /// </summary>
        [Test]
        public void TheCarsShelvesLieOnTheirBoards()
        {
            var car = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Vehicles/Car.prefab");
            Assert.IsNotNull(car);
            var shelves = car.GetComponentsInChildren<Stealth.Vehicles.CarShelf>(true).OrderBy(s => s.Number).ToArray();
            Assert.AreEqual(Stealth.Vehicles.CarShelves.Count, shelves.Length, "the trunk's four shelves");
            var grid = Stealth.Vehicles.CarShelves.GridSize;
            for (int i = 0; i < shelves.Length; i++)
            {
                var shelf = shelves[i];
                Assert.AreEqual(i, shelf.Number);
                Assert.IsNotNull(shelf.Board, $"shelf {i}: its board");
                Assert.IsTrue(shelf.Surface != null && shelf.Surface.Grid != null && shelf.Surface.Highlights != null, $"shelf {i}: its grid on the board");
                Assert.AreEqual(Stealth.Vehicles.CarShelves.Columns * Stealth.Vehicles.CarShelves.Rows, shelf.Pieces.Length, $"shelf {i}: a piece per cell");
                var board = shelf.GetComponentsInChildren<MeshFilter>(true).First(f => f.name.Contains($"Shelf{i + 1}_Board"));
                var b = board.sharedMesh.bounds;
                // the grid's far corners in the board mesh's own space: on its top, within its length and depth
                foreach (var corner in new[] { Vector3.zero, new Vector3(grid.x, 0f, 0f), new Vector3(0f, 0f, -grid.y), new Vector3(grid.x, 0f, -grid.y) })
                {
                    var p = board.transform.InverseTransformPoint(shelf.Board.TransformPoint(corner));
                    var lo = b.min - Vector3.one * 0.01f;
                    var hi = b.max + Vector3.one * 0.01f;
                    Assert.IsTrue(p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z,
                        $"shelf {i}: the grid's corner {corner} lies off its board ({p} not in {b})");
                }
                Assert.AreEqual(0f, Vector3.Dot(shelf.Board.up, Vector3.up) - 1f, 1e-3f, $"shelf {i}: the grid lies flat");
            }
        }
    }
}
