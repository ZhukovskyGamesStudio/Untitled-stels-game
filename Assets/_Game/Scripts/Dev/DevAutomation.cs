using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// Command line helpers for quick testing of builds:
    ///   -host-local / -join-local 127.0.0.1     start a local (UDP) host / client
    ///   -autotest &lt;scenario&gt; -shotdir dir      run a scripted scenario, log [AUTOTEST] lines, save screenshots
    ///   -autotest-linger                        keep running 45 s after the scenario (host waiting for clients)
    ///   -autotest-sound / -autotest-front       autotests are muted and stay behind other windows unless asked
    /// </summary>
    public partial class DevAutomation : MonoBehaviour
    {
        string m_Name;
        string m_ShotDir;
        int m_ShotIndex;
        readonly Dictionary<string, Func<IEnumerator>> m_Scenarios = new();

        static string Arg(string key)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, key);
            if (i < 0) return null;
            return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "";
        }

        void Awake()
        {
            m_Scenarios["full"] = FullScenario;
            m_Scenarios["client"] = FullScenario;
            m_Scenarios["coop"] = CoopScenario;
            m_Scenarios["move"] = MoveScenario;
            RegisterExtraScenarios();
            // Silent from the very first frame (the developer keeps working while autotests run).
            if (Arg("-autotest") != null) DevFlags.AutotestCheats = true; // (its scenarios turn on invulnerability, kill robots… in any build)
            if (Arg("-autotest") != null) DevFlags.SkipPicking = true; // the autopilot does not pick a look
            if (Arg("-autotest") != null) DevFlags.CampFile = ""; // the autopilot's runs never touch the player's camp
            // (-mysettings: with the developer's own saved settings — texture size, smoothing — as they play; 2026-11-30, the
            // spikes seen only in hand play. Nothing is saved over them all the same: scenarios change settings in place)
            if (Arg("-autotest") != null && Arg("-mysettings") != null)
            {
                GameSettings.EnsureLoaded();
                DevFlags.DefaultSettings = true; // (loaded first: the saved values are in, and nothing writes over them)
            }
            else if (Arg("-autotest") != null)
            {
                // (…and plays with the default settings: the developer's own — texture size, smoothing, field of view — changed
                // its pictures from one day to the next)
                DevFlags.DefaultSettings = true;
                GameSettings.Load();
            }
            if (Arg("-autotest") != null && Arg("-autotest-sound") == null)
            {
                DevFlags.Mute = true;
                AudioListener.volume = 0f;
            }
            StartLivePerf(); // (a development build played by hand: its long frames to the log)
        }

        partial void RegisterExtraScenarios();

        IEnumerator Start()
        {
            if (int.TryParse(Arg("-seed"), out var seed)) DevFlags.ForcedSeed = seed;
            DevFlags.Peaceful = Arg("-peaceful") != null;
            if (int.TryParse(Arg("-level"), out var level)) DevFlags.ForcedLevel = level;
            if (int.TryParse(Arg("-shapeskip"), out int shapeSkip)) DevFlags.ShapeSkip = shapeSkip;
            DevFlags.NoStreaming = Arg("-nostream") != null;
            DevFlags.PointLamps = Arg("-pointlamps") != null;
            DevFlags.NoShadowProxies = Arg("-noshadowproxies") != null;
            DevFlags.NoShadowCache = Arg("-noshadowcache") != null;
            DevFlags.MergeZTest = int.TryParse(Arg("-mergeztest"), out int zt) ? zt : 0;
            if ((Arg("-perfoff") ?? "").Contains("shadows")) DevFlags.NoLampShadows = true; // (any scenario: the lamps light without shadow maps — the light's own cost)
            // (-perfoff normals: without the features that ask for the depth-normals prepass — what drawing the house a
            // second time costs, the most a deferred path could save; -perfoff feature:<Name> switches one off)
            FeaturesOff(Arg("-perfoff") ?? "");
            DevFlags.SoftShadows = (Arg("-softshadows") ?? "").ToLowerInvariant() switch { "low" => 1, "medium" => 2, "high" => 3, _ => 0 };
            if (float.TryParse(Arg("-shadowbudget"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float budget)) DevFlags.ShadowBudget = budget; // (perf and look scenarios compare the lamps' shadow budgets)
            m_Name = Arg("-autotest");
            // Scenarios start right in a house; the sewer scenario starts a run the normal way, in the sewer.
            DevFlags.StartInHouse = m_Name != null && m_Name != "sewer" && m_Name != "camp";
            if (m_Name != null)
            {
                m_ShotDir = Arg("-shotdir") ?? Path.Combine(Application.persistentDataPath, "shots");
                Directory.CreateDirectory(m_ShotDir);
            }
            yield return new WaitForSeconds(0.5f);
            while (Boot.Root == null) yield return null; // (the game's content in: the menu, the session, the prefabs)
            if (m_Name == "menu")
            {
                yield return new WaitForSeconds(0.5f);
                yield return Shot("main_menu");
                // The friends list as it looks when friends are playing (Steam is off in autotests).
                DevFlags.FriendLobbiesOverride = new[]
                {
                    new FriendLobby { LobbyId = 1, FriendName = "Саша", Players = 2, MaxPlayers = 4, Compatible = true },
                    new FriendLobby { LobbyId = 2, FriendName = "Коля", Players = 4, MaxPlayers = 4, Compatible = true },
                    new FriendLobby { LobbyId = 3, FriendName = "Лёша", Players = 1, MaxPlayers = 4, Compatible = false },
                };
                yield return new WaitForSeconds(0.3f);
                yield return Shot("main_menu_friends");
                DevFlags.FriendLobbiesOverride = null;
            }
            if (Arg("-host-local") != null) Session.Launcher.HostLocal();
            var join = Arg("-join-local");
            if (join != null) Session.Launcher.JoinLocal(string.IsNullOrEmpty(join) ? "127.0.0.1" : join);
            if (m_Name == null) yield break;

            float timeout = Time.time + 30f;
            while ((PlayerController.Local == null || (ActiveLevel.Layout == null && SewerLocation.Active == null) || GameManager.Instance == null) && Time.time < timeout)
                yield return null;
            if (PlayerController.Local == null) { Log("FAIL: no local player"); Quit(); yield break; }
            yield return new WaitForSeconds(2f);
            // a house starts with the team in its entry hatch: the checks start standing next to it (the car scenario climbs out itself)
            if (PlayerController.Local.InHatch && m_Name != "sewer" && m_Name != "features")
            {
                PlayerController.Local.UseActions.SetHatch(false);
                yield return new WaitForSeconds(0.4f);
            }

            if (m_Scenarios.TryGetValue(m_Name, out var scenario)) yield return scenario();
            else Log($"FAIL: unknown scenario '{m_Name}'");

            DevFlags.Autopilot = null;
            Log("DONE");
            yield return new WaitForSeconds(Arg("-autotest-linger") != null ? 45f : 1f);
            Quit();
        }

        void Log(string msg) => Debug.Log($"[AUTOTEST {m_Name}] {msg}");

        IEnumerator Shot(string label)
        {
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(m_ShotDir, $"{m_Name}_{++m_ShotIndex:00}_{label}.png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
        }

        static PlayerController Me => PlayerController.Local;

        /// <summary>Holds keys on the real keyboard device for a while (a player driving with W, steering with A/D).</summary>
        static IEnumerator HoldKeys(float seconds, params UnityEngine.InputSystem.Key[] keys)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) yield break;
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var was = settings.backgroundBehavior;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            if (!kb.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(kb);
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));
                yield return null;
            }
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
            settings.backgroundBehavior = was;
        }

        /// <summary>Presses and releases a key on the real keyboard device (what a player's finger does).</summary>
        static IEnumerator PressKey(UnityEngine.InputSystem.Key key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) yield break;
            // the autotest window runs in the background, where the keyboard is switched off: only for this press
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var was = settings.backgroundBehavior;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            if (!kb.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(kb);
            yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
            yield return null;
            yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
            settings.backgroundBehavior = was;
        }

        static void Drive(Vector2 move, bool sprint = false, bool crouch = false, Vector2 look = default) =>
            DevFlags.Autopilot = new PlayerInputState { Move = move, Sprint = sprint, CrouchHeld = crouch, Look = look };

        static void Release() => DevFlags.Autopilot = new PlayerInputState();

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        /// <summary>A standing spot near <paramref name="target"/> on the open side (towards the room centre), facing it.</summary>
        static Pose ViewPoint(Vector3 target, float distance)
        {
            var center = ActiveLevel.Layout.RoomCenterAt(target);
            var dir = Flat(center - target);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            var floorY = Mathf.Floor((target.y + 0.5f) / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight;
            var stand = target + dir.normalized * Mathf.Min(distance, dir.magnitude + 1f);
            stand.y = floorY + 0.05f;
            return new Pose(stand, Quaternion.LookRotation(Flat(target - stand)));
        }

        /// <summary>Stands at <paramref name="at"/> (feet) facing <paramref name="target"/> and looks right at it.</summary>
        void LookFrom(Vector3 at, Vector3 target) =>
            LookAtFrom(new Pose(at, Quaternion.LookRotation(Flat(target - at).sqrMagnitude > 1e-4f ? Flat(target - at) : Vector3.forward)), target);

        /// <summary>Teleports in front of a world point and pitches the camera to look right at it.</summary>
        void LookAtFrom(Pose pose, Vector3 target)
        {
            Me.Placement.TeleportOwner(pose.position, pose.rotation);
            var head = pose.position + Vector3.up * 1.6f;
            var to = target - head;
            Me.Motor.SetPitch(-Mathf.Atan2(to.y, Flat(to).magnitude) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------------ scenarios

        IEnumerator MoveScenario()
        {
            var layout = ActiveLevel.Layout;
            var start = layout.HatchPosition + new Vector3(-3.5f, 0.05f, 1.6f);
            Me.Placement.TeleportOwner(start, Quaternion.LookRotation(Vector3.right));
            Release();
            yield return new WaitForSeconds(0.5f);

            // Acceleration from rest.
            Drive(Vector2.up);
            float t0 = Time.time, t90 = -1f;
            while (Time.time - t0 < 1f)
            {
                if (t90 < 0 && Me.Motor.HorizontalSpeed >= Me.Motor.WalkSpeed * 0.9f) t90 = Time.time - t0;
                yield return null;
            }
            Log($"walk: 90% speed after {t90:0.000}s, speed {Me.Motor.HorizontalSpeed:0.00}");

            // Stop distance.
            var p0 = Me.transform.position;
            Release();
            yield return new WaitForSeconds(0.5f);
            Log($"stop: slid {Vector3.Distance(Flat(p0), Flat(Me.transform.position)):0.000} m");

            // Sprint & crouch.
            Me.Placement.TeleportOwner(start, Quaternion.LookRotation(Vector3.right));
            Drive(Vector2.up, sprint: true);
            yield return new WaitForSeconds(0.6f);
            Log($"sprint: speed {Me.Motor.HorizontalSpeed:0.00}");
            yield return Shot("sprint");
            Drive(Vector2.up, crouch: true);
            yield return new WaitForSeconds(0.6f);
            Log($"crouch: speed {Me.Motor.HorizontalSpeed:0.00}, height {Me.GetComponent<CharacterController>().height:0.00}");
            yield return Shot("crouch");
            Release();

            // Mouse look.
            float yaw0 = Me.transform.eulerAngles.y;
            Drive(Vector2.zero, look: new Vector2(10f, 0f));
            yield return null;
            Release();
            Log($"look: yaw changed by {Mathf.DeltaAngle(yaw0, Me.transform.eulerAngles.y):0.0} deg for 10 px");
            yield return MoveScenarioExtra();
        }

        partial void MoveScenarioExtraImpl(List<IEnumerator> steps);

        IEnumerator MoveScenarioExtra()
        {
            var steps = new List<IEnumerator>();
            MoveScenarioExtraImpl(steps);
            foreach (var s in steps) yield return s;
        }

        IEnumerator FullScenario()
        {
            var gm = GameManager.Instance;
            var layout = ActiveLevel.Layout;
            Log($"connected: players={PlayerController.All.Count} level={gm.Level.Index} seed={gm.Level.Seed} house={layout.Mass} {layout.SizeX:0}x{layout.SizeZ:0}m rooms={layout.Rooms.Count} floors={layout.Floors} " +
                $"items={WorldItem.All.Count} robots={RobotController.Robots.Count} cameras={FindObjectsByType<SecurityCamera>().Length} " +
                $"lasers={FindObjectsByType<LaserGate>().Length} quota={gm.Quota}");
            var kinds = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var d in Detector.All)
            {
                string k = d.Kind.ToString();
                kinds[k] = kinds.TryGetValue(k, out var n) ? n + 1 : 1;
            }
            Log("security on this level: " + string.Join(", ", kinds.Select(kv => $"{kv.Key}x{kv.Value}")));
            yield return Shot("spawn");

            // Pick up an item through the same RPC the UI uses; each player takes a different one.
            var inv = Me.GetComponent<PlayerInventory>();
            var item = WorldItem.All.OrderBy(i => Vector3.Distance(i.transform.position, Me.transform.position))
                .Skip((int)Me.ClientId).FirstOrDefault();
            if (item != null)
            {
                var itemPos = item.transform.position;
                var stand = itemPos + Flat(Me.transform.position - itemPos).normalized * 1.6f;
                stand.y = itemPos.y < 0.5f ? itemPos.y + 0.05f : Mathf.Floor(itemPos.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight + 0.05f;
                Me.Placement.TeleportOwner(stand, Quaternion.LookRotation(Flat(itemPos - stand)));
                yield return new WaitForSeconds(1f);
                yield return Shot("item");
                if (inv.Backpack.FindSpot(item.Shape, out var x, out var y, out var rot)) inv.RequestPickup(item, x, y, rot);
                yield return new WaitForSeconds(1f);
                Log($"pickup: inventory={inv.Items.Count} value={inv.Backpack.TotalValue} itemStillInWorld={item != null && item.isActiveAndEnabled}");

                Me.Placement.TeleportOwner(layout.HatchPosition + new Vector3(1.2f, 0.05f, 0), Quaternion.LookRotation(Vector3.left));
                yield return new WaitForSeconds(1f);
                // Through the team stash and back (server-authoritative, replicated to everyone).
                if (inv.Items.Count > 0)
                {
                    inv.Stash.RequestStash(0, 0, 0, inv.Items[0].Rot);
                    yield return new WaitForSeconds(1f);
                    int stashed = gm.Stash.Items.Count, carried = inv.Items.Count;
                    if (stashed > 0)
                    {
                        var e = gm.Stash.Items[0];
                        if (inv.Backpack.FindSpot(e.Shape, out var ux, out var uy, out var ur)) inv.Stash.RequestUnstash(e, ux, uy, ur);
                        yield return new WaitForSeconds(1f);
                    }
                    Log($"stash: in -> stash {stashed}, backpack {carried}; back -> stash {gm.Stash.Items.Count}, backpack {inv.Items.Count}");
                }
                int before = gm.Collected;
                if (inv.Items.Count > 0) inv.RequestDeposit(0);
                yield return new WaitForSeconds(1f);
                Log($"deposit: collected {before} -> {gm.Collected}, inventory={inv.Items.Count}");
                yield return Shot("hatch");
            }
            else Log("no items found");

            var guard = RobotController.Robots.FirstOrDefault(r => r.Senses.HasEyes) ?? RobotController.Robots.FirstOrDefault();
            if (guard != null)
            {
                int hpBefore = Me.Hp;
                var gp = guard.transform.position;
                var spot = gp + guard.transform.forward * 5f;
                spot.y = gp.y + 0.05f;
                Me.Placement.TeleportOwner(spot, Quaternion.LookRotation(Flat(gp - spot)));
                DevFlags.HoldRobots = true; // noticing takes seconds now: keep it from walking off meanwhile
                yield return new WaitForSeconds(0.6f);
                yield return Shot("robot");
                float until = Time.time + 10f;
                while (Time.time < until && guard != null && guard.State != RobotState.Chase) yield return null;
                DevFlags.HoldRobots = false;
                Log($"robot '{guard.name}': state={guard.State}");
                yield return new WaitForSeconds(3f);
                Log($"robot attack: hp {hpBefore} -> {Me.Hp}, downed={Me.Downed}");
            }

            var cam = FindObjectsByType<SecurityCamera>().FirstOrDefault();
            if (cam != null && !Me.Downed)
            {
                var c = cam.transform.position;
                var spot = new Vector3(c.x, Mathf.Floor(c.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight + 0.05f, c.z) + cam.transform.forward * 5f;
                Me.Placement.TeleportOwner(spot, Quaternion.LookRotation(Flat(c - spot)));
                float t0 = Time.time, max = 0f;
                while (Time.time - t0 < 12f && cam.Alert != 2)
                {
                    max = Mathf.Max(max, cam.AwarenessOf(Me.ClientId));
                    yield return null;
                }
                Log($"camera: alert={cam.Alert} after {Time.time - t0:0.0} s (max awareness {max:0.00}), alarmActive={gm.AlarmActive}");
                yield return Shot("camera");
            }

            var laser = FindObjectsByType<LaserGate>().FirstOrDefault();
            if (laser != null)
            {
                int hpBefore = Me.Hp;
                var lp = laser.transform.position;
                Me.Placement.TeleportOwner(lp - laser.transform.forward * 2.5f + Vector3.up * 0.05f, Quaternion.LookRotation(laser.transform.forward));
                yield return new WaitForSeconds(0.8f);
                yield return Shot("laser");
                float until = Time.time + 5f;
                while (Time.time < until && !laser.BeamsOn) yield return null;
                Me.Placement.TeleportOwner(lp + Vector3.up * 0.05f, Quaternion.LookRotation(laser.transform.forward));
                yield return new WaitForSeconds(0.6f);
                Log($"laser pattern={laser.Pattern}: hp {hpBefore} -> {Me.Hp}, downed={Me.Downed}");
            }

            var outside = new Vector3(-6f, 0.05f, layout.HatchPosition.z);
            Me.Placement.TeleportOwner(outside, Quaternion.LookRotation(Vector3.right));
            yield return new WaitForSeconds(10f);
            Log($"gas: time={Me.Gas.Time:0.0} laughing={Me.Gas.Laughing}");
            yield return Shot("gas");
        }

        /// <summary>Two players: the host walks and looks around, the client watches and takes pictures.</summary>
        IEnumerator CoopScenario()
        {
            yield return CoopTeamShots();
            var hatch = ActiveLevel.Layout.HatchPosition;
            float t0 = Time.time;
            while (PlayerController.All.Count < 2 && Time.time - t0 < 20f) yield return null;
            if (Me.IsServer)
            {
                Me.Placement.TeleportOwner(hatch + new Vector3(-1f, 0.05f, -2.5f), Quaternion.LookRotation(Vector3.right));
                yield return new WaitForSeconds(4f);
                Drive(new Vector2(0, 0), look: new Vector2(0, -350f)); // look up 35 deg
                yield return null;
                Drive(new Vector2(-1, 0)); // strafe left, towards +z
                yield return new WaitForSeconds(1.2f);
                Drive(Vector2.zero, look: new Vector2(0, 700f)); // look down
                yield return null;
                Release();
                yield return new WaitForSeconds(4f);
            }
            else
            {
                Me.Placement.TeleportOwner(hatch + new Vector3(3.8f, 0.05f, 0f), Quaternion.LookRotation(Vector3.left));
                Me.Motor.SetPitch(3f);
                yield return new WaitForSeconds(4.6f);
                yield return Shot("host_looking_up_walking");
                yield return new WaitForSeconds(1.6f);
                yield return Shot("host_looking_down");
                var host = PlayerController.All.FirstOrDefault(p => p != Me);
                Log($"remote host pitch={host?.LookPitch}");
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
