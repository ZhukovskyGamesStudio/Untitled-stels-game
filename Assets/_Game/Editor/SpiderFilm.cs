using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A film of the spider in a room strung with its web, without the game: its own prefab, legs, needle and ways
    /// (<see cref="SpiderBot"/>'s wall loop and ceiling crossing, its config's speeds and times), frame by frame under the
    /// style's grade. Clips: wall, corner, ceiling, web, rush (from the side), eyes (the same from the person's own eyes), cocoon →
    /// Logs/spider_film/&lt;clip&gt;/f_0001.jpg… and sounds.txt (when, which, how loud). Tools/spider_film.sh makes the film of
    /// them; ONLY=wall,rush — these clips, STILL=1 — five frames of each.
    /// </summary>
    public static class SpiderFilm
    {
        const int Width = 1280, Height = 720, Fps = 30, Steps = 2;
        const float Dt = 1f / (Fps * Steps);
        /// <summary>The room by its walls' middles, as a house has it.</summary>
        internal static readonly Rect s_Room = new(-3.7f, -2.9f, 7.4f, 5.8f);

        /// <summary>The spider driven as SpiderBot drives it, by a clock of its own.</summary>
        sealed class Actor
        {
            public SpiderBot Bot;
            public RobotAnimator Anim;
            public Vector3 Min, Max;
            public float T, Dir = 1f, Clock, Since = -1f;
            public List<(Vector3 pos, Quaternion rot)> Path = new();
            public int Point;
            public Vector3 From, To, Prey;
            public Quaternion FromRot;
            public string Mode = "crawl";
            public List<string> Sounds;
            Vector3 m_Feet;
            float m_Started;

            float Loop => 2f * (Max.x - Min.x + Max.z - Min.z);
            Transform At => Bot.transform;
            public (Vector3 pos, Quaternion rot) Wall(float t) => SpiderPath.Wall(Min, Max, Bot.Profile.CrawlHeight, t, Dir);

            public void Place(float t, float dir)
            {
                (T, Dir) = (t, dir);
                var (p, r) = Wall(t);
                At.SetPositionAndRotation(p, r);
                Physics.SyncTransforms();
                Anim.Setup();
                Bot.Body.Legs.Setup();
                for (int i = 0; i < 40; i++) Move(Dt, false);
            }

            public void Cross()
            {
                float to = T + Loop * 0.5f;
                if (!SpiderPath.Crossing(Path, Wall(T), Wall(to), LevelMetrics.WallHeight)) return;
                (T, Point, Mode) = (to, 0, "cross");
            }

            /// <summary>Over the web it is before, to the opposite wall.</summary>
            public void Web(SpiderWebs.Sheet sheet, float dip)
            {
                (T, m_EndDir) = SpiderPath.Bridge(Path, sheet, (At.position, At.rotation), Min, Max, Bot.Profile.CrawlHeight, LevelMetrics.WallHeight, dip);
                (Point, Mode) = (1, "web");
            }

            float m_EndDir;

            void Say(string clip, float volume) => Sounds?.Add($"{Clock.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)} {clip} {volume.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}");

            public void Step(float dt)
            {
                Clock += dt;
                var p = Bot.Profile;
                switch (Mode)
                {
                    case "crawl":
                        T += p.CrawlSpeed * Dir * dt;
                        Go(Wall(T), 300f, dt);
                        break;
                    case "cross":
                        var (target, facing) = Path[Point];
                        At.SetPositionAndRotation(Vector3.MoveTowards(At.position, target, p.CrawlSpeed * dt), Quaternion.RotateTowards(At.rotation, facing, 300f * dt));
                        if ((At.position - target).sqrMagnitude < 0.0004f && ++Point >= Path.Count) Mode = "crawl";
                        break;
                    case "web":
                        var (at, on) = (At.position, At.rotation);
                        bool over = SpiderPath.Follow(Path, ref Point, ref at, ref on, p.CrawlSpeed * dt);
                        At.SetPositionAndRotation(at, on);
                        if (over) (Mode, Dir) = ("crawl", m_EndDir);
                        break;
                    case "rush":
                        float left = Mathf.Repeat(Nearest() - T + Loop / 2f, Loop) - Loop / 2f;
                        Dir = left >= 0f ? 1f : -1f;
                        T += Mathf.Clamp(left, -p.RushSpeed * dt, p.RushSpeed * dt);
                        Go(Wall(T), 600f, dt);
                        if (Vector3.Distance(At.position, Prey) <= p.LeapRange || Mathf.Abs(left) < 0.2f) { Mode = "coil"; m_Started = Clock; Since = 0f; Say("spider_coil", 1f); }
                        break;
                    case "coil":
                        if (Clock - m_Started < p.CoilTime) break;
                        (Mode, m_Started, From, FromRot, To) = ("leap", Clock, At.position, At.rotation, Prey + Vector3.up * 0.2f);
                        Say("spider_leap", 1f);
                        break;
                    case "leap":
                        float k = Mathf.Clamp01((Clock - m_Started) / p.LeapTime);
                        var (flies, turned) = SpiderPath.Leap((From, FromRot), To, k);
                        At.SetPositionAndRotation(flies, turned);
                        if (k >= 1f) Mode = "there";
                        break;
                }
                if (Since >= 0f) Since += dt;
                Move(dt, true);
            }

            /// <summary>The place on the wall loop nearest to the prey.</summary>
            float Nearest()
            {
                float best = 0f, near = float.MaxValue;
                for (float t = 0f; t < Loop; t += 0.1f)
                {
                    float d = Stealth.Game.FlatMath.Distance(Wall(t).pos, Prey);
                    if (d < near) (near, best) = (d, t);
                }
                return best;
            }

            void Go((Vector3 pos, Quaternion rot) to, float turn, float dt) => At.SetPositionAndRotation(to.pos, Quaternion.RotateTowards(At.rotation, to.rot, turn * dt));

            void Move(float dt, bool heard)
            {
                var p = Bot.Profile;
                Physics.SyncTransforms();
                if (Bot.Body.Step(Since, p.CoilTime, p.LeapTime, false, dt) > 0 && heard)
                    Say("spider_stitch_" + Sounds?.Count % 3, Audio.AudioRules.StitchVolume(Bot.Body.Rate));
                Anim.Tick(dt);
                Bot.Body.Legs.Step(dt);
                var feet = Vector3.zero;
                foreach (var leg in Bot.Body.Legs.Legs) feet += leg.Ready && !leg.Stepping ? leg.To : Vector3.zero;
                if (heard && (feet - m_Feet).sqrMagnitude > 1e-6f && Mode is "crawl" or "cross" or "web" or "rush" && Clock - m_StepAt > 0.09f)
                {
                    m_StepAt = Clock;
                    Say("spider_step_" + Sounds?.Count % 4, 0.3f);
                }
                m_Feet = feet;
            }

            float m_StepAt;
        }

        static readonly List<GameObject> s_Made = new();

        internal static void Room(VisualStyle style)
        {
            static Material Kit(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Data/Styles/Kit/{name}.mat");
            const float half = LevelMetrics.WallThickness / 2f, high = LevelMetrics.WallHeight;
            var room = s_Room;
            void Face(Vector3 at, Vector3 normal, float w, float h, string kit)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up));
                g.transform.localScale = new Vector3(w, h, 1f);
                var mesh = Object.Instantiate(g.GetComponent<MeshFilter>().sharedMesh);
                mesh.uv = mesh.uv.Select(q => new Vector2(q.x * w, q.y * h)).ToArray();
                g.GetComponent<MeshFilter>().sharedMesh = mesh;
                g.GetComponent<MeshRenderer>().sharedMaterial = Kit(kit);
                // what it is the face of: feet stand on it
                var solid = new GameObject("Solid").AddComponent<BoxCollider>();
                solid.size = new Vector3(w + 1f, h + 1f, 0.3f);
                solid.transform.SetPositionAndRotation(at - normal * 0.15f, g.transform.rotation);
            }
            var c = room.center;
            float wide = room.width - half * 2f, deep = room.height - half * 2f;
            const string wall = "Real_Peeling";
            Face(new Vector3(c.x, high / 2f, room.yMin + half), Vector3.forward, wide, high, wall);
            Face(new Vector3(c.x, high / 2f, room.yMax - half), Vector3.back, wide, high, wall);
            Face(new Vector3(room.xMin + half, high / 2f, c.y), Vector3.right, deep, high, wall);
            Face(new Vector3(room.xMax - half, high / 2f, c.y), Vector3.left, deep, high, wall);
            Face(new Vector3(c.x, high, c.y), Vector3.down, wide, deep, "Real_Plaster");
            Face(new Vector3(c.x, 0f, c.y), Vector3.up, wide, deep, "Real_OldFloor");

            foreach (var (x, power) in new[] { (-1.9f, 5f), (1.7f, 6f) })
            {
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.transform.position = new Vector3(x, high - 0.03f, 0.2f);
                lamp.transform.localScale = new Vector3(1.2f, 0.05f, 0.24f);
                var glow = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.93f, 0.82f) * 1.6f };
                lamp.GetComponent<Renderer>().sharedMaterial = glow;
                lamp.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var l = new GameObject("Lamp").AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 9f;
                l.intensity = power;
                l.color = new Color(1f, 0.92f, 0.8f);
                l.shadows = LightShadows.Soft;
                l.transform.position = new Vector3(x, 1.9f, 0.2f);
            }
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.18f, 0.2f);
            RenderSettings.reflectionIntensity = 0.35f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(style.Grade.BloomIntensity);
            bloom.threshold.Override(style.Grade.BloomThreshold);
            var volume = new GameObject("Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        static readonly List<(GameObject view, bool across, SpiderWebs.Sheet surface)> s_Sheets = new();

        /// <summary>Only the sheets that do not stand between the camera and what it looks at (<paramref name="all"/>: none of those across the room).</summary>
        static void Clear(Vector3 from, Vector3 to, bool all = false)
        {
            foreach (var (view, across, _) in s_Sheets)
            {
                Vector3 a = view.transform.InverseTransformPoint(from), b = view.transform.InverseTransformPoint(to);
                bool cut = a.x * b.x < 0f;
                var at = Vector3.Lerp(a, b, cut ? a.x / (a.x - b.x) : 0f);
                view.SetActive(!across || !all && !(cut && at.y is > -0.1f and < 1.1f && at.z is > -0.1f and < 1.1f));
            }
        }

        static void Web(GameObject strand, SpiderProfile profile)
        {
            s_Sheets.Clear();
            var rng = new System.Random(3);
            var look = new System.Random(8);
            var none = new List<Vector3>();
            var sheets = SpiderWebs.Plan(s_Room, 0f, none, rng, profile.StrandSpacing, profile.StrandGap, profile.MaxStrands, look: look);
            sheets.AddRange(SpiderWebs.Dressing(s_Room, 0f, none, look));
            foreach (var sheet in sheets)
            {
                var (at, turn, size) = SpiderWebs.Pose(sheet);
                var view = Object.Instantiate(strand, at, turn);
                view.transform.localScale = size;
                s_Sheets.Add((view, sheet.Kind == SpiderWebs.Place.Across, SpiderWebs.Surface(sheet)));
                var all = view.GetComponentsInChildren<MeshRenderer>(true);
                int show = SpiderWebs.Variant(sheet.Kind, rng.Next(SpiderWebs.Sheets));
                for (int i = 0; i < all.Length; i++) all[i].enabled = i == show;
            }
        }

        [MenuItem("Stealth/Spider Film")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            Room(styles.Default);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            var fill = new GameObject("Fill").AddComponent<Light>(); // (the works are black: a little light from where one looks)
            fill.transform.SetParent(cam.transform, false);
            fill.type = LightType.Point;
            fill.range = 8f;
            fill.intensity = 2f;
            fill.shadows = LightShadows.None;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var into = new RenderTexture(Width * 2, Height * 2, 24, RenderTextureFormat.ARGB32);
            var small = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = into;
            var read = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Robots/RobotSpider.prefab").GetComponent<SpiderBot>();
            Web(prefab.Strand, prefab.Profile);
            string Env(string n) => System.Environment.GetEnvironmentVariable(n) ?? "";
            var only = Env("ONLY").Split(',').Where(x => x.Length > 0).ToArray();
            bool still = Env("STILL") == "1";

            void Film(string name, float seconds, System.Action<Actor> begin, System.Action<Actor, float> direct)
            {
                if (only.Length > 0 && !only.Contains(name)) return;
                string dir = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "Logs", "spider_film", name);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                var go = AttackShots.PlaceRobot("Spider");
                float inset = LevelMetrics.WallThickness / 2f + SpiderPath.Off;
                var actor = new Actor
                {
                    Bot = go.GetComponent<SpiderBot>(), Anim = go.GetComponent<RobotAnimator>(), Sounds = new List<string>(),
                    Min = new Vector3(s_Room.xMin + inset, 0f, s_Room.yMin + inset), Max = new Vector3(s_Room.xMax - inset, 0f, s_Room.yMax - inset),
                };
                begin(actor);
                actor.Bot.Body.Legs.Webs = s_Sheets.Where(s => s.view.activeSelf).Select(s => s.surface).ToArray();
                int frames = Mathf.RoundToInt(seconds * Fps), every = still ? frames / 5 : 1;
                direct(actor, 0f);
                for (int i = 0; i < 3; i++) cam.Render(); // (a new material's first frame is not its own)
                for (int f = 0; f < frames; f++)
                {
                    for (int i = 0; i < Steps; i++) actor.Step(Dt);
                    direct(actor, f / (float)Fps);
                    if (f % every != 0) continue;
                    cam.Render();
                    Graphics.Blit(into, small);
                    RenderTexture.active = small;
                    read.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"f_{f / every + 1:0000}.jpg"), read.EncodeToJPG(95));
                }
                System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "sounds.txt"), actor.Sounds);
                Object.DestroyImmediate(go);
                foreach (var made in s_Made) Object.DestroyImmediate(made);
                s_Made.Clear();
            }

            var watch = Vector3.zero;
            void Look(Vector3 from, Vector3 at, float fov, float ease)
            {
                watch = ease <= 0f ? at : Vector3.Lerp(watch, at, ease);
                cam.fieldOfView = fov;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(watch - from));
            }

            // beside it along the wall and round a corner
            var follow = Vector3.zero;
            Film("wall", 7f, a => { Clear(default, default, true); a.Place(3.2f, 1f); }, (a, t) =>
            {
                var s = a.Bot.transform;
                var from = s.position + s.up * 1.35f - Vector3.up * 0.55f + s.forward * 0.7f;
                follow = t <= 0f ? from : Vector3.Lerp(follow, from, 0.05f);
                Look(follow, s.position + s.up * 0.12f, 50f, t <= 0f ? 0f : 0.25f);
            });
            // through a corner of the room, close: some legs on one wall, some on the other, some on the ceiling
            Film("corner", 4f, a => { Clear(default, default, true); a.Place(a.Max.x - a.Min.x - 1.7f, 1f); }, (a, t) =>
            {
                var corner = new Vector3(s_Room.xMax, 0f, s_Room.yMin);
                Look(corner + new Vector3(-2.1f, 1.5f, 2.1f), Vector3.Lerp(a.Bot.transform.position, corner + new Vector3(-0.35f, 2.55f, 0.35f), 0.5f), 52f, t <= 0f ? 0f : 0.15f);
            });
            // up its wall, over the ceiling, down the other
            Film("ceiling", 7.5f, a => { Clear(new Vector3(-1.9f, 1.3f, 0.2f), new Vector3(0f, 2.7f, 0f)); a.Place(2.6f, 1f); a.Cross(); }, (a, t) =>
            {
                var s = a.Bot.transform;
                Look(new Vector3(-1.9f, 1.3f, 0.2f + 0.15f * Mathf.Sin(t * 0.5f)), s.position, 58f, t <= 0f ? 0f : 0.12f);
            });
            // onto a web as onto a wall: along it, past its free edge, onto the wall behind
            var sheet = default(SpiderWebs.Sheet);
            Film("web", 6.5f, a =>
            {
                Clear(default, default, true);
                float spun = 0f;
                foreach (var (view, across, surface) in s_Sheets)
                    if (across && surface.Origin.x is > -1.5f and < 1.5f && SpiderPath.Walkable(surface, a.Min, a.Max, a.Bot.Profile.CrawlHeight, out float at) && !view.activeSelf && spun == 0f)
                    {
                        (sheet, spun) = (surface, at);
                        view.SetActive(true);
                    }
                a.Place(spun - 1.7f, 1f);
            }, (a, t) =>
            {
                if (a.Mode == "crawl" && a.Point == 0 && t >= (1.7f - SpiderPath.TurnOff) / a.Bot.Profile.CrawlSpeed) a.Web(sheet, 0.9f);
                var s = a.Bot.transform.position;
                float from = Mathf.Sign(Vector3.Dot(a.Bot.transform.position - sheet.Origin, sheet.Normal));
                if (t <= 0f) follow = sheet.Origin + sheet.Along * (sheet.Length / 2f) + Vector3.up * 1.5f + new Vector3(sheet.Normal.x, 0f, sheet.Normal.z).normalized * (from * 2.4f);
                Look(follow, Vector3.Lerp(s, sheet.Origin + sheet.Along * (sheet.Length / 2f) + Vector3.up * 2f, 0.3f), 62f, t <= 0f ? 0f : 0.15f);
            });
            var spot = new Vector3(1.0f, 0f, 1.2f);
            var side = new Vector3(-0.1f, 1.35f, -1.9f);
            GameObject person = null;
            HumanRig rig = null;
            void Someone(Vector3 at, Vector3 facing)
            {
                var human = styles.PlayerHumans.First(h => h != null);
                person = Object.Instantiate(human.gameObject, at, Quaternion.LookRotation(facing));
                s_Made.Add(person);
                rig = person.GetComponent<HumanRig>();
                if (person.TryGetComponent<HumanWardrobe>(out var worn) && styles.Wardrobe != null)
                    worn.Dress(styles.OutfitFor(0), styles.Wardrobe, HumanLookRules.HairItem(rig.PresetLook));
                PlayerPaint.Paint(person.transform, 0);
                rig.ApplyLook(rig.PresetLook);
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                for (int i = 0; i < 20; i++) Stand();
            }
            void Stand()
            {
                rig.Pose(0f, false, false, 0f, false, BodyPose.None, 0f, false, 0f);
                rig.Settle();
                rig.Animator.SetFloat("Speed", 0f);
                rig.Animator.Update(1f / Fps);
                rig.AfterAnimation(1f / Fps);
            }
            void Hunt(Actor a, float t)
            {
                if (t >= 1.2f && a.Mode == "crawl") { a.Mode = "rush"; a.Sounds.Add($"{a.Clock.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)} notice_spider 1.00"); }
            }
            // someone touches a sheet: it rushes at them round the walls, gathers and leaps
            Film("rush", 4f, a =>
            {
                Clear(side, spot + Vector3.up * 1.5f);
                Someone(spot, new Vector3(-0.4f, 0f, 1f));
                a.Prey = spot;
                a.Place(25.2f, -1f);
            }, (a, t) =>
            {
                Hunt(a, t);
                if (t > 0f) Stand();
                Look(side, Vector3.Lerp(a.Bot.transform.position, spot + Vector3.up * 1.2f, 0.3f), 52f, t <= 0f ? 0f : 0.2f);
            });
            // the same from their own eyes
            Film("eyes", 4.2f, a =>
            {
                Clear(spot + Vector3.up * 1.68f, new Vector3(-2.7f, 2.5f, 2.7f));
                a.Prey = spot;
                a.Place(3.5f, -1f);
            }, (a, t) =>
            {
                Hunt(a, t);
                Look(spot + Vector3.up * 1.68f, a.Bot.transform.position + a.Bot.transform.up * 0.15f, 70f, t <= 0f ? 0f : 0.35f);
            });
            // what is left of them
            Film("cocoon", 5f, a =>
            {
                Clear(default, default, true);
                var view = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>().CocoonView;
                var hung = Object.Instantiate(view, new Vector3(0.9f, prefab.Profile.CocoonHeight - 0.3f, 0.9f), Quaternion.Euler(0f, 200f, 0f));
                hung.SetActive(true);
                s_Made.Add(hung);
                a.Place(12.2f, 1f);
            }, (a, t) =>
            {
                float turn = Mathf.Lerp(-0.5f, 0.35f, t / 5f);
                var c = new Vector3(0.9f, 1.75f, 0.9f);
                Look(c + new Vector3(Mathf.Sin(turn) * 2.6f, -0.15f, -Mathf.Cos(turn) * 2.6f), c, 50f, 0f);
            });
        }

        /// <summary>For the command line (with graphics).</summary>
        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); BatchExit.Quit(1); return; }
            BatchExit.Quit(0);
        }
    }
}
