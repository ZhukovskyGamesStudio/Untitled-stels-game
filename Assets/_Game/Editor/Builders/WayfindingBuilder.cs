using Stealth.Level;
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
        static readonly Color PlateColour = new(0.13f, 0.17f, 0.23f), Lettering = new(0.93f, 0.94f, 0.92f), Faint = new(0.7f, 0.74f, 0.78f);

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

        /// <summary>
        /// A sign hung from the ceiling across a corridor: two rods, a dark enamel plate 1 m wide (its frame scaled to its
        /// rows, the pivot at its top edge) and on its +Z face a world canvas — the floor, then rows of a colour swatch, a name
        /// and an arrow. No collider, no shadow.
        /// </summary>
        internal static GameObject BuildWaySign()
        {
            var go = new GameObject("WaySign");
            var sign = go.AddComponent<WaySign>();
            float w = Wayfinding.PostHalfWidth * 2f, rod = LevelMetrics.WallHeight - Wayfinding.PostTop;
            const float thick = 0.025f;
            var plateMat = Mat("Props", "WaySignPlate", PlateColour, smoothness: 0.45f);
            var steel = Mat("Props", "WaySignRod", new Color(0.62f, 0.63f, 0.64f), smoothness: 0.5f);
            foreach (float s in new[] { -1f, 1f })
                ChamferBox(go.transform, "Rod", new Vector3(s * (w / 2f - 0.12f), rod / 2f, 0f), new Vector3(0.012f, rod, 0.012f), steel, 0.002f);
            var plate = new GameObject("Plate").transform;
            plate.SetParent(go.transform, false);
            ChamferBox(plate, "Board", new Vector3(0f, -0.5f, 0f), new Vector3(w, 1f, thick), plateMat, 0.004f);
            plate.localScale = new Vector3(1f, WaySign.HeadHeight + Wayfinding.MaxRows * WaySign.RowHeight, 1f);
            sign.Plate = plate;
            LevelLightBuilder.NoShadows(go);

            float mm = 1000f;
            var face = WorldFace(go.transform, "Face", new Vector2(w * mm, (WaySign.HeadHeight + Wayfinding.MaxRows * WaySign.RowHeight) * mm), new Vector3(0f, 0f, thick / 2f + 0.001f), TopCenter);
            sign.Floor = Ink(R(face, "Floor", TopLeft, TopLeft, new Vector2(34f, -10f), new Vector2(600f, 58f)), "1", 40, TextAnchor.MiddleLeft, PaperBuilder.Face.Caps, Faint);
            int n = Wayfinding.MaxRows;
            sign.Names = new Text[n];
            sign.Swatches = new Image[n];
            sign.Arrows = new Image[n];
            for (int i = 0; i < n; i++)
            {
                float y = -(WaySign.HeadHeight + i * WaySign.RowHeight) * mm, h = WaySign.RowHeight * mm;
                sign.Swatches[i] = Img(R(face, $"Swatch{i}", TopLeft, TopLeft, new Vector2(34f, y - 10f), new Vector2(42f, h - 20f)), Color.white);
                sign.Names[i] = Ink(R(face, $"Name{i}", TopLeft, TopLeft, new Vector2(96f, y), new Vector2(760f, h)), "", 44, TextAnchor.MiddleLeft, PaperBuilder.Face.Bold, Lettering);
                sign.Names[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                sign.Arrows[i] = Img(R(face, $"Arrow{i}", TopRight, Center, new Vector2(-62f, y - h / 2f), new Vector2(48f, 48f)), Lettering, S("WayArrow"));
            }
            var colours = new Color[UnitHex.Length];
            for (int u = 1; u < UnitHex.Length; u++) colours[u] = ColourOf(u);
            sign.UnitColours = colours;
            sign.StairsColour = StairsColour;
            sign.ExitColour = ExitColour;
            Shade(go, face);
            return go;
        }

        /// <summary>
        /// A floor's number on a stairwell's wall: a dark enamel plate 42 × 40 cm standing 12 mm off the wall (+Z), a big
        /// number and the word «floor» under it on a world canvas. No collider, no shadow.
        /// </summary>
        internal static GameObject BuildFloorSign()
        {
            var go = new GameObject("FloorSign");
            var sign = go.AddComponent<FloorSign>();
            float w = Wayfinding.PlateHalfWidth * 2f, h = Wayfinding.PlateHalfHeight * 2f;
            const float thick = 0.012f;
            ChamferBox(go.transform, "Board", new Vector3(0f, 0f, thick / 2f), new Vector3(w, h, thick), Mat("Props", "WaySignPlate", PlateColour, smoothness: 0.45f), 0.003f);
            LevelLightBuilder.NoShadows(go);
            const float mm = 1000f;
            var face = WorldFace(go.transform, "Face", new Vector2(w * mm, h * mm), new Vector3(0f, 0f, thick + 0.001f), Center);
            sign.Number = Ink(R(face, "Number", Center, Center, new Vector2(0f, 40f), new Vector2(w * mm, 280f)), "1", 240, TextAnchor.MiddleCenter, PaperBuilder.Face.Bold, Lettering);
            sign.Number.horizontalOverflow = HorizontalWrapMode.Overflow;
            sign.Number.verticalOverflow = VerticalWrapMode.Overflow;
            sign.Word = Ink(R(face, "Word", Center, Center, new Vector2(0f, -140f), new Vector2(w * mm, 70f)), "", 52, TextAnchor.MiddleCenter, PaperBuilder.Face.Caps, Faint);
            Shade(go, face);
            return go;
        }

        /// <summary>
        /// The plate by a room's door: enamel 40 × 26 cm, 10 mm off the wall (+Z), a strip of its department's colour down its
        /// left edge, a big number and the room's name under it (two lines at most, smaller where it is long). No collider, no shadow.
        /// </summary>
        internal static GameObject BuildRoomPlate()
        {
            var go = new GameObject("RoomPlate");
            var plate = go.AddComponent<RoomPlate>();
            const float w = RoomPlates.HalfWidth * 2f, h = RoomPlates.HalfHeight * 2f, thick = 0.01f, mm = 1000f;
            ChamferBox(go.transform, "Board", new Vector3(0f, 0f, thick / 2f), new Vector3(w, h, thick), Mat("Props", "WaySignPlate", PlateColour, smoothness: 0.45f), 0.003f);
            LevelLightBuilder.NoShadows(go);
            var face = WorldFace(go.transform, "Face", new Vector2(w * mm, h * mm), new Vector3(0f, 0f, thick + 0.001f), Center);
            plate.Strip = Img(R(face, "Strip", Center, Center, new Vector2(-w * mm / 2f + 13f, 0f), new Vector2(18f, h * mm - 14f)), Color.grey);
            plate.Number = Ink(R(face, "Number", Center, Center, new Vector2(12f, 52f), new Vector2(340f, 120f)), "", 112, TextAnchor.MiddleLeft, PaperBuilder.Face.Bold, Lettering);
            plate.Number.horizontalOverflow = HorizontalWrapMode.Overflow;
            plate.Number.verticalOverflow = VerticalWrapMode.Overflow;
            plate.Title = Ink(R(face, "Title", Center, Center, new Vector2(12f, -58f), new Vector2(340f, 104f)), "", 46, TextAnchor.UpperLeft, PaperBuilder.Face.Bold, Lettering);
            plate.Title.horizontalOverflow = HorizontalWrapMode.Wrap;
            plate.Title.verticalOverflow = VerticalWrapMode.Truncate;
            plate.Title.resizeTextForBestFit = true;
            plate.Title.resizeTextMinSize = 30;
            plate.Title.resizeTextMaxSize = 46;
            var colours = new Color[UnitHex.Length];
            for (int u = 1; u < UnitHex.Length; u++) colours[u] = ColourOf(u);
            plate.UnitColours = colours;
            Shade(go, face);
            go.GetComponent<WorldTextShade>().HideBeyond = 18f;
            return go;
        }

        /// <summary>A world canvas facing +Z (a canvas faces its −Z: turned round) in millimetres, on the world-text layer.</summary>
        static RectTransform WorldFace(Transform parent, string name, Vector2 size, Vector3 at, Vector2 pivot)
        {
            var face = new GameObject(name, typeof(RectTransform));
            face.transform.SetParent(parent, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            face.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)face.transform;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = at;
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
            SetLayerRecursive(face, LevelMetrics.WorldTextLayer); // drawn after the style filter: readable in every style
            return rt;
        }

        /// <summary>The dark sheet over the canvas that takes the light of the spot (<see cref="WorldTextShade"/>).</summary>
        static void Shade(GameObject go, RectTransform face)
        {
            var sheet = Stretch(face, "Shade");
            sheet.gameObject.layer = LevelMetrics.WorldTextLayer;
            var shade = go.AddComponent<WorldTextShade>();
            shade.Shade = Img(sheet, new Color(0f, 0f, 0f, 0f));
            shade.Face = face.GetComponent<Canvas>();
        }
    }
}
