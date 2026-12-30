using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A hospital's wayfinding (<see cref="Wayfinding"/>): each department's stripe paint (<see cref="Configs.StyleKit.UnitBands"/>),
    /// the sign hung at a corridor fork (<see cref="WaySign"/>) and the floor number in a stairwell (<see cref="FloorSign"/>).
    /// The colours are here once: the stripe on the wall and the swatch on the signs are the same department's.
    /// </summary>
    internal static class WayfindingBuilder
    {
        /// <summary>
        /// Each department's colour, indexed by <see cref="HospitalUnit"/> (None: none): a hospital's own palette of washable
        /// paints, as far apart as the eye tells them under the corridor lamps.
        /// </summary>
        static readonly string[] UnitHex = { null, "5E9E62", "8A6FB8", "A9834A", "B8483E", "4F86C6", "C46B92", "2F9A93", "C9A93C", "7D858F" };

        /// <summary>The swatch of the stairs' row (the exit signs' green is the way out's).</summary>
        static readonly Color StairsColour = new(0.93f, 0.93f, 0.9f), ExitColour = new(0.25f, 0.78f, 0.38f);

        static string PaintOf(int unit) => $"Paint_Unit_{(HospitalUnit)unit}";

        static Color ColourOf(int unit) => ColorUtility.TryParseHtmlString("#" + UnitHex[unit], out var c) ? c : Color.grey;

        /// <summary>The departments' stripe paints (with the style kit's other paints).</summary>
        internal static void BuildPaints()
        {
            for (int u = 1; u < UnitHex.Length; u++) SurfacesBuilder.WallPaint(PaintOf(u), UnitHex[u], 0.6f);
        }

        /// <summary>The stripe paints for a style kit, indexed by <see cref="HospitalUnit"/>.</summary>
        internal static Material[] Bands()
        {
            var bands = new Material[UnitHex.Length];
            for (int u = 1; u < UnitHex.Length; u++) bands[u] = StyleKitBuilder.K(PaintOf(u));
            return bands;
        }

        // ---------------------------------------------------------------- the designs

        /// <summary>A design's letters: their colour, the paler one of the lesser words, and the shadow that lifts them off the plate.</summary>
        readonly struct Letters
        {
            public readonly Color Ink, Faint, Under;
            public Letters(Color ink, Color faint, float under) { Ink = ink; Faint = faint; Under = new Color(0f, 0f, 0f, under); }
        }

        static Letters LettersOf(SignDesign d) => d == SignDesign.Steel
            ? new Letters(new Color(0.09f, 0.1f, 0.11f), new Color(0.24f, 0.25f, 0.27f), 0.12f)
            : new Letters(new Color(0.95f, 0.95f, 0.92f), new Color(0.84f, 0.85f, 0.84f), 0.35f);

        /// <summary>
        /// A design's panel: the house's handrail (FamiliesBuilder, Clinic_Rail…) somewhat darker, so that pale letters read on
        /// it; a satin grey paint for the houses with steel rails (a bare metal sheet mirrored a dim corridor and its dark letters
        /// were lost on it).
        /// </summary>
        static Material PanelOf(SignDesign d) => d switch
        {
            SignDesign.Blue => Mat("Props", "SignBlue", new Color(0.2f, 0.33f, 0.45f), smoothness: 0.5f),
            SignDesign.Steel => Mat("Props", "SignSatin", new Color(0.74f, 0.745f, 0.735f), smoothness: 0.5f),
            SignDesign.Sage => Mat("Props", "SignSage", new Color(0.33f, 0.42f, 0.31f), smoothness: 0.5f),
            SignDesign.Claret => Mat("Props", "SignClaret", new Color(0.47f, 0.22f, 0.24f), smoothness: 0.5f),
            _ => Mat("Props", "SignTeal", new Color(0.17f, 0.44f, 0.45f), smoothness: 0.5f),
        };

        /// <summary>Panels in an aluminium frame; the others but the grey sheet have round corners.</summary>
        static bool Framed(SignDesign d) => d is SignDesign.Blue or SignDesign.Claret;

        static Material Black => Mat("Props", "SignBlack", new Color(0.09f, 0.09f, 0.1f), smoothness: 0.55f);
        static Material Aluminium => Mat("Props", "SignAluminium", new Color(0.74f, 0.75f, 0.76f), smoothness: 0.55f);
        static Material Paper => Mat("Props", "SignPaper", new Color(0.86f, 0.845f, 0.79f), smoothness: 0.15f);

        /// <summary>The signs' materials, made before the surface sets and the families that dress them.</summary>
        internal static void BuildMaterials()
        {
            _ = (Black, Aluminium, Paper);
            foreach (SignDesign d in System.Enum.GetValues(typeof(SignDesign))) _ = PanelOf(d);
        }

        // ---------------------------------------------------------------- what is printed on them and what lies on them

        /// <summary>The letters' material: lit by the room as the plate under them, scratched where it is (Art/Shaders/SignInk.shader).</summary>
        static Material Ink3D()
        {
            const string path = MaterialsDir + "/Props/SignInk.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Stealth/SignInk"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_WearMap", FamiliesBuilder.Tex($"{SurfacesBuilder.SurfaceTextures}/wear.png"));
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); // (matt ink)
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 4; // (over the dust, under what was done to it: MarkOf)
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A mark's material (its picture — Tools/Art/generate_sign_marks.py), drawn in this order: the pale place on the wall, a plate's shade, dust; then the letters; then what was done to them.</summary>
        static Material MarkOf(string mark)
        {
            var m = FamiliesBuilder.DecalMaterial($"Dc_wall_sign_{mark}", $"{Root}/Art/Textures/Covers/sign_{mark}.png", 0.2f, clip: false);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + mark switch { "patch" => 0, "shadow" => 1, "dust" => 2, _ => 6 }; // (never under it: a queue below is a solid thing's, and merges)
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// A mark <paramref name="w"/> × <paramref name="h"/> metres facing +Z at <paramref name="at"/>. With an
        /// <paramref name="edge"/> its picture is cut in nine: a border that wide keeps its size (the picture's 40 of 160 pixels).
        /// </summary>
        static GameObject Mark(Transform parent, string mark, Vector3 at, float w, float h, float edge = 0f, bool shown = true)
        {
            var go = new GameObject(char.ToUpperInvariant(mark[0]) + mark.Substring(1));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            float[] xs = edge > 0f ? new[] { 0f, edge, w - edge, w } : new[] { 0f, w }, ys = edge > 0f ? new[] { 0f, edge, h - edge, h } : new[] { 0f, h };
            float[] cuts = edge > 0f ? new[] { 0f, 0.25f, 0.75f, 1f } : new[] { 0f, 1f };
            int n = xs.Length;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            var normals = new Vector3[n * n];
            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int k = i + j * n;
                    verts[k] = new Vector3(xs[i] - w / 2f, ys[j] - h / 2f, 0f);
                    uvs[k] = new Vector2(1f - cuts[i], cuts[j]); // (whoever looks at it has +X on the left)
                    normals[k] = Vector3.forward;
                    if (i + 1 < n && j + 1 < n) tris.AddRange(new[] { k, k + 1, k + n + 1, k, k + n + 1, k + n });
                }
            var mesh = new Mesh { name = $"mark_{w:0.###}x{h:0.###}_{edge:0.###}".Replace(',', '.'), vertices = verts, uv = uvs, normals = normals };
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            EnsureFolder(GeneratedDir);
            go.AddComponent<MeshFilter>().sharedMesh = FeaturesBuilder.SaveMesh(mesh, $"{GeneratedDir}/{mesh.name}.asset");
            go.AddComponent<MeshRenderer>().sharedMaterial = MarkOf(mark);
            go.SetActive(shown);
            return go;
        }

        /// <summary>The soft shade of a plate <paramref name="w"/> × <paramref name="h"/> on its wall, a little lower than the plate: the lamps are above.</summary>
        static void Shadow(Transform parent, float w, float h) => Mark(parent, "shadow", new Vector3(0f, -0.005f, 0.0014f), w + 0.06f, h + 0.06f, 0.04f);


        /// <summary>The aluminium frame's rail, and a steel plate's black end, across (metres).</summary>
        const float Rail = 0.012f, End = 0.026f;

        /// <summary>
        /// A plate on a wall (+Z), <paramref name="w"/> × <paramref name="h"/> metres: a panel sunk in a frame of rails
        /// with a screw in each corner; a grey sheet over a black panel that shows at its two ends; a panel with
        /// round corners. Returns how far off the wall its letters are.
        /// </summary>
        static float WallPlate(Transform root, SignDesign design, float w, float h)
        {
            switch (design)
            {
                case SignDesign.Blue or SignDesign.Claret:
                    const float deep = 0.014f, panel = 0.008f;
                    ChamferBox(root, "Board", new Vector3(0f, 0f, panel / 2f), new Vector3(w - Rail, h - Rail, panel), PanelOf(design), 0.001f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        ChamferBox(root, "FrameRail", new Vector3(0f, s * (h - Rail) / 2f, deep / 2f), new Vector3(w, Rail, deep), Aluminium, 0.002f);
                        ChamferBox(root, "FrameSide", new Vector3(s * (w - Rail) / 2f, 0f, deep / 2f), new Vector3(Rail, h - 2f * Rail, deep), Aluminium, 0.002f);
                        foreach (float t in new[] { -1f, 1f })
                            Rounded(root, "Screw", new Vector3(s * (w / 2f - 0.026f), t * (h / 2f - 0.026f), panel), 0.011f, 0.011f, 0.003f, 0.0055f, Aluminium);
                    }
                    return panel + 0.0015f;
                case SignDesign.Steel:
                    const float back = 0.006f, sheet = 0.01f;
                    Rounded(root, "Board", Vector3.zero, w, h, back, 0.016f, Black);
                    ChamferBox(root, "Sheet", new Vector3(0f, 0f, sheet / 2f), new Vector3(w - 2f * End, h + 0.004f, sheet), PanelOf(design), 0.0015f);
                    return sheet + 0.0015f;
                default:
                    Rounded(root, "Board", Vector3.zero, w, h, 0.01f, 0.014f, PanelOf(design));
                    return 0.0115f;
            }
        }

        /// <summary>A plate <paramref name="deep"/> thick standing on z = 0 (its face at +Z) with round corners and a bevelled edge.</summary>
        static void Rounded(Transform root, string name, Vector3 at, float w, float h, float deep, float radius, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = RoundedMesh(w, h, deep, radius);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Mesh RoundedMesh(float w, float h, float deep, float radius)
        {
            const int Arc = 6;
            float bevel = Mathf.Min(0.0015f, deep * 0.4f);
            // round the plate from +x towards +y: each point's way out and its corner's middle
            var middles = new System.Collections.Generic.List<Vector2>();
            var outs = new System.Collections.Generic.List<Vector2>();
            for (int k = 0; k < 4; k++)
                for (int i = 0; i <= Arc; i++)
                {
                    float a = (k + (float)i / Arc) * Mathf.PI / 2f;
                    outs.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
                    middles.Add(new Vector2((k is 0 or 3 ? 1f : -1f) * (w / 2f - radius), (k is 0 or 1 ? 1f : -1f) * (h / 2f - radius)));
                }
            int n = outs.Count;
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            void Ring(float r, float z, System.Func<Vector2, Vector3> normal)
            {
                for (int i = 0; i < n; i++)
                {
                    var p = middles[i] + outs[i] * r;
                    verts.Add(new Vector3(p.x, p.y, z));
                    normals.Add(normal(outs[i]));
                    uvs.Add(new Vector2(p.x + w / 2f, p.y + h / 2f + (deep - z)));
                }
            }
            void Band(int a, int b) // (ring a behind ring b, facing outwards)
            {
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    tris.AddRange(new[] { a + i, a + j, b + i, a + j, b + j, b + i });
                }
            }
            Ring(radius - bevel, deep, _ => Vector3.forward); // the face
            for (int i = 1; i + 1 < n; i++) tris.AddRange(new[] { 0, i, i + 1 });
            Ring(radius - bevel, deep, o => new Vector3(o.x, o.y, 1f).normalized); // its bevel
            Ring(radius, deep - bevel, o => new Vector3(o.x, o.y, 1f).normalized);
            Band(2 * n, n);
            Ring(radius, deep - bevel, o => new Vector3(o.x, o.y, 0f)); // the edge
            Ring(radius, 0f, o => new Vector3(o.x, o.y, 0f));
            Band(4 * n, 3 * n);
            var mesh = new Mesh { name = $"plate_{w:0.###}x{h:0.###}x{deep:0.####}_{radius:0.####}".Replace(',', '.') };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            EnsureFolder(GeneratedDir);
            return FeaturesBuilder.SaveMesh(mesh, $"{GeneratedDir}/{mesh.name}.asset");
        }

        /// <summary>A text of a sign: its letters stand off the plate a hair (a shadow under them).</summary>
        static Text Lettering(RectTransform rt, int size, TextAnchor anchor, PaperBuilder.Face face, Letters letters, bool faint = false)
        {
            var t = Ink(rt, "", size, anchor, face, faint ? letters.Faint : letters.Ink);
            t.material = Ink3D();
            var under = t.gameObject.AddComponent<Shadow>();
            under.effectColor = letters.Under;
            under.effectDistance = new Vector2(0.8f, -1.2f);
            under.useGraphicAlpha = true; // (a letter that came off has none)
            return t;
        }

        // ---------------------------------------------------------------- the signs

        /// <summary>
        /// A sign hung from the ceiling across a corridor: two rods, a plate 1 m wide of the house's design (its panel scaled to
        /// its rows, the pivot at its top edge) and on its +Z face a world canvas — the floor, then rows of a colour swatch,
        /// an arrow, a name and the numbers of its rooms. No collider, no shadow.
        /// </summary>
        internal static GameObject BuildWaySign(SignDesign design)
        {
            var go = new GameObject("WaySign");
            var sign = go.AddComponent<WaySign>();
            var letters = LettersOf(design);
            float w = Wayfinding.PostHalfWidth * 2f, rod = LevelMetrics.WallHeight - Wayfinding.PostTop;
            float full = WaySign.HeadHeight + Wayfinding.MaxRows * WaySign.RowHeight;
            const float thick = 0.018f, proud = 0.026f;
            foreach (float s in new[] { -1f, 1f })
                ChamferBox(go.transform, "Rod", new Vector3(s * (w / 2f - 0.12f), (rod + 0.012f) / 2f, 0f), new Vector3(0.012f, rod + 0.012f, 0.012f), Mat("Props", "WaySignRod", new Color(0.62f, 0.63f, 0.64f), smoothness: 0.5f), 0.002f);
            var plate = new GameObject("Plate").transform;
            plate.SetParent(go.transform, false);
            sign.Plate = plate;
            float side = Framed(design) ? Rail : design == SignDesign.Steel ? End : 0f;
            ChamferBox(plate, "Board", new Vector3(0f, -0.5f, 0f), new Vector3(w - 2f * side, 1f, thick), PanelOf(design), 0.002f);
            if (side > 0f)
                foreach (float s in new[] { -1f, 1f })
                    ChamferBox(plate, "Side", new Vector3(s * (w - side) / 2f, -0.5f, 0f), new Vector3(side, 1f, proud), Framed(design) ? Aluminium : Black, 0.002f);
            sign.Dust = Mark(plate, "dust", new Vector3(0f, -0.5f, thick / 2f + 0.0008f), w - 2f * side, 1f, shown: false);
            plate.localScale = new Vector3(1f, full, 1f);
            if (design != SignDesign.Steel)
            {
                // the frame's rails above and below; a sign with round corners has a satin bar under it alone
                sign.Foot = new GameObject("Foot").transform;
                sign.Foot.SetParent(go.transform, false);
                sign.Foot.localPosition = new Vector3(0f, -full, 0f);
                float bar = Framed(design) ? Rail : 0.016f;
                ChamferBox(sign.Foot, "Rail", new Vector3(0f, -bar / 2f, 0f), new Vector3(w, bar, proud), Aluminium, 0.002f);
                if (Framed(design)) ChamferBox(go.transform, "Head", new Vector3(0f, bar / 2f, 0f), new Vector3(w, bar, proud), Aluminium, 0.002f);
            }
            LevelLightBuilder.NoShadows(go);

            const float mm = 1000f;
            float edge = side * mm;
            var face = WorldFace(go.transform, "Face", new Vector2(w * mm, full * mm), new Vector3(0f, 0f, thick / 2f + 0.0015f), TopCenter);
            sign.Floor = Lettering(R(face, "Floor", TopLeft, TopLeft, new Vector2(edge + 40f, -10f), new Vector2(600f, 58f)), 40, TextAnchor.MiddleLeft, PaperBuilder.Face.Caps, letters, faint: true);
            int n = Wayfinding.MaxRows;
            sign.Names = new Text[n];
            sign.Numbers = new Text[n];
            sign.Swatches = new Image[n];
            sign.Arrows = new Image[n];
            for (int i = 0; i < n; i++)
            {
                float y = -(WaySign.HeadHeight + i * WaySign.RowHeight) * mm, high = WaySign.RowHeight * mm;
                sign.Swatches[i] = Printed(R(face, $"Swatch{i}", TopLeft, TopLeft, new Vector2(edge + 12f, y - 6f), new Vector2(14f, high - 12f)), Color.white);
                sign.Arrows[i] = Printed(R(face, $"Arrow{i}", TopLeft, Center, new Vector2(edge + 66f, y - high / 2f), new Vector2(46f, 46f)), letters.Ink, S("WayArrow"));
                sign.Names[i] = Lettering(R(face, $"Name{i}", TopLeft, TopLeft, new Vector2(edge + 108f, y), new Vector2(590f - 2f * edge, high)), 44, TextAnchor.MiddleLeft, PaperBuilder.Face.Bold, letters);
                Fit(sign.Names[i], 30, 44);
                sign.Numbers[i] = Lettering(R(face, $"Numbers{i}", TopRight, TopRight, new Vector2(-edge - 26f, y), new Vector2(250f, high)), 44, TextAnchor.MiddleRight, PaperBuilder.Face.Bold, letters);
                sign.Numbers[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            sign.UnitColours = UnitColours();
            sign.Trace = TraceOf(letters);
            sign.StairsColour = design == SignDesign.Steel ? letters.Faint : StairsColour;
            sign.ExitColour = ExitColour;
            Reach(go, 45f, 1.6f); // (read down the whole of a corridor, and across the light court)
            return go;
        }

        /// <summary>
        /// A floor's number on a stairwell's wall: a plate 42 × 40 cm of the house's design (+Z), a big number and the word
        /// «floor» under it on a world canvas. No collider, no shadow.
        /// </summary>
        internal static GameObject BuildFloorSign(SignDesign design)
        {
            var go = new GameObject("FloorSign");
            var sign = go.AddComponent<FloorSign>();
            var letters = LettersOf(design);
            float w = Wayfinding.PlateHalfWidth * 2f, h = Wayfinding.PlateHalfHeight * 2f;
            float off = WallPlate(go.transform, design, w, h);
            Shadow(go.transform, w, h);
            LevelLightBuilder.NoShadows(go);
            const float mm = 1000f;
            var face = WorldFace(go.transform, "Face", new Vector2(w * mm, h * mm), new Vector3(0f, 0f, off), Center);
            sign.Number = Lettering(R(face, "Number", Center, Center, new Vector2(0f, 40f), new Vector2(w * mm, 280f)), 240, TextAnchor.MiddleCenter, PaperBuilder.Face.Bold, letters);
            sign.Number.horizontalOverflow = HorizontalWrapMode.Overflow;
            sign.Number.verticalOverflow = VerticalWrapMode.Overflow;
            sign.Word = Lettering(R(face, "Word", Center, Center, new Vector2(0f, -132f), new Vector2(w * mm, 70f)), 52, TextAnchor.MiddleCenter, PaperBuilder.Face.Caps, letters, faint: true);
            Reach(go, 24f, 0.75f);
            return go;
        }

        /// <summary>
        /// The plate by a room's door, 40 × 26 cm of the house's design (+Z): a big number, the room's name under it (two lines at
        /// most, smaller where it is long) and its department's colour — a line under the name in a frame, down the left end on the grey sheet,
        /// across the foot of round corners. Under it the doctor's name, on the wall the shade it throws, and all that may have happened to
        /// it (put away until <see cref="RoomPlate"/> shows it). No collider, no shadow map.
        /// </summary>
        internal static GameObject BuildRoomPlate(SignDesign design)
        {
            var go = new GameObject("RoomPlate");
            var plate = go.AddComponent<RoomPlate>();
            var letters = LettersOf(design);
            const float w = RoomPlates.HalfWidth * 2f, h = RoomPlates.HalfHeight * 2f, mm = 1000f;
            var board = new GameObject("Plate").transform;
            board.SetParent(go.transform, false);
            plate.Plate = board;
            float off = WallPlate(board, design, w, h);
            Shadow(board, w, h);
            float on = off - 0.0007f, over = off + 0.0008f;
            plate.Dust = Mark(board, "dust", new Vector3(0f, 0f, on), w - 0.02f, h - 0.02f, shown: false);
            plate.Crack = Mark(board, "crack", new Vector3(0f, 0f, over), w - 0.026f, h - 0.026f, shown: false);
            plate.Crossed = Mark(board, "cross", new Vector3(0f, 0f, over), w, h, shown: false);
            plate.Stamped = Mark(board, "stamp", new Vector3(-0.1f, 0.03f, over), 0.15f, 0.15f, shown: false);
            plate.Stamped.transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
            plate.Patch = Mark(go.transform, "patch", new Vector3(0f, 0f, 0.0007f), w + 0.04f, h + 0.04f, shown: false);
            plate.Trace = TraceOf(letters);
            (plate.NamePlate, plate.PlateName) = NameUnder(go.transform, design, letters, card: false);
            (plate.NameCard, plate.CardName) = NameUnder(go.transform, design, letters, card: true);
            LevelLightBuilder.NoShadows(go);
            var face = WorldFace(board, "Face", new Vector2(w * mm, h * mm), new Vector3(0f, 0f, off), Center);
            var (strip, stripSize) = design switch
            {
                SignDesign.Blue or SignDesign.Claret => (new Vector2(0f, -102f), new Vector2(290f, 10f)),
                SignDesign.Steel => (new Vector2(-w * mm / 2f + End * mm + 14f, 0f), new Vector2(12f, h * mm - 28f)),
                _ => (new Vector2(0f, -h * mm / 2f + 28f), new Vector2(w * mm - 2f, 20f)),
            };
            var (middle, wide, row) = design switch
            {
                SignDesign.Blue or SignDesign.Claret => (0f, 340f, TextAnchor.MiddleCenter),
                SignDesign.Steel => (3f, 294f, TextAnchor.MiddleRight),
                _ => (4f, 344f, TextAnchor.MiddleLeft),
            };
            plate.Strip = Printed(R(face, "Strip", Center, Center, strip, stripSize), Color.grey);
            plate.Number = Lettering(R(face, "Number", Center, Center, new Vector2(middle, 58f), new Vector2(wide, 120f)), 108, row, PaperBuilder.Face.Bold, letters);
            plate.Number.horizontalOverflow = HorizontalWrapMode.Overflow;
            plate.Number.verticalOverflow = VerticalWrapMode.Overflow;
            var under = row switch { TextAnchor.MiddleCenter => TextAnchor.UpperCenter, TextAnchor.MiddleRight => TextAnchor.UpperRight, _ => TextAnchor.UpperLeft };
            plate.Title = Lettering(R(face, "Title", Center, Center, new Vector2(middle, -44f), new Vector2(wide, 92f)), 44, under, PaperBuilder.Face.Bold, letters);
            Fit(plate.Title, 28, 44);
            plate.UnitColours = UnitColours();
            Reach(go, 18f, 0.75f);
            return go;
        }

        /// <summary>Whose room it is, under its plate: a strip of the plate's own make, or a paper card written by hand in an aluminium holder.</summary>
        static (GameObject, Text) NameUnder(Transform root, SignDesign design, Letters letters, bool card)
        {
            float w = card ? 0.25f : RoomPlates.HalfWidth * 2f, h = card ? 0.066f : 0.05f;
            const float mm = 1000f;
            var go = new GameObject(card ? "NameCard" : "NamePlate");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, -RoomPlates.HalfHeight - 0.012f - h / 2f, 0f);
            float off = card ? 0.0045f : 0.0075f;
            if (card)
            {
                ChamferBox(go.transform, "Holder", new Vector3(0f, 0f, 0.0015f), new Vector3(w, h, 0.003f), Aluminium, 0.0006f);
                ChamferBox(go.transform, "Paper", new Vector3(0f, 0f, 0.0032f), new Vector3(w - 0.012f, h - 0.006f, 0.0012f), Paper, 0.0002f);
                foreach (float s in new[] { -1f, 1f }) ChamferBox(go.transform, "Lip", new Vector3(0f, s * (h / 2f - 0.003f), 0.003f), new Vector3(w, 0.006f, 0.006f), Aluminium, 0.001f);
            }
            else ChamferBox(go.transform, "Strip", new Vector3(0f, 0f, 0.003f), new Vector3(w, h, 0.006f), PanelOf(design), 0.001f);
            Shadow(go.transform, w, h);
            var face = WorldFace(go.transform, "Face", new Vector2(w * mm, h * mm), new Vector3(0f, 0f, off), Center);
            var row = card || Framed(design) ? TextAnchor.MiddleCenter : design == SignDesign.Steel ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            var box = R(face, "Name", Center, Center, Vector2.zero, new Vector2(w * mm - (card ? 24f : 56f), h * mm - 4f));
            Text name;
            if (card)
            {
                name = Ink(box, "", 40, row, PaperBuilder.Face.Hand, new Color(0.1f, 0.13f, 0.3f)); // (a ballpoint)
                name.material = Ink3D();
            }
            else name = Lettering(box, 34, row, PaperBuilder.Face.Bold, letters);
            Fit(name, 22, card ? 40 : 34);
            go.SetActive(false);
            return (go, name);
        }

        /// <summary>What a letter that came off leaves on the plate.</summary>
        static Color TraceOf(Letters letters) => new(letters.Ink.r, letters.Ink.g, letters.Ink.b, 0.16f);

        /// <summary>A name that stays in its box: wrapped, smaller where it is long.</summary>
        static void Fit(Text t, int least, int most)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = least;
            t.resizeTextMaxSize = most;
        }

        static Color[] UnitColours()
        {
            var colours = new Color[UnitHex.Length];
            for (int u = 1; u < UnitHex.Length; u++) colours[u] = ColourOf(u);
            return colours;
        }

        /// <summary>A world canvas facing +Z (a canvas faces its −Z: turned round) in millimetres: drawn with the scene, lit by the room (its texts wear <see cref="Ink3D"/>).</summary>
        static RectTransform WorldFace(Transform parent, string name, Vector2 size, Vector3 at, Vector2 pivot)
        {
            var face = new GameObject(name, typeof(RectTransform));
            face.transform.SetParent(parent, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent; // (its light needs them)
            face.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)face.transform;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = at;
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return rt;
        }

        /// <summary>A picture on a sign: lit as its letters.</summary>
        static Image Printed(RectTransform rt, Color colour, Sprite sprite = null)
        {
            var i = Img(rt, colour, sprite);
            i.material = Ink3D();
            return i;
        }

        /// <summary>All its canvases and marks drawn only within these metres and storeys (<see cref="SignReach"/>).</summary>
        static void Reach(GameObject go, float metres, float storeys)
        {
            var reach = go.AddComponent<SignReach>();
            reach.Faces = go.GetComponentsInChildren<Canvas>(true);
            reach.Marks = System.Array.FindAll(go.GetComponentsInChildren<MeshRenderer>(true), r => r.sharedMaterial.name.StartsWith("Dc_wall_sign_", System.StringComparison.Ordinal));
            (reach.HideBeyond, reach.Storeys) = (metres, storeys);
        }
    }
}
