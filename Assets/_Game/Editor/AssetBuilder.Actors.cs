using System;
using System.Linq;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Net;
using Stealth.Player;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace Stealth.EditorTools
{
    public static partial class AssetBuilder
    {
        const string RobotPrefabs = PrefabsDir + "/Robots";
        const string SensorPrefabs = PrefabsDir + "/Sensors";

        struct Actors
        {
            public GameObject Player, Item, Laser;
            /// <summary>Indexed by RobotKind.</summary>
            public GameObject[] Robots;
        }

        static Actors BuildActors()
        {
            var ripple = Prefab(PrefabsDir + "/FX/RadioRipple.prefab", BuildRadioRipple).GetComponent<RadioRipple>();
            s_StompRipple = Prefab(PrefabsDir + "/FX/StompRipple.prefab", BuildStompRipple).GetComponent<RadioRipple>();
            var visuals = DataAsset<ItemVisuals>(DataDir + "/ItemVisuals.asset", v =>
            {
                v.Meshes = ItemCatalog.Shapes.Select(s => ItemPieceMesh(s.Id)).ToArray();
            });
            // One material per configured colour (ItemsConfig can grow).
            visuals.ColorMaterials = Enumerable.Range(0, ItemCatalog.Colors.Length).Select(i => M($"Item_{i}")).ToArray();
            EditorUtility.SetDirty(visuals);
            FillToolVisuals(visuals);

            var a = new Actors
            {
                Item = Prefab(PrefabsDir + "/Items/WorldItem.prefab", () => BuildWorldItem(visuals)),
                Player = Prefab(PrefabsDir + "/Player/Player.prefab", BuildPlayer),
                Laser = Prefab(SensorPrefabs + "/LaserGate.prefab", BuildLaser),
                Robots = new GameObject[RobotRoster.KindCount],
            };

            void Robot(RobotKind kind, string path, Func<GameObject> build) => a.Robots[(int)kind] = Prefab(path, () =>
            {
                var go = build();
                go.GetComponent<Detector>().Kind = kind;
                return go;
            });

            Robot(RobotKind.Guard, RobotPrefabs + "/RobotGuard.prefab", () =>
            {
                var go = MobileRobot("RobotGuard", "robot_guard", "RobotBody", 0.4f, new Vector3(0, 1.84f, 0.3f), ripple, (s, t, anim) =>
                {
                    anim.Bob = 0.06f;
                    s.ViewDistance = 13f; s.ViewAngle = 100f; // deaf: the first houses are full of guards
                    t.PatrolSpeed = 1.8f; t.InvestigateSpeed = 2.8f; t.ChaseSpeed = 4f;
                    t.PatrolWaitMin = 6.25f; t.PatrolWaitMax = 12.5f; // stands at a point long enough to be read and slipped past
                    t.DragGrip = new Vector3(0.38f, 0.6f, -0.35f);
                });
                // it drags a body with its right forelimb: the femur blade from its joint on the coxa, the tibia blade and the hook
                // (creatures/walkers.py guard: el, wr, tip of the limb at Blender -x)
                DragArm(go, new Vector3(0.3f, 1.24f, 0.33f), new Vector3(0.23f, 1.64f, 0.55f), new Vector3(0.21f, 0.98f, 0.5f));
                // what a guard may carry (the hostage's cage key) hangs at its belt behind, off to one side — the lower edge of
                // the torso (it starts at 1.5 m over the legs), where a player sneaking up sees it
                var rc = go.GetComponent<RobotController>();
                var cargo = Child(go.transform, "Cargo", new Vector3(0.17f, 1.47f, -0.13f));
                cargo.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
                rc.CargoMesh = cargo.AddComponent<MeshFilter>();
                rc.CargoRenderer = cargo.AddComponent<MeshRenderer>();
                rc.CargoRenderer.enabled = false;
                rc.CargoVisuals = visuals;
                // The battery on its back (Tools/Blender/guard_battery.py): a flat pack half the back's size with a tall
                // window; the bar in it shows the charge left before it goes to its dock (BatteryGauge). No writing.
                if (HasModel("guard_battery"))
                {
                    var anim = go.GetComponent<RobotAnimator>();
                    var pack = Model("guard_battery");
                    pack.name = "Battery";
                    pack.transform.SetParent(anim.Model != null ? anim.Model : go.transform, false);
                    pack.transform.localPosition = GuardBatteryAt;
                    Paint(pack, "RobotBody", "RobotAccent", "SensorGlow");
                    foreach (var c in pack.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    var bar = Find(pack, "EyeBatteryFill");
                    var bb = bar.GetComponent<Renderer>().bounds;
                    // the bar on a pivot at its lower edge: scaled up from there
                    var fill = Child(pack.transform, "Fill", pack.transform.InverseTransformPoint(new Vector3(bb.center.x, bb.min.y, bb.center.z)));
                    bar.SetParent(fill.transform, true);
                    var gauge = go.AddComponent<BatteryGauge>();
                    gauge.Robot = rc;
                    gauge.Fill = fill.transform;
                    gauge.Bar = bar.GetComponent<Renderer>();
                    bar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                // no motor hum of the old guard: its own voice says what it does (GuardSounds)
                foreach (var loop in go.GetComponents<Stealth.Audio.LoopSound>())
                {
                    var source = loop.Source;
                    Object.DestroyImmediate(loop, true); // first: it requires its source, which could not go before it
                    if (source != null) Object.DestroyImmediate(source, true);
                }
                // its own voice: charging on its dock, walking its rounds, chasing (GuardSounds)
                var voice = Child(go.transform, "GuardVoice", new Vector3(0f, 1.6f, 0f));
                var gs = go.AddComponent<Stealth.Audio.GuardSounds>();
                gs.Source = voice.AddComponent<AudioSource>();
                gs.Source.playOnAwake = false;
                gs.Charging = s_Bank.GuardCharge;
                gs.Patrolling = s_Bank.GuardPatrol;
                gs.Chasing = s_Bank.GuardChase;
                return go;
            });
            Robot(RobotKind.Listener, RobotPrefabs + "/RobotListener.prefab", () =>
            {
                // a studio microphone on a tripod (Tools/Blender/listener_tripod.py); until its model is exported the old
                // listener stands in (it rolls, and has no boom to strike with)
                bool tripod = HasModel("listener_tripod");
                var go = MobileRobot("RobotListener", tripod ? "listener_tripod" : "robot_listener", "ListenerBody", 0.55f,
                    tripod ? new Vector3(0, 1.45f, 0.1f) : new Vector3(0, 1.2f, 0f), ripple, (s, t, anim) =>
                {
                    s.HasEyes = false; s.HearingMultiplier = 1.6f; s.HearingSpeed = 0.25f; // hears far, makes sure slowly
                    t.CanUseStairs = false; // a tripod
                    t.PatrolSpeed = 1.5f; t.InvestigateSpeed = 1.4f; t.ChaseSpeed = 2.2f; t.LoseTargetAfter = 3f;
                    t.HeardOnly = 1.2f;  // it stands still; it moves and strikes only while it hears someone
                    t.StrikeTime = 0.9f; // the microphone's boom swings: the hit lands when it comes down
                });
                if (!tripod) return go;
                var rc = go.GetComponent<RobotController>();
                var anim = go.GetComponent<RobotAnimator>();
                var model = anim.Model.gameObject;
                // The model stands with its legs straight down under the head. Its parts by their names (after
                // Body / Accent / Eye): Leg{n}, Foot{n} — a leg on a pivot at its hinge; Crown, Column — the head;
                // Holder — the microphone's swivel; Boom, Mic, Pop — what swings on it. TripodRig poses the pivots.
                var rig = go.AddComponent<TripodRig>();
                rig.Robot = rc;
                rc.Tripod = rig;
                var root = Child(model.transform, "Rig");
                var head = Child(root.transform, "Head", TripodGait.Crown);
                var holder = Child(head.transform, "Holder", TripodGait.BoomJoint - TripodGait.Crown);
                var boom = Child(holder.transform, "Boom");
                rig.Head = head.transform;
                rig.Holder = holder.transform;
                rig.Boom = boom.transform;
                rig.Legs = Enumerable.Range(0, 3).Select(i =>
                {
                    var outward = TripodGait.Dir(i * 120f);
                    var leg = Child(root.transform, "Leg" + i, TripodGait.Crown + outward * TripodGait.HingeRadius);
                    leg.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
                    return leg.transform;
                }).ToArray();
                foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.transform).ToArray())
                {
                    string n = part.name;
                    foreach (var prefix in new[] { "Body", "Accent", "Eye" })
                        if (n.StartsWith(prefix)) { n = n.Substring(prefix.Length); break; }
                    Transform to = null;
                    if (n.StartsWith("Leg") || n.StartsWith("Foot"))
                    {
                        // the leg under the nearest hinge (the import mirrors the model's X: not by its number)
                        var c = part.GetComponent<Renderer>().bounds.center;
                        to = rig.Legs.OrderBy(l => new Vector2(l.position.x - c.x, l.position.z - c.z).sqrMagnitude).First();
                    }
                    if (n.StartsWith("Crown") || n.StartsWith("Column")) to = head.transform;
                    else if (n.StartsWith("Holder")) to = holder.transform;
                    else if (n.StartsWith("Boom") || n.StartsWith("Mic") || n.StartsWith("Pop")) to = boom.transform;
                    if (to != null) part.SetParent(to, true);
                }
                return go;
            });
            Robot(RobotKind.Drone, RobotPrefabs + "/RobotDrone.prefab", () => MobileRobot("RobotDrone", "robot_drone", "DroneBody", 0.45f, new Vector3(0, -0.1f, 0.25f), ripple, (s, t, anim) =>
            {
                anim.Lean = 14f;
                s.ViewDistance = 11f; s.ViewAngle = 120f; s.EyePitch = 35f; s.HearingMultiplier = 0.5f; // looks down-forward
                t.HoverHeight = 2.1f; t.AlarmOnDetect = true;
                t.AttacksPerCharge = 1; t.RechargeTime = 10f; // one net: thrown, the alarm, off to a charging dock for a new one
                t.PatrolSpeed = 2.6f; t.InvestigateSpeed = 3.6f; t.ChaseSpeed = 4.7f; t.AttackRange = 1.4f;
            }));
            Robot(RobotKind.Thumper, RobotPrefabs + "/RobotThumper.prefab", () => MobileRobot("RobotThumper", "robot_thumper", "ThumperBody", 0.7f, new Vector3(0, 0.3f, 0.8f), ripple, (s, t, anim) =>
            {
                s.HasEyes = false; s.HearingMultiplier = 0f; // deaf; it listens with its feet
                s.SeismicRange = 10f; s.SeismicSpeed = 0.8f;
                t.CanUseStairs = false; // tracks
                t.PatrolSpeed = 1.2f; t.InvestigateSpeed = 2.2f; t.ChaseSpeed = 3f; t.AttackRange = 1.9f;
                t.SuspicionDecay = 0.12f; // waves come seconds apart: it keeps what it felt between them
            }));
            Robot(RobotKind.Sorter, RobotPrefabs + "/RobotSorter.prefab", () => MobileRobot("RobotSorter", "robot_sorter", "SorterBody", 0.35f, new Vector3(0, 1.25f, 0.3f), ripple, (s, t, anim) =>
            {
                s.ColorSorter = true; s.ViewDistance = 16f; s.ViewAngle = 160f; s.DetectionSpeed = 0.9f; s.HearingMultiplier = 0.3f;
                t.PatrolSpeed = 1.7f; t.InvestigateSpeed = 2.6f; t.ChaseSpeed = 4.2f;
            }));
            Robot(RobotKind.Worker, RobotPrefabs + "/RobotWorker.prefab", () =>
            {
                // a little truck (Tools/Blender/worker_truck.py): a cab in front, an open bed behind, an arm on a post between
                // them; until the truck's model is exported the old worker stands in (and has no arm)
                bool truck = HasModel("worker_truck") && HasModel("worker_arm");
                var go = MobileRobot("RobotWorker", truck ? "worker_truck" : "robot_worker", "WorkerBody", 0.45f,
                    truck ? new Vector3(0, 0.56f, CargoMotion.CabFront - 0.07f) : new Vector3(0, 0.5f, 0.4f), ripple, (s, t, anim) =>
                {
                    s.ViewDistance = 10f; s.ViewAngle = 90f; s.DetectionSpeed = 0.5f; s.HearingMultiplier = 0f; // eyes only: no sound sensors
                    t.CanAttack = false;    // harmless, but a snitch
                    t.AlarmRadius = 40f;
                    t.CanUseStairs = false; // wheels
                    t.PatrolSpeed = 1.6f; t.InvestigateSpeed = 1.8f; t.ChaseSpeed = 1.8f;
                    t.CargoChance = 0.6f;   // carries loot in its bed: walk up and take it — it finds out at the storage
                    t.MovesLoot = true;     // its arm puts loot lying about into its bed and leaves it elsewhere
                });
                var rc = go.GetComponent<RobotController>();
                var anim = go.GetComponent<RobotAnimator>();
                // under the animated body: it leans and sags with it (the poses are the robot's own: the body sits at its origin)
                var arm = new GameObject("Arm");
                arm.transform.SetParent(anim.Model != null ? anim.Model : go.transform, false);
                if (truck)
                {
                    // The arm (Tools/Blender/worker_truck.py arm): modelled straight up from the shoulder — the upper link,
                    // the fore link on top of it, the gripper at the wrist with its fingers down. Each on a pivot at its
                    // joint; RobotAnimator poses them (CargoMotion).
                    var model = Model("worker_arm");
                    model.name = "ArmModel";
                    model.transform.SetParent(arm.transform, false);
                    Paint(model, "WorkerBody", "RobotAccent", "SensorGlow");
                    foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    var elbow = CargoMotion.Shoulder + Vector3.up * CargoMotion.UpperLength;
                    var wrist = elbow + Vector3.up * CargoMotion.ForeLength;
                    var upper = Child(arm.transform, "ArmUpperPivot", CargoMotion.Shoulder);
                    var fore = Child(arm.transform, "ArmForePivot", elbow);
                    var hand = Child(arm.transform, "ArmHandPivot", wrist);
                    Find(model, "AccentArmUpper").SetParent(upper.transform, true);
                    Find(model, "BodyArmFore").SetParent(fore.transform, true);
                    Find(model, "AccentArmHand").SetParent(hand.transform, true);
                    var fingers = new[] { Find(model, "BodyArmFingerL"), Find(model, "BodyArmFingerR") };
                    // (each finger on its own pivot at its place by the wrist: it slides to the middle to close)
                    anim.ArmFingers = fingers.Select((f, i) =>
                    {
                        var b = f.GetComponent<Renderer>().bounds;
                        var p = Child(hand.transform, "ArmFinger" + i, new Vector3(b.center.x, 0f, b.center.z - wrist.z));
                        f.SetParent(p.transform, true);
                        return p.transform;
                    }).ToArray();
                    anim.ArmUpper = upper.transform;
                    anim.ArmFore = fore.transform;
                    anim.ArmHand = hand.transform;
                    rc.Status.Dark = rc.Status.Dark.Concat(Parts(model, "Eye")).ToArray(); // the arm's lamps: no sense of its own
                }
                // what it carries: in the bed, in the gripper on the way there and back (RobotAnimator)
                var cargo = Child(arm.transform, "Cargo", truck ? CargoMotion.BedSpot : new Vector3(0f, 1.4f, 0.15f));
                rc.CargoMesh = cargo.AddComponent<MeshFilter>();
                rc.CargoRenderer = cargo.AddComponent<MeshRenderer>();
                rc.CargoRenderer.enabled = false;
                rc.CargoVisuals = visuals;
                return go;
            });
            Robot(RobotKind.Sweeper, RobotPrefabs + "/RobotSweeper.prefab", () =>
            {
                var go = MobileRobot("RobotSweeper", "robot_sweeper", "SweeperBody", 0.4f, new Vector3(0, 0.5f, 0.35f), ripple, (s, t, anim) =>
                {
                    s.HasEyes = false; s.HearingMultiplier = 0f; // blind and deaf: only the floor lidar
                    s.LidarRange = 6f; s.LidarHeight = 0.22f; s.LidarTurnSpeed = 140f; s.LidarRate = 15f;
                    t.CanUseStairs = false; // wheels
                    t.PatrolSpeed = 1.4f; t.InvestigateSpeed = 2.2f; t.ChaseSpeed = 3.1f; t.AttackRange = 1.3f;
                    // (no puddles: those are the polluter's — RobotKind.Polluter)
                });
                var rc = go.GetComponent<RobotController>();
                var lidar = go.AddComponent<RobotLidar>();
                lidar.Robot = rc;
                lidar.Head = Find(go, "AccentLidar");
                lidar.Line = Beam(go, "LidarBeam", 0.025f);
                rc.Lidar = lidar;
                return go;
            });
            var gooPatch = BuildPatch("GooPuddle", Stealth.Player.HazardKind.Goo);
            BuildDangerRobots(Robot, ripple, gooPatch, BuildPatch("SmokeCloud", Stealth.Player.HazardKind.Smoke), BuildPatch("GasCloud", Stealth.Player.HazardKind.Gas));
            Robot(RobotKind.Turret, RobotPrefabs + "/RobotTurret.prefab", () => Device<SentryTurret>("RobotTurret", "robot_turret", "TurretBody", false, false, (root, t) =>
            {
                t.Profile = Profile<TurretProfile>("RobotTurret", p => p.ForgetRate = 0.6f);
                t.Sight = Beam(root, "Sight", 0.025f);
                t.Head = Find(root, "AccentHead" + RobotAnimator.PivotSuffix);
                t.Point.localPosition = new Vector3(0, 1.35f, 0);
            }));
            // a sheet of the spider's web, the unit square along +Z and up +Y (stretched to each sheet), threads as geometry in
            // three variants (Web0..2, Tools/Blender/web.py sheet); SpiderBot shows one variant a sheet; no collider, no shadow
            var strand = Prefab(RobotPrefabs + "/SpiderStrand.prefab", () =>
            {
                var go = new GameObject("SpiderStrand");
                var model = Model("web_sheet");
                model.transform.SetParent(go.transform, false);
                var mat = WebMaterial();
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                return go;
            });
            Robot(RobotKind.Spider, RobotPrefabs + "/RobotSpider.prefab", () => Device<SpiderBot>("RobotSpider", "robot_spider", "SpiderBody", true, true, (root, s) =>
            {
                s.Profile = Profile<SpiderProfile>("RobotSpider");
                s.Strand = strand;
            }));
            Robot(RobotKind.Vacuum, RobotPrefabs + "/RobotVacuum.prefab", () => Device<CeilingVacuum>("RobotVacuum", "robot_vacuum", "VacuumBody", true, true, (root, v) =>
            {
                v.Profile = Profile<VacuumProfile>("RobotVacuum", p => p.ForgetRate = 0.6f);
                v.FanARenderer = LaserFan(root, "LaserFanA");
                v.FanBRenderer = LaserFan(root, "LaserFanB");
                v.FanA = v.FanARenderer.transform;
                v.FanB = v.FanBRenderer.transform;
            }));
            Robot(RobotKind.Lidar, SensorPrefabs + "/SensorLidar.prefab", () => Device<LidarScanner>("SensorLidar", "sensor_lidar", "TurretBody", false, false, (root, l) =>
            {
                l.Profile = Profile<LidarProfile>("SensorLidar", p => p.ForgetRate = 0.6f);
                l.Line = Beam(root, "LidarBeam", 0.02f);
                l.Head = Find(root, "AccentHead" + RobotAnimator.PivotSuffix);
            }));
            Robot(RobotKind.MotionSensor, SensorPrefabs + "/SensorMotion.prefab", () => Device<MotionSensor>("SensorMotion", "sensor_pir", "RobotBody", false, false, (root, m) =>
            {
                m.Profile = Profile<MotionSensorProfile>("SensorMotion", p => p.ForgetRate = 1f); // forgets twice as fast as the base
                Object.DestroyImmediate(root.GetComponent<BoxCollider>()); // on the wall, nothing to bump into
            }));
            Robot(RobotKind.PressurePlate, SensorPrefabs + "/SensorPlate.prefab", () => Device<PressurePlate>("SensorPlate", "sensor_plate", "LaserPost", false, false, (root, p) =>
            {
                p.Profile = Profile<PressurePlateProfile>("SensorPlate", c => { c.ForgetRate = 0.4f; c.HalfSize = 0.55f; });
                Object.DestroyImmediate(root.GetComponent<BoxCollider>()); // flush with the floor
                // A steel slab with a glowing border in the status colour and a small pool of light: seen by anyone who
                // watches where they walk (it lies in a doorway — jump over it or hack it).
                p.Status.Light.range = 1.4f;
                p.Status.Light.intensity = 0.8f;
                foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }));
            Robot(RobotKind.Camera, SensorPrefabs + "/SecurityCamera.prefab", BuildSecurityCamera);
            return a;
        }

        // ------------------------------------------------------------------ player and items

        static GameObject BuildWorldItem(ItemVisuals visuals)
        {
            var root = new GameObject("WorldItem");
            root.AddComponent<NetworkObject>();
            var mf = root.AddComponent<MeshFilter>();
            var mr = root.AddComponent<MeshRenderer>();
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            // real items (the shovel) fall: a solid box and a body, dynamic on the server only (WorldItem.ApplyPhysics);
            // the server's NetworkTransform shows where it landed on the clients
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.mass = 2f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var solid = Child(root.transform, "Solid").AddComponent<BoxCollider>();
            solid.enabled = false;
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;
            mf.sharedMesh = visuals.Meshes[0];
            mr.sharedMaterial = visuals.ColorMaterials[0];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // (loot casts none: WorldItem.NoShadows)
            var item = root.AddComponent<WorldItem>();
            root.AddComponent<WorldItemNet>();
            item.Visuals = visuals;
            // the lure speaker's music (WorldItem plays it while the speaker is on)
            var music = Child(root.transform, "Music").AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 1f;
            music.rolloffMode = AudioRolloffMode.Linear;
            music.minDistance = 2f;
            music.maxDistance = 28f;
            music.dopplerLevel = 0f;
            item.Music = music;
            item.MeshFilter = mf;
            item.Renderer = mr;
            item.Collider = col;
            item.Body = body;
            item.Solid = solid;
            return root;
        }

        static GameObject BuildPlayer()
        {
            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.height = PlayerController.StandHeight;
            // as slim as the person drawn (shoulders ~0.5 m): a player stands right up against a crate, a desk or a wall
            cc.radius = PlayerController.BodyRadius;
            cc.center = new Vector3(0, PlayerController.StandHeight / 2f, 0);
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.025f;
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;

            var model = Model("player");
            model.transform.SetParent(root.transform, false);
            Paint(model, "PlayerBody", "PlayerAccent", "PlayerGlasses");

            // Head pivot at the neck: teammates see where this player is looking.
            var headPivot = Child(model.transform, "HeadPivot", new Vector3(0, 1.3f, 0));
            foreach (var part in model.GetComponentsInChildren<Transform>(true).Where(t => t.name == "AccentHead" || t.name == "EyeGlasses").ToArray())
                part.SetParent(headPivot.transform, true);

            var head = Child(root.transform, "Head", new Vector3(0, 1.6f, 0));
            var cam = head.AddComponent<Camera>();
            ConfigureCamera(cam);
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 75f;
            cam.enabled = false;
            var listener = head.AddComponent<AudioListener>();
            listener.enabled = false;
            // the flashlight's beam from the head (on only while a charged flashlight in the hand is switched on);
            // robots see a player in it (LightSource), like in any lamp's light
            // the hand holding the flashlight in the view (Tools/Blender/poi.py view_flashlight; only its owner sees it)
            Mat("Player", "ViewSleeve", new Color(0.16f, 0.17f, 0.19f), smoothness: 0.2f);
            var view = Model("view_flashlight");
            view.name = "ViewFlashlight";
            view.transform.SetParent(head.transform, false);
            view.transform.localPosition = new Vector3(0.16f, -0.2f, 0.3f);
            view.transform.localRotation = Quaternion.Euler(-4f, -6f, 0f);
            view.transform.localScale = new Vector3(-1f, 1f, 1f); // the import mirrors Blender's X: mirrored back it is the right hand
            foreach (var r in view.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                r.sharedMaterial = M(n.StartsWith("AccentSleeve") ? "ViewSleeve" : n.StartsWith("AccentTorch") ? "FlashlightBody"
                    : n.StartsWith("AccentHead") ? "FlashlightMetal" : n.StartsWith("AccentLens") ? "FlashlightLens" : "PlayerAccent");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            view.SetActive(false);
            // the shelter map held open in front of the face (Tools/Blender/apartments.py held_map): the owner sees it in
            // the view, the others see it in front of the player — a thing in the world, not UI
            MapMaterials();
            var held = Model("held_map");
            held.name = "HeldMap";
            held.transform.SetParent(head.transform, false);
            held.transform.localPosition = HeldGripRules.MapFromEyes;
            foreach (var r in held.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                r.sharedMaterial = M(n.StartsWith("AccentSleeve") ? "ViewSleeve" : n.StartsWith("AccentHand") ? "PlayerAccent"
                    : n.StartsWith("Trim") ? "MapInk" : "MapPaper");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            held.SetActive(false);
            // anything else held in the hand (PlayerController.HeldThing): its mesh or model, sized to the hand, low right in the view
            // where the flashlight's hand is: the fist's grip on the anchor, pointing ahead (+Z)
            var holder = Child(head.transform, "HeldAnchor", HeldGripRules.AnchorFromEyes);
            holder.transform.localRotation = HeldGripRules.AnchorTurn;
            var thing = Child(holder.transform, "HeldThing", Vector3.zero);
            var thingMesh = thing.AddComponent<MeshFilter>();
            var thingRenderer = thing.AddComponent<MeshRenderer>();
            thingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            thingRenderer.receiveShadows = false;
            // the right hand closed round it (Tools/Blender/poi.py view_grip; only its owner sees it)
            var grip = Model("view_grip");
            grip.name = "HeldHand";
            grip.transform.SetParent(holder.transform, false);
            grip.transform.localScale = new Vector3(-1f, 1f, 1f);
            foreach (var r in grip.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = M(r.gameObject.name.StartsWith("AccentSleeve") ? "ViewSleeve" : "PlayerAccent");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            grip.SetActive(false);
            holder.SetActive(false);
            // the beam from the flashlight's lens in the view
            var beam = Lamp(head.transform, "Flashlight", new Vector3(0.15f, -0.19f, 0.48f), Quaternion.identity, LightType.Spot,
                new Color(1f, 0.93f, 0.8f), 8f, 18f, LightShadows.Soft);
            beam.spotAngle = 55f;
            beam.innerSpotAngle = 16f; // (a soft beam: a bright middle, fading out to its edge — no hard-edged disc on a wall)
            beam.enabled = false;
            beam.cullingMask = ~(1 << PlayerController.OwnBodyLayer); // no shadows of its owner's own body in the beam from his head
            // a faint light round the eyes, only for the player's own view and only where the style asks (StyleWorld.EyeGlow):
            // no shadows, no LightSource — robots do not see by it
            // (behind the eyes: what is in the hand, a span from the camera, is not burnt out by it)
            var eyeGlow = Child(head.transform, "EyeGlow", new Vector3(0f, 0.1f, -0.6f)).AddComponent<Light>();
            eyeGlow.type = LightType.Point;
            eyeGlow.color = new Color(0.92f, 0.96f, 1f);
            eyeGlow.intensity = 0.09f;
            eyeGlow.range = 3.2f;
            eyeGlow.shadows = LightShadows.None;
            eyeGlow.enabled = false;

            var motor = root.AddComponent<PlayerMotor>();
            root.AddComponent<PlayerInventory>();
            var pc = root.AddComponent<PlayerController>();
            root.AddComponent<PlayerNet>();
            root.AddComponent<InventoryNet>();
            pc.Motor = motor;
            pc.Head = head.transform;
            pc.Camera = cam;
            pc.Listener = listener;
            pc.Flashlight = beam;
            pc.EyeGlow = eyeGlow;
            pc.ViewFlashlight = view;
            pc.HeldMap = held;
            pc.HeldThing = thingMesh;
            pc.HeldHand = grip;
            pc.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            pc.Grips = AssetDatabase.LoadAssetAtPath<HeldGrips>(HeldGripBaker.Path);     // (baked apart: Stealth → Bake Held Grips)
            pc.Model = model.transform;
            pc.HeadPivot = headPivot.transform;
            pc.BodyRenderers = model.GetComponentsInChildren<Renderer>(true);
            pc.Voice = AddVoice(root.transform);
            pc.Voice.Owner = pc;
            AddHeldViews(root);
            return root;
        }

        // ------------------------------------------------------------------ robots

        static GameObject NetworkedRoot(string name, bool moves, bool fullRotation)
        {
            var root = new GameObject(name);
            root.AddComponent<NetworkObject>();
            if (!moves) return root;
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            nt.SyncRotAngleX = fullRotation;
            nt.SyncRotAngleZ = fullRotation;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            return root;
        }

        /// <summary>
        /// Status light of a robot / device: a small spot with shadows (pitched <paramref name="pitch"/>° down from the robot's
        /// forward) — walls and slabs keep it in the room, it never glows through a floor.
        /// </summary>
        static Light StatusLight(Transform parent, Vector3 position, float range, float intensity, float pitch)
        {
            var go = Child(parent, "StatusLight", position);
            go.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 130f;
            light.innerSpotAngle = 60f;
            light.range = range;
            light.intensity = intensity;
            ShadowedLight(light, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow);
            return light;
        }

        /// <summary>Legs cut at the knee (AccentLeg{n}Upper / Lower) walk by inverse kinematics.</summary>
        static void WalkingLegs(GameObject root, GameObject model)
        {
            var legs = root.AddComponent<ProceduralLegs>();
            if (!ProceduralLegs.Bake(root.transform, model.transform, legs)) Object.DestroyImmediate(legs);
        }

        /// <summary>Navmesh robot: NetworkObject + server NetworkTransform + NavMeshAgent + RobotController + animator.</summary>
        /// <summary>
        /// The arm a carrier drags a body with (RobotAnimator.HoldAnkle): the model's parts *ArmUpper and *ArmFore go onto
        /// pivots at the shoulder and the elbow. The joints are given in the model's space as the model the game shows has
        /// them (Unity: x = -Blender x, y = Blender z, z = -Blender y) — the style's version for a robot that has one, whose
        /// meshes take the base model's place on the same parts. Returns <paramref name="root"/>.
        /// </summary>
        static GameObject DragArm(GameObject root, Vector3 shoulder, Vector3 elbow, Vector3 hand)
        {
            var anim = root.GetComponent<RobotAnimator>();
            var model = anim.Model;
            var upper = Child(model, "DragUpperPivot", shoulder).transform;
            var fore = Child(model, "DragForePivot", elbow).transform;
            int moved = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name is "BodyArmUpper" or "AccentArmUpper") { t.SetParent(upper, true); moved++; }
                else if (t.name is "BodyArmFore" or "AccentArmFore") { t.SetParent(fore, true); moved++; }
            }
            if (moved == 0) Debug.LogError($"[Builder] {root.name}: the model has no *ArmUpper / *ArmFore parts to drag a body with");
            anim.DragUpper = upper;
            anim.DragFore = fore;
            anim.DragShoulder = shoulder;
            anim.DragElbow = elbow;
            anim.DragHand = hand;
            return root;
        }

        static GameObject MobileRobot(string name, string file, string bodyMat, float radius, Vector3 eyePos, RadioRipple ripple,
            Action<RobotSenses, RobotTraits, AnimationSettings> config)
        {
            var root = NetworkedRoot(name, true, false);
            var model = Model(file);
            model.transform.SetParent(root.transform, false);
            Paint(model, bodyMat, "RobotAccent", "SensorGlow");
            var b = LocalBounds(root);
            RobotAnimator.BakePivots(model.transform);
            WalkingLegs(root, model);

            var col = root.AddComponent<CapsuleCollider>();
            col.height = Mathf.Max(b.size.y, radius * 2f);
            col.radius = radius;
            col.center = new Vector3(0, b.center.y, 0);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = radius;
            agent.height = Mathf.Max(0.5f, b.size.y);
            agent.angularSpeed = 360f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 0.4f;
            agent.autoBraking = true;

            var eye = Child(root.transform, "EyePoint", eyePos);
            var anim = root.AddComponent<RobotAnimator>();
            anim.Model = model.transform;
            var rc = root.AddComponent<RobotController>();
            root.AddComponent<DetectorNet>();
            rc.Point = eye.transform;
            rc.Eye = eye.transform;
            rc.Status.Renderers = Parts(model, "Eye");
            rc.Status.Light = StatusLight(root.transform, eyePos + new Vector3(0, 0.05f, 0.15f), 3.5f, 2.5f, 35f);
            rc.RadioRipplePrefab = ripple;
            rc.StompRipplePrefab = s_StompRipple;
            // All the numbers live in a profile next to the prefab (tuned by hand, never overwritten).
            rc.Profile = Profile<RobotProfile>(name, p => config(p.Senses, p.Traits, p.Animation));
            BuildSensorRig(root, model, rc, bodyMat, eyePos, radius);
            AddLoop(root, MotorFor(name, rc.Profile.Traits.HoverHeight > 0f), name == "RobotWorker" ? 1.3f : name == "RobotSorter" ? 1.2f : 1f);
            // what glows says what it senses: the eye mount's lens (blue: it sees), the body's own lamps (yellow: it hears),
            // never the nose or the ground probes (StatusLights, SecurityPalette.Glow)
            bool InMount(Renderer r, string mount)
            {
                for (var t = r.transform; t != null && t != model.transform; t = t.parent) if (t.name.StartsWith(mount)) return true;
                return false;
            }
            var glowing = Parts(model, "Eye");
            rc.Status.Renderers = glowing.Where(r => InMount(r, "SensorEye")).ToArray();
            rc.Status.Ears = glowing.Where(r => !InMount(r, "Sensor")).ToArray();
            rc.Status.Dark = glowing.Where(r => InMount(r, "Sensor") && !InMount(r, "SensorEye")).ToArray();
            return root;
        }

        /// <summary>Every kind of robot hums in its own way: joints of the legged ones, tracks, brush, turbine, rotor, wheels.</summary>
        static AudioClip MotorFor(string name, bool hover) => hover ? s_Bank.DroneRotor : name switch
        {
            "RobotGuard" => s_Bank.MotorServo,
            "RobotThumper" or "RobotWorker" => s_Bank.MotorTracks,
            "RobotSweeper" => s_Bank.MotorBrush,
            _ => s_Bank.RobotMotor,
        };

        /// <summary>
        /// Every kind of sensor mount on the model (camera eye, two microphones, two ground probes);
        /// <see cref="SensorRig"/> keeps only those the robot's senses use.
        /// </summary>
        static void BuildSensorRig(GameObject root, GameObject model, RobotController rc, string bodyMat, Vector3 eye, float radius)
        {
            var rig = root.AddComponent<SensorRig>();
            rig.Robot = rc;
            rig.Model = model.transform; // in the game the mounts seat themselves on the body of the current style
            // Mounted where each robot's design expects them (the bestiary contracts) at their modelled size, painted like
            // the robot itself: its body colour, its accent, its lenses.
            float side = Mathf.Max(0.2f, radius * 0.75f);
            GameObject Mount(string file, string name, Vector3 position, Quaternion rotation)
            {
                var go = Model(file);
                go.name = name;
                go.transform.SetParent(model.transform, false);
                go.transform.localPosition = position;
                go.transform.localRotation = rotation;
                go.transform.localScale = Vector3.one;
                Paint(go, bodyMat, "RobotAccent", "SensorGlow");
                return go;
            }
            rig.Eyes = new[] { Mount("attach_eye", "SensorEye", eye + new Vector3(0, 0, 0.08f), Quaternion.Euler(rc.Profile.Senses.EyePitch, 0, 0)) };
            // no microphone stalks: from behind the two of them read as an odd pair of discs on the robot's back (playtest);
            // what a robot hears is in its description (RobotInfo)
            rig.Microphones = new GameObject[0];
            rig.GroundProbes = new[]
            {
                Mount("attach_seismic", "SensorGroundL", new Vector3(-side, 0, radius + 0.1f), Quaternion.identity),
                Mount("attach_seismic", "SensorGroundR", new Vector3(side, 0, radius + 0.1f), Quaternion.identity),
            };
        }

        /// <summary>Robot / device with its own movement script (<see cref="SecurityDevice"/>).</summary>
        static GameObject Device<T>(string name, string file, string bodyMat, bool moves, bool fullRotation, Action<GameObject, T> config) where T : SecurityDevice
        {
            var root = NetworkedRoot(name, moves, fullRotation);
            var model = Model(file);
            model.transform.SetParent(root.transform, false);
            Paint(model, bodyMat, "RobotAccent", "SensorGlow");
            var b = LocalBounds(root);
            RobotAnimator.BakePivots(model.transform);
            WalkingLegs(root, model);
            var col = root.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size;

            var eye = Child(root.transform, "EyePoint", b.center);
            root.AddComponent<RobotAnimator>().Model = model.transform;
            var device = root.AddComponent<T>();
            root.AddComponent<DetectorNet>();
            device.Point = eye.transform;
            device.Status.Renderers = Parts(model, "Eye");
            device.Status.Light = StatusLight(root.transform, b.center + Vector3.up * (b.extents.y + 0.1f), 3f, 2f, 90f);
            config(root, device);
            return root;
        }

        const string LaserFanMeshPath = Root + "/Art/Models/FX/LaserHalfFan.asset";

        /// <summary>
        /// Half of a laser fan: a right triangle with the apex at the origin, straight down 1 m and out 1 m along +X on the
        /// floor (scaled to the room each frame), drawn double-sided with the additive laser sheet material.
        /// </summary>
        static MeshRenderer LaserFan(GameObject root, string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(LaserFanMeshPath);
            if (mesh == null)
            {
                EnsureFolder(Root + "/Art/Models/FX");
                mesh = new Mesh { name = "LaserHalfFan" };
                mesh.vertices = new[] { Vector3.zero, new Vector3(0f, -1f, 0f), new Vector3(1f, -1f, 0f) };
                mesh.uv = new[] { new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
                mesh.triangles = new[] { 0, 2, 1 };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, LaserFanMeshPath);
            }
            var go = Child(root.transform, name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = M("LaserSheet");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        static LineRenderer Beam(GameObject root, string name, float width)
        {
            var lr = Child(root.transform, name).AddComponent<LineRenderer>();
            lr.sharedMaterial = M("Laser");
            lr.widthMultiplier = width;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.enabled = false;
            return lr;
        }

        static GameObject BuildSecurityCamera()
        {
            var root = NetworkedRoot("SecurityCamera", false, false);
            var model = Model("security_camera");
            model.transform.SetParent(root.transform, false);
            Paint(model, "RobotAccent", "RobotBody", "SensorGlow");
            // Only the head turns: the wall plate stays, the arm and housing swivel at the bracket.
            var pivot = Child(root.transform, "Pivot", new Vector3(0f, 0f, -0.24f));
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.transform).ToArray())
                if (part.name.StartsWith("Accent") || part.name.StartsWith("Eye")) part.SetParent(pivot.transform, true);

            var spotGo = Child(pivot.transform, "Spot", new Vector3(0, -0.02f, 0.49f));
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            ShadowedLight(spot, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium);

            var sc = root.AddComponent<SecurityCamera>();
            root.AddComponent<DetectorNet>();
            sc.Point = spotGo.transform;
            sc.Pivot = pivot.transform;
            sc.Spot = spot;
            sc.Profile = Profile<CameraProfile>("SecurityCamera", p => p.AlarmRadius = 35f);
            sc.Status.Renderers = Parts(model, "Eye");
            sc.Status.Emission = 3f;
            return root;
        }

        static GameObject BuildLaser()
        {
            var root = NetworkedRoot("LaserGate", false, false);
            Transform Emitter(string n, float yaw)
            {
                var holder = Child(root.transform, n);
                var model = Model("laser_emitter");
                model.transform.SetParent(holder.transform, false);
                model.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                Paint(model, "LaserPost", "LaserPost", "Laser");
                return holder.transform;
            }
            var gate = root.AddComponent<LaserGate>();
            gate.Profile = Profile<LaserGateProfile>("LaserGate");
            root.AddComponent<LaserGateNet>();
            AddLoop(root, s_Bank.LaserHum);
            gate.EmitterA = Emitter("EmitterA", 90f);
            gate.EmitterB = Emitter("EmitterB", -90f);
            gate.Beams = Enumerable.Range(0, 3)
                .Select(i => Cube(root.transform, $"Beam{i}", new Vector3(0, 1f, 0), new Vector3(1.8f, LaserGate.BeamThickness, LaserGate.BeamThickness), M("LaserCore"), false).transform)
                .ToArray();
            // a beam of light, not a painted rod: two crossed sheets of soft glow along each core (children of the beam:
            // they stretch with it — the gate scales its length — and hide with it), 13 cm across
            foreach (var beam in gate.Beams)
                for (int k = 0; k < 2; k++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = k == 0 ? "GlowUp" : "GlowFlat";
                    q.transform.SetParent(beam, false);
                    q.transform.localRotation = Quaternion.Euler(k * 90f, 0f, 0f);
                    q.transform.localScale = new Vector3(1f, 0.13f / LaserGate.BeamThickness, 1f);
                    var r = q.GetComponent<MeshRenderer>();
                    r.sharedMaterial = M("LaserGlow");
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            return root;
        }

        /// <summary>Where the battery sits on the guard's body: the middle of its back (the pack's origin is its mounting face's centre).</summary>
        static readonly Vector3 GuardBatteryAt = new(0f, 1.33f, -0.215f);

        static RadioRipple s_StompRipple;

        /// <summary>The floor wave of a seismic stomp: a wide ring running out along the floor (radius set per robot).</summary>
        static GameObject BuildStompRipple()
        {
            var go = BuildRadioRipple();
            go.name = "StompRipple";
            var lr = go.GetComponent<LineRenderer>();
            lr.sharedMaterial = M("Stomp");
            lr.positionCount = 64;
            var r = go.GetComponent<RadioRipple>();
            r.Duration = 1.1f;
            r.StartRadius = 0.6f;
            r.EndRadius = 10f;
            r.Height = 0.04f;
            r.Width = 0.14f;
            return go;
        }

        static GameObject BuildRadioRipple()
        {
            var go = new GameObject("RadioRipple");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = M("Radio");
            lr.loop = true;
            lr.positionCount = 32;
            lr.widthMultiplier = 0.04f;
            lr.useWorldSpace = false;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<RadioRipple>();
            return go;
        }
    }
}
