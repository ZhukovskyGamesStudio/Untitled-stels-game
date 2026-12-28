using Object = UnityEngine.Object;
using Stealth.Level;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's screens (see <see cref="AssetBuilder"/>): BuildTerminalMonitors, BuildVaultFaces.
    /// </summary>
    public static class ScreensBuilder
    {
        const string SplitDir = ModelsDir + "/Props/Split";

        /// <summary>
        /// Cuts a model's part into pieces by where each of its connected shells lies in <paramref name="root"/>'s space — the
        /// middle of the shell's box (<paramref name="binOf"/>: the piece, −1 none), never triangle by triangle: the middle
        /// monitor's case is 0.54 m wide, and its edge strips past x = ±0.25 went with the side monitors, turned with them and
        /// hung in the air before the screens as thin slivers. Each piece is a new object beside the part with its transform,
        /// material and shadows (and a mesh collider if the part had one), its mesh saved as <c>{asset}_{piece}</c>. The part
        /// itself goes. Pieces with no triangle are null.
        /// </summary>
        /// <summary>
        /// The connected shell of every vertex (−1: in no triangle): vertices joined by triangles, and those at the same spot
        /// (a hard edge or a UV seam splits a vertex in two) welded together.
        /// </summary>
        static int[] MeshShells(Vector3[] v, int[] tris, out int count)
        {
            var parent = new int[v.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 10000f); // 0.1 mm
                if (at.TryGetValue(key, out int other)) Join(i, other);
                else at[key] = i;
            }
            var used = new bool[v.Length];
            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                Join(tris[k], tris[k + 1]);
                Join(tris[k], tris[k + 2]);
                used[tris[k]] = used[tris[k + 1]] = used[tris[k + 2]] = true;
            }
            var id = new Dictionary<int, int>();
            var shell = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                if (!used[i]) { shell[i] = -1; continue; }
                int r = Find(i);
                if (!id.TryGetValue(r, out int s)) id[r] = s = id.Count;
                shell[i] = s;
            }
            count = id.Count;
            return shell;
        }

        static MeshRenderer[] SplitPart(Transform root, MeshRenderer part, int bins, Func<Vector3, int> binOf, string asset)
        {
            var pieces = new MeshRenderer[bins];
            var mf = part != null ? part.GetComponent<MeshFilter>() : null;
            var src = mf != null ? mf.sharedMesh : null;
            if (src == null) return pieces;
            var toRoot = root.worldToLocalMatrix * part.transform.localToWorldMatrix;
            var v = src.vertices;
            var n = src.normals;
            var t = src.tangents;
            var uv = new List<Vector2>();
            src.GetUVs(0, uv);
            var tris = src.triangles;
            var lists = new List<int>[bins];
            var shellOf = MeshShells(v, tris, out int shells);
            var boxes = new Bounds[shells];
            var started = new bool[shells];
            for (int i = 0; i < v.Length; i++)
            {
                int s = shellOf[i];
                if (s < 0) continue;
                var p = toRoot.MultiplyPoint3x4(v[i]);
                if (!started[s]) { boxes[s] = new Bounds(p, Vector3.zero); started[s] = true; }
                else boxes[s].Encapsulate(p);
            }
            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                int b = binOf(boxes[shellOf[tris[k]]].center);
                if (b < 0 || b >= bins) continue;
                (lists[b] ??= new List<int>()).AddRange(new[] { tris[k], tris[k + 1], tris[k + 2] });
            }
            EnsureFolder(SplitDir);
            bool hadCollider = part.GetComponent<MeshCollider>() != null;
            for (int b = 0; b < bins; b++)
            {
                if (lists[b] == null) continue;
                var map = new Dictionary<int, int>();
                var pv = new List<Vector3>();
                var pn = new List<Vector3>();
                var pt = new List<Vector4>();
                var puv = new List<Vector2>();
                var pi = new List<int>();
                foreach (int i in lists[b])
                {
                    if (!map.TryGetValue(i, out int j))
                    {
                        j = pv.Count;
                        map[i] = j;
                        pv.Add(v[i]);
                        if (n.Length == v.Length) pn.Add(n[i]);
                        if (t.Length == v.Length) pt.Add(t[i]);
                        if (uv.Count == v.Length) puv.Add(uv[i]);
                    }
                    pi.Add(j);
                }
                var mesh = new Mesh { name = $"{asset}_{b}" };
                mesh.SetVertices(pv);
                if (pn.Count == pv.Count) mesh.SetNormals(pn);
                if (pt.Count == pv.Count) mesh.SetTangents(pt);
                if (puv.Count == pv.Count) mesh.SetUVs(0, puv);
                mesh.SetTriangles(pi, 0);
                mesh.RecalculateBounds();
                mesh = FeaturesBuilder.SaveMesh(mesh, $"{SplitDir}/{asset}_{b}.asset");
                var go = new GameObject($"{part.name}{b}");
                go.transform.SetParent(part.transform.parent, false);
                go.transform.localPosition = part.transform.localPosition;
                go.transform.localRotation = part.transform.localRotation;
                go.transform.localScale = part.transform.localScale;
                go.layer = part.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = part.sharedMaterials.Take(1).ToArray();
                r.shadowCastingMode = part.shadowCastingMode;
                if (hadCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                pieces[b] = r;
            }
            Object.DestroyImmediate(part.gameObject);
            return pieces;
        }

        /// <summary>Which of <paramref name="bins"/> equal strips across <paramref name="from"/>..<paramref name="to"/> a value falls in (from is strip 0).</summary>
        internal static int Strip(float value, float from, float to, int bins)
        {
            if (Mathf.Abs(to - from) < 1e-5f) return 0;
            return Mathf.Clamp(Mathf.FloorToInt((value - from) / (to - from) * bins), 0, bins - 1);
        }

        /// <summary>A renderer's box in <paramref name="root"/>'s space (from its mesh's vertices).</summary>
        internal static Bounds BoundsIn(Transform root, Renderer r)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var b = new Bounds(m.MultiplyPoint3x4(mesh.vertices[0]), Vector3.zero);
            foreach (var p in mesh.vertices) b.Encapsulate(m.MultiplyPoint3x4(p));
            return b;
        }

        /// <summary>The way a flat screen faces in <paramref name="root"/>'s space: its biggest face that looks to the operator's side (+Z), with the triangles that lie as it does.</summary>
        static Vector3 ScreenNormal(Transform root, MeshRenderer screen)
        {
            var mesh = screen.GetComponent<MeshFilter>().sharedMesh;
            var m = root.worldToLocalMatrix * screen.transform.localToWorldMatrix;
            // (the slab's two big faces would cancel out: only the one towards the operator. Its bevels and sides left out: the
            // mean with them had the kiosk's frame 45 degrees off its screen, a hand before it)
            var points = System.Array.ConvertAll(mesh.vertices, m.MultiplyPoint3x4);
            var corners = mesh.triangles;
            float side = Mathf.Sign(m.determinant);
            var areas = new Vector3[corners.Length / 3];
            var face = Vector3.zero;
            for (int i = 0; i < areas.Length; i++)
            {
                Vector3 a = points[corners[i * 3]], b = points[corners[i * 3 + 1]], c = points[corners[i * 3 + 2]];
                areas[i] = Vector3.Cross(b - a, c - a) * side;
                if (areas[i].normalized.z > 0.3f && areas[i].sqrMagnitude > face.sqrMagnitude) face = areas[i];
            }
            if (face == Vector3.zero) return Vector3.forward;
            var facing = Vector3.zero;
            foreach (var area in areas)
                if (Vector3.Angle(area, face) < 5f) facing += area;
            return facing.normalized;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        /// <summary>The seated operator's eyes in front of a console: their height, and how far in front of the screens (metres).</summary>
        const float SeatEyeHeight = 1.2f, SeatEyeDistance = 0.8f;

        /// <summary>
        /// A frame on a flat screen (a thin slab facing +Z of <paramref name="root"/>, more or less): an object at the middle of
        /// its front face, +Z into the screen, X to the right of one looking at it; and the screen's size there.
        /// </summary>
        internal static (Transform frame, Vector2 size) ScreenFrame(Transform root, MeshRenderer screen, Transform parent)
        {
            var mesh = screen.GetComponent<MeshFilter>().sharedMesh;
            var m = root.worldToLocalMatrix * screen.transform.localToWorldMatrix;
            var points = mesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
            var normal = ScreenNormal(root, screen);
            var rotation = Quaternion.LookRotation(-normal, Vector3.up);
            var inverse = Quaternion.Inverse(rotation);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var p in points)
            {
                var l = inverse * p;
                min = Vector3.Min(min, l);
                max = Vector3.Max(max, l);
            }
            // the front face: the near side along the view (its local z is the smallest)
            var middle = rotation * new Vector3((min.x + max.x) / 2f, (min.y + max.y) / 2f, min.z);
            var frame = new GameObject("Frame").transform;
            frame.SetParent(parent, false);
            frame.position = root.TransformPoint(middle);
            frame.rotation = root.rotation * rotation;
            return (frame, new Vector2(max.x - min.x, max.y - min.y));
        }

        /// <summary>How far the console's row over the desk stands above its own monitors (metres), and how much further back.</summary>
        const float UpperRowLift = 0.355f, UpperRowBack = 0.02f;

        /// <summary>
        /// The console's monitors one by one (<see cref="SecurityTerminal.Monitors"/>, <see cref="MonitorRules"/>): the model's
        /// three in an arc on the desk are cut apart (case, stand, screen each), and a row of three more stands over them on
        /// posts behind (for the cameras: a monitor each); each screen gets its frame for a canvas and the glowing screen
        /// material; the kiosk's screen its frame too. A player's body goes through all of it (<see cref="LevelPrefabBuilder.PlayersPass"/>:
        /// the monitors stood in the way into the duct over the terminal). The camera terminal's feed camera and pictures.
        /// </summary>
        internal static void BuildTerminalMonitors(GameObject go, GameObject console, GameObject access, SecurityTerminal terminal, Material screenMat)
        {
            var root = go.transform;
            MeshRenderer Part(string prefix) => console.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith(prefix));
            // as the operator sees them (standing at +Z, looking along −Z): +X is the left
            int Slot(Vector3 p) => p.x > 0.25f ? 0 : p.x < -0.25f ? 2 : 1;
            var cases = SplitPart(root, Part("BodyMonitors"), MonitorRules.Row, Slot, "terminal_monitor_case");
            var stands = SplitPart(root, Part("AccentMonitors"), MonitorRules.Row, Slot, "terminal_monitor_stand");
            var screens = SplitPart(root, Part("EyeScreen"), MonitorRules.Row, Slot, "terminal_monitor_screen");
            var holder = Child(console.transform, "Monitors");
            holder.AddComponent<KeepUnmerged>();
            terminal.Monitors = new GameObject[MonitorRules.MaxMonitors];
            terminal.MonitorScreens = new Renderer[MonitorRules.MaxMonitors];
            terminal.ScreenFrames = new Transform[MonitorRules.MaxMonitors];
            terminal.ScreenSizes = new Vector2[MonitorRules.MaxMonitors];
            // where the seated operator's eyes are: every screen turns to them
            var lowScreens = screens.Where(s => s != null).ToArray();
            float screenZ = lowScreens.Length > 0 ? lowScreens.Average(s => BoundsIn(root, s).center.z) : -0.2f;
            var eye = new Vector3(0f, SeatEyeHeight, screenZ + SeatEyeDistance);
            for (int slot = 0; slot < MonitorRules.MaxMonitors; slot++)
            {
                var monitor = Child(holder.transform, $"Monitor{slot}");
                terminal.Monitors[slot] = monitor;
                int below = slot % MonitorRules.Row;
                MeshRenderer screen;
                if (!MonitorRules.Upper(slot))
                {
                    var pieces = new[] { cases[below], stands[below], screens[below] }.Where(p => p != null).ToArray();
                    foreach (var piece in pieces) piece.transform.SetParent(monitor.transform, true);
                    screen = screens[below];
                    if (screen != null)
                    {
                        // turned about its neck so its screen faces the seat (the model's arc turned them aside); its own tilt stays
                        var c = BoundsIn(root, screen).center;
                        var n = ScreenNormal(root, screen);
                        float yaw = Vector3.SignedAngle(Flat(n), Flat(eye - c), Vector3.up);
                        var neck = stands[below] != null ? BoundsIn(root, stands[below]).center : BoundsIn(root, cases[below] != null ? cases[below] : screen).center;
                        foreach (var piece in pieces) piece.transform.RotateAround(root.TransformPoint(neck), root.up, yaw);
                    }
                }
                else
                {
                    // the row above: the case and the screen of the one under it, lifted and turned to the seat, on a post behind them
                    screen = null;
                    if (screens[below] == null || cases[below] == null) continue;
                    var under = ScreenNormal(root, screens[below]);
                    var lift = Vector3.up * UpperRowLift - Flat(under).normalized * UpperRowBack;
                    GameObject copiedCase = null;
                    foreach (var piece in new[] { cases[below], screens[below] })
                    {
                        var copy = Object.Instantiate(piece.gameObject, monitor.transform, true);
                        copy.name = piece.name.TrimEnd('0', '1', '2') + "Upper";
                        copy.transform.position += root.TransformVector(lift);
                        if (piece == screens[below]) screen = copy.GetComponent<MeshRenderer>();
                        else copiedCase = copy;
                    }
                    var caseCentre = BoundsIn(root, copiedCase.GetComponent<MeshRenderer>()).center;
                    // tipped down to the eyes too (it hangs over them): yaw and pitch, about the case's middle
                    var turn = Quaternion.FromToRotation(ScreenNormal(root, screen), (eye - caseCentre).normalized);
                    foreach (var t in new[] { copiedCase.transform, screen.transform })
                    {
                        t.position = root.TransformPoint(caseCentre + turn * (root.InverseTransformPoint(t.position) - caseCentre));
                        t.rotation = root.rotation * turn * Quaternion.Inverse(root.rotation) * t.rotation;
                    }
                    var facing = Flat(ScreenNormal(root, screen)).normalized;
                    float top = caseCentre.y, bottom = 0.77f;
                    var back = caseCentre - facing * 0.045f;
                    var post = ChamferBox(monitor.transform, "AccentPost", new Vector3(back.x, (top + bottom) / 2f, back.z), new Vector3(0.035f, top - bottom, 0.03f), M("Metal"));
                    post.transform.localRotation = Quaternion.LookRotation(facing, Vector3.up);
                    post.AddComponent<MeshCollider>().sharedMesh = post.GetComponent<MeshFilter>().sharedMesh;
                }
                if (screen == null) continue;
                screen.sharedMaterial = screenMat;
                terminal.MonitorScreens[slot] = screen;
                var (frame, size) = ScreenFrame(root, screen, monitor.transform);
                terminal.ScreenFrames[slot] = frame;
                terminal.ScreenSizes[slot] = size;
            }
            // turned to the seat and with the row above set back on its posts, the monitors reached past the desk's back into the
            // wall behind (12 cm past the footprint): all of them come forward until they are within the desk's back again
            {
                float deskBack = float.MaxValue, monitorsBack = float.MaxValue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // (the renderer's own box in the world, as the footprint check takes it: a turned monitor's box is wider than its mesh's)
                    var wb = r.bounds;
                    float z = float.MaxValue;
                    for (int k = 0; k < 8; k++)
                        z = Mathf.Min(z, root.InverseTransformPoint(wb.center + Vector3.Scale(wb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))).z);
                    if (r.transform.IsChildOf(holder.transform)) monitorsBack = Mathf.Min(monitorsBack, z);
                    else deskBack = Mathf.Min(deskBack, z);
                }
                if (deskBack < float.MaxValue && monitorsBack < deskBack)
                    holder.transform.position += root.TransformVector(Vector3.forward * (deskBack - monitorsBack + 0.005f));
            }
            foreach (var c in holder.GetComponentsInChildren<MeshCollider>(true)) LevelPrefabBuilder.PlayersPass(c);

            var kiosk = access.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("EyeScreen"));
            if (kiosk != null)
            {
                var (frame, size) = ScreenFrame(root, kiosk, kiosk.transform);
                terminal.KioskFrame = frame;
                terminal.KioskSize = size;
            }

            // the camera terminal's pictures: a small camera put at each lens in turn, on for a frame (SecurityTerminal.Feed)
            var feed = Child(root, "FeedCamera").AddComponent<Camera>();
            feed.enabled = false;
            feed.fieldOfView = 72f;
            feed.nearClipPlane = 0.05f;
            feed.farClipPlane = 30f;
            feed.depth = -20f;
            feed.allowHDR = false;
            feed.allowMSAA = false;
            feed.cullingMask = ~((1 << 1) | (1 << 5) | (1 << LevelMetrics.WorldTextLayer)); // (no UI, no world-space text, no live mirror's view: TransparentFX)
            var data = feed.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            terminal.FeedCamera = feed;
            terminal.Feeds = FeedTextures();
        }

        /// <summary>
        /// The map terminal's camera (<see cref="UI.TerminalScreens.MapCamera"/>): orthographic, sees only the WorldText layer
        /// (the map canvases, drawn far below the house), off — switched on for a frame per floor; and its render textures
        /// (one per floor monitor), saved once under Art/Textures/Screens/Maps.
        /// </summary>
        internal static void MapCameraFor(Transform holder, UI.TerminalScreens screens)
        {
            var cam = Child(holder, "MapCamera").AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = 0.15f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 3f;
            cam.depth = -21f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UI.UiPalette.PaperDim;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.cullingMask = 1 << LevelMetrics.WorldTextLayer;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            screens.MapCamera = cam;
            string dir = Root + "/Art/Textures/Screens/Maps";
            EnsureFolder(dir);
            screens.MapFeeds = new RenderTexture[MonitorRules.MaxMapFloors];
            for (int i = 0; i < screens.MapFeeds.Length; i++)
            {
                string path = $"{dir}/map{i}.renderTexture";
                var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
                if (rt == null)
                {
                    rt = new RenderTexture(640, 384, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        name = $"map{i}", useMipMap = false, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    };
                    AssetDatabase.CreateAsset(rt, path);
                }
                screens.MapFeeds[i] = rt;
            }
        }

        /// <summary>A toggle lever at rest, as the panel holds it: out of the face (+Z) and 25° up.</summary>
        static readonly Vector3 LeverRest = new Vector3(0f, Mathf.Sin(25f * Mathf.Deg2Rad), Mathf.Cos(25f * Mathf.Deg2Rad));

        /// <summary>
        /// A lever's two ends in <paramref name="root"/>'s space, from its mesh: the foot (the thin end, in the socket — the
        /// lowest part of the model's lever, which rises from it) and the tip (the far end from the foot).
        /// </summary>
        static (Vector3 foot, Vector3 tip) LeverEnds(Transform root, MeshRenderer lever)
        {
            var mesh = lever.GetComponent<MeshFilter>().sharedMesh;
            var m = root.worldToLocalMatrix * lever.transform.localToWorldMatrix;
            var points = mesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
            float low = points.Min(p => p.y);
            var foot = Vector3.zero;
            int n = 0;
            foreach (var p in points)
                if (p.y < low + 0.012f) { foot += p; n++; }
            foot /= Mathf.Max(1, n);
            float far = points.Max(p => (p - foot).sqrMagnitude);
            var tip = Vector3.zero;
            n = 0;
            foreach (var p in points)
                if ((p - foot).sqrMagnitude > far * 0.85f) { tip += p; n++; }
            tip /= Mathf.Max(1, n);
            return (foot, tip);
        }

        /// <summary>The camera terminal's pictures (one per monitor), render textures saved once under Art/Textures/Screens/Feeds.</summary>
        static RenderTexture[] FeedTextures()
        {
            string dir = Root + "/Art/Textures/Screens/Feeds";
            EnsureFolder(dir);
            var feeds = new RenderTexture[MonitorRules.MaxMonitors];
            for (int i = 0; i < feeds.Length; i++)
            {
                string path = $"{dir}/feed{i}.renderTexture";
                var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
                if (rt == null)
                {
                    rt = new RenderTexture(320, 200, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        name = $"feed{i}", useMipMap = false, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    };
                    AssetDatabase.CreateAsset(rt, path);
                }
                feeds[i] = rt;
            }
            return feeds;
        }

        /// <summary>
        /// A vault panel's face cut into what moves and lights (<see cref="VaultConsole"/>): the dial's knob on a pivot of its
        /// own; the four toggles of the switch box, each on a pivot at its base, and the lamp over each; the nine keys of the
        /// keypad, by rows from the top left as the player sees them (from +Z: +X is their left); and a strip of LEDs under
        /// every face (the numbers found, the steps repeated).
        /// </summary>
        internal static void BuildVaultFaces(GameObject root, VaultConsole console)
        {
            var t = root.transform;
            MeshRenderer In(GameObject face, string prefix) => face.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith(prefix));
            // the dial: its knob (the Trim part) turns about its own middle, along +Z
            var knob = In(console.Faces[0], "Trim");
            if (knob != null)
            {
                var pivot = Child(knob.transform.parent, "Knob");
                pivot.transform.position = t.TransformPoint(BoundsIn(t, knob).center);
                pivot.transform.rotation = t.rotation;
                knob.transform.SetParent(pivot.transform, true);
                console.Knob = pivot.transform;
            }
            // the switches: four levers (Trim) and four lamps (EyeB), left to right
            var bats = In(console.Faces[1], "Trim");
            var lamps = In(console.Faces[1], "EyeB");
            if (bats != null && lamps != null)
            {
                var span = BoundsIn(t, bats);
                const int toggles = 4;
                var levers = SplitPart(t, bats, toggles, p => Strip(span.max.x - p.x, 0f, span.size.x, toggles), "vault_switch_lever");
                var lampSpan = BoundsIn(t, lamps);
                var glows = SplitPart(t, lamps, toggles, p => Strip(lampSpan.max.x - p.x, 0f, lampSpan.size.x, toggles), "vault_switch_lamp");
                console.Toggles = new Transform[toggles];
                console.ToggleLamps = new Renderer[toggles];
                for (int k = 0; k < toggles; k++)
                {
                    if (levers[k] != null)
                    {
                        // the model's levers lean back into the box (flat against it, the tips in the wall): each is stood up
                        // out of the face — pointing out and a little up, as a toggle at rest — about its foot in the socket,
                        // and pivots there about the face's X (VaultConsole flips it down and back)
                        var (foot, tip) = LeverEnds(t, levers[k]);
                        var pivot = Child(levers[k].transform.parent, $"Toggle{k}");
                        pivot.transform.position = t.TransformPoint(foot);
                        pivot.transform.rotation = t.rotation;
                        var up = Quaternion.FromToRotation((tip - foot).normalized, LeverRest);
                        var lever = levers[k].transform;
                        lever.position = t.TransformPoint(foot + up * (t.InverseTransformPoint(lever.position) - foot));
                        lever.rotation = t.rotation * up * Quaternion.Inverse(t.rotation) * lever.rotation;
                        lever.SetParent(pivot.transform, true);
                        console.Toggles[k] = pivot.transform;
                    }
                    if (glows[k] != null) glows[k].sharedMaterial = M("LockLamp");
                    console.ToggleLamps[k] = glows[k];
                }
            }
            // the keypad: its three glow parts (EyeA, EyeB, EyeC) hold three keys each — cut into the nine by a 3 x 3 grid
            var keyParts = new[] { "EyeA", "EyeB", "EyeC" }.Select(p => In(console.Faces[2], p)).Where(r => r != null).ToArray();
            console.Keys = new Renderer[VaultConsoleRules.Keys];
            if (keyParts.Length > 0)
            {
                var grid = BoundsIn(t, keyParts[0]);
                foreach (var r in keyParts) grid.Encapsulate(BoundsIn(t, r));
                int Cell(Vector3 p) => Strip(grid.max.y - p.y, 0f, grid.size.y, 3) * 3 + Strip(grid.max.x - p.x, 0f, grid.size.x, 3);
                foreach (var part in keyParts)
                {
                    string name = part.name;
                    var keys = SplitPart(t, part, VaultConsoleRules.Keys, Cell, "vault_key_" + name.ToLowerInvariant());
                    for (int k = 0; k < keys.Length; k++)
                    {
                        if (keys[k] == null) continue;
                        keys[k].name = $"EyeKey{k}";
                        keys[k].sharedMaterial = M("LockLamp");
                        console.Keys[k] = keys[k];
                    }
                }
            }
            // the LEDs: a steel strip under the faces, six lamps in it
            ChamferBox(t, "LedBar", new Vector3(0f, -0.345f, 0.02f), new Vector3(0.27f, 0.045f, 0.04f), M("Metal"));
            console.Leds = new Renderer[6];
            for (int i = 0; i < console.Leds.Length; i++)
                console.Leds[i] = Cube(t, $"EyeLed{i}", new Vector3((2.5f - i) * 0.04f, -0.345f, 0.042f), new Vector3(0.022f, 0.022f, 0.006f), M("LockLamp"), false).GetComponent<Renderer>();
        }
    }
}
