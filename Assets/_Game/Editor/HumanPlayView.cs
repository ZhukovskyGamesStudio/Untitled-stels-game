using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The player's own view at the terminals in real Play (Stealth → Human Play View; Tools/human_play.sh): the player's prefab bound as
    /// its owner, run by the engine's own loop, its own camera on its own head. The films (<see cref="HumanWorkSheet"/>) pose the rig and a
    /// view of their own by hand: what goes wrong with the player's camera never shows in them. The log ([PlayView]) says where the view
    /// is and how far from the body's eyes; pictures → Logs/poses/_play/&lt;scene&gt;_&lt;tenths of a second&gt;.png.
    /// </summary>
    public static class HumanPlayView
    {
        /// <summary>A terminal to go to: from its chair or on one's feet, a console or a kiosk; the torch on.</summary>
        struct Scene
        {
            public string Name;
            public TerminalKind Kind;
            public bool Chair, Kiosk, Light;
            /// <summary>Where one stands as it is used (x and z; none: <see cref="Usual"/>), crouched or not.</summary>
            public Vector2 From;
            public bool Crouched;
            /// <summary>A plain chair in the way, and where it stands.</summary>
            public Vector2? InTheWay;
            /// <summary>A power dial is turned so long after it is used, seconds (0: once the hand is on it).</summary>
            public float TurnsAfter;
        }

        static readonly Vector2 Usual = new(-0.45f, 1.35f);

        const float Step = 0.01f, Begins = 1.5f, Leaves = 6f, Ends = 8f;
        const int W = 960, H = 540;

        static Scene[] s_Scenes;
        static int s_Scene;
        static float s_Began;
        static int s_Frames;
        static bool s_Sat, s_Left;
        static readonly List<GameObject> s_Set = new();
        static PlayerController s_Player;
        static SecurityTerminal s_Terminal;
        static HashSet<int> s_Shot = new();
        static RenderTexture s_Picture;

        [MenuItem("Stealth/Human Play View")]
        public static void Batch()
        {
            string only = System.Environment.GetEnvironmentVariable("ONLY");
            s_Scenes = new[]
            {
                new Scene { Name = "hack", Kind = TerminalKind.Hacking, Chair = true },
                new Scene { Name = "map", Kind = TerminalKind.Map, Chair = true },
                new Scene { Name = "hack_light", Kind = TerminalKind.Hacking, Chair = true, Light = true },
                new Scene { Name = "hack_stand", Kind = TerminalKind.Hacking },
                new Scene { Name = "map_kiosk", Kind = TerminalKind.Map, Kiosk = true },
                new Scene { Name = "power", Kind = TerminalKind.Overload },
                new Scene { Name = "power_far", Kind = TerminalKind.Overload, From = new Vector2(0.1f, 1.65f) },
                new Scene { Name = "power_side", Kind = TerminalKind.Overload, From = new Vector2(1.6f, 0.35f) },
                new Scene { Name = "power_low", Kind = TerminalKind.Overload, From = new Vector2(0.1f, 1.65f), Crouched = true },
                new Scene { Name = "power_quick", Kind = TerminalKind.Overload, From = new Vector2(0.1f, 1.65f), TurnsAfter = 0.3f },
                new Scene { Name = "power_chair", Kind = TerminalKind.Overload, From = new Vector2(0.1f, 1.65f), InTheWay = new Vector2(0.1f, 0.85f) },
                new Scene { Name = "power_chair_mid", Kind = TerminalKind.Overload, From = new Vector2(0.1f, 1.65f), InTheWay = new Vector2(0f, 0.8f) },
                new Scene { Name = "power_chair_left", Kind = TerminalKind.Overload, From = new Vector2(0.1f, 1.65f), InTheWay = new Vector2(-0.1f, 0.8f) },
                new Scene { Name = "power_chair_side", Kind = TerminalKind.Overload, From = new Vector2(-0.8f, 1.4f), InTheWay = new Vector2(0.1f, 0.85f) },
            }.Where(s => string.IsNullOrEmpty(only) || only.Split(',').Contains(s.Name)).ToArray();
            s_Scene = -1;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.playModeStateChanged += Entered;
            EditorApplication.EnterPlaymode();
        }

        static void Entered(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= Entered;
            try
            {
                Application.runInBackground = true;
                Time.captureDeltaTime = Step;
                if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
                DevFlags.Autopilot = new PlayerInputState();
                foreach (var (intensity, turn, soft) in new[] { (1.1f, new Vector3(50f, 215f, 0f), true), (0.5f, new Vector3(35f, 25f, 0f), false) })
                {
                    var sun = new GameObject("Light").AddComponent<Light>();
                    sun.type = LightType.Directional;
                    sun.intensity = intensity;
                    sun.shadows = soft ? LightShadows.Soft : LightShadows.None;
                    sun.transform.rotation = Quaternion.Euler(turn);
                }
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.42f, 0.43f, 0.46f);
                var paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.5f, 0.49f, 0.45f) };
                Box(paint, new Vector3(-4f, -0.2f, -0.8f), new Vector3(4f, 0f, 5f));
                Box(paint, new Vector3(-4f, 0f, -0.8f), new Vector3(4f, 2.8f, -0.55f));
                s_Picture = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                Directory.CreateDirectory(Dir);
                EditorApplication.update += Frame;
                Next();
            }
            catch (System.Exception e) { Fail(e); }
        }

        static string Dir => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "poses", "_play");

        static void Box(Material paint, Vector3 a, Vector3 b)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = (a + b) / 2f;
            go.transform.localScale = b - a;
            go.GetComponent<Renderer>().sharedMaterial = paint;
        }

        static void Fail(System.Exception e)
        {
            Debug.LogException(e);
            BatchExit.Quit(1);
        }

        static GameObject Make(string prefab, Vector3 at, float yaw)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{prefab}.prefab"), at, Quaternion.Euler(0f, yaw, 0f));
            s_Set.Add(go);
            return go;
        }

        /// <summary>The next scene's set, and a player before it.</summary>
        static void Next()
        {
            if (s_Player != null)
            {
                s_Player.Unbind();
                Object.DestroyImmediate(s_Player.gameObject);
            }
            foreach (var go in s_Set) if (go != null) Object.DestroyImmediate(go);
            s_Set.Clear();
            if (++s_Scene >= s_Scenes.Length)
            {
                Debug.Log("[PlayView] done");
                EditorApplication.update -= Frame;
                BatchExit.Quit(0);
                return;
            }
            var scene = s_Scenes[s_Scene];
            s_Terminal = Make("Props/Terminal", Vector3.zero, 0f).GetComponent<SecurityTerminal>();
            s_Terminal.Configure(0, scene.Kind, scene.Kiosk);
            if (scene.Chair) Make("Props/OperatorChair", new Vector3(0.12f, 0f, 0.78f), 168f).GetComponent<DeskChair>().StandAt(0, new PropPlacement { Kind = PropKind.Terminal });
            if (scene.InTheWay is { } way) Make("Props/Chair", new Vector3(way.x, 0f, way.y), 175f);
            var from = scene.From == default ? Usual : scene.From;
            s_Player = Make("Player/Player", new Vector3(from.x, 0.05f, from.y), 200f).GetComponent<PlayerController>();
            DevFlags.Autopilot = new PlayerInputState { CrouchHeld = scene.Crouched };
            s_Player.Bind(null, 0, true, true);
            var look = System.Environment.GetEnvironmentVariable("LOOK");
            if (!string.IsNullOrEmpty(look)) s_Player.Look = HumanLookRules.Load(look);
            s_Player.FlashlightOn = scene.Light;
            s_Player.Camera.targetTexture = s_Picture;
            s_Began = Time.time;
            s_Frames = 0;
            s_Sat = s_Left = false;
            s_Shot = new HashSet<int>();
        }

        /// <summary>Between two frames: what the last one left.</summary>
        static void Frame()
        {
            if (!EditorApplication.isPlaying || s_Player == null) return;
            try
            {
                var scene = s_Scenes[s_Scene];
                float t = Time.time - s_Began;
                var rig = s_Player.BodyView.Rig;
                if (rig == null) { if (t > 3f) throw new System.InvalidOperationException("the player has no body"); return; }
                var camera = s_Player.Camera;
                if (++s_Frames % 20 == 0)
                    Debug.Log($"[PlayView] {scene.Name} {t:0.00} {s_Player.Pose} view {camera.transform.position.y:0.00} eyes {rig.EyesNow().y:0.00} apart {(camera.transform.position - rig.EyesNow()).magnitude:0.00} wide {camera.fieldOfView:0} hips {rig.Hips.position.y:0.00} " +
                              $"lean {rig.Reach.m_Leant:0} at {s_Player.transform.position.x:0.00} {s_Player.transform.position.z:0.00}"
                              + (s_Terminal.HasDial ? $" {(s_Player.Motor.IsCrouching ? "crouched" : "upright")} knob {rig.Work.StretchTo(false, s_Terminal.KnobPoint):0.00} arms off, hand {(rig.HandR.position - s_Terminal.KnobPoint).magnitude:0.00}{(rig.Reach.There(false) ? " there" : "")} turn {s_Terminal.KnobTurn:0.00} of {s_Terminal.ShownLevel}" : ""));
                if (!s_Sat && t >= Begins) { s_Sat = true; s_Player.Terminals.StartTerminal(s_Terminal); }
                if (!s_Left && t >= Leaves) { s_Left = true; s_Player.Terminals.StopTerminal(); }
                float turns = scene.TurnsAfter > 0f ? Begins + scene.TurnsAfter : 4f;
                if (scene.Kind == TerminalKind.Overload && t >= turns && t < turns + (scene.TurnsAfter > 0f ? 3f : 0.05f)) s_Terminal.PreviewLevel(ChargePower.Default + 3); // (as the wheel does; no server: back at 100 % in a second)
                foreach (int tenths in new[] { 12, 25, 35, 45, 58, 78 })
                    if (t >= tenths / 10f && s_Shot.Add(tenths)) Shoot(camera, $"{scene.Name}_{tenths:00}");
                if (t >= Ends)
                    Next();
            }
            catch (System.Exception e) { Fail(e); }
        }

        static void Shoot(Camera camera, string name)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            RenderTexture.active = s_Picture;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
