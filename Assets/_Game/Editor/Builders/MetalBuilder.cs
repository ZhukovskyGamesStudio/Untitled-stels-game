using Stealth.UI;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The screens' look, as building blocks for the UI prefabs: worn riveted steel plates, recessed wells, bevelled item
    /// slots, lit bar segments, a blueprint of the body (colours — the steel part of <see cref="UiPalette"/>; sprites —
    /// Tools/Art/generate_metal_ui.py, whose BORDERS are the 9-slice borders here; fonts — <see cref="PaperBuilder.FontOf"/>).
    /// Text on steel is etched off-white with a dark drop under it (<see cref="Etched"/>). Paper stays for paper things: the
    /// handwritten task note, the stash board, notices (<see cref="PaperBuilder"/>).
    /// </summary>
    public static class MetalBuilder
    {
        const string MetalDir = SpritesDir + "/UI/Metal";

        /// <summary>
        /// Sprite pixels per UI unit of the metal sprites (generate_metal_ui.py's RES): they are painted at this many times
        /// their size on screen and imported at 100 * Res pixels per unit, so they stay sharp on big screens while their
        /// sizes and 9-slice borders are in UI units.
        /// </summary>
        internal const float Res = 3f;

        /// <summary>A metal sprite (Art/Sprites/UI/Metal) with an even 9-slice border of <paramref name="border"/> UI units.</summary>
        internal static Sprite MetalSprite(string name, float border = 0f) =>
            SlicedSprite($"{MetalDir}/{name}.png", B(border * Res), name == "grid", "python Tools/Art/generate_metal_ui.py", 100f * Res);

        static Image SlicedImg(RectTransform rt, Color color, string sprite, float border)
        {
            var i = Img(rt, color, MetalSprite(sprite, border));
            i.type = Image.Type.Sliced;
            return i;
        }

        /// <summary>A riveted steel plate on <paramref name="rt"/> itself (presenters can show and hide it); <paramref name="light"/> — the paler steel.</summary>
        internal static Image Plate(RectTransform rt, bool light = false, float alpha = 1f) =>
            SlicedImg(rt, Color.white.A(alpha), light ? "plate_light" : "plate", 26);

        /// <summary>
        /// A plate lying over the dimmed game (the menus): a soft shadow and the plate under the content — children added to
        /// the returned rect afterwards lie on the plate. Not for something a presenter hides by its Image.
        /// </summary>
        internal static (RectTransform root, Image plate) Sheet(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var root = R(parent, name, anchor, pivot, pos, size);
            var shade = Stretch(root, "Shadow", -16f);
            shade.anchoredPosition = new Vector2(3f, -6f);
            Img(shade, new Color(0f, 0f, 0f, 0.6f), PaperSprite("shadow", B(24))).type = Image.Type.Sliced;
            var plate = Plate(Stretch(root, "Plate"));
            plate.raycastTarget = true;
            return (root, plate);
        }

        /// <summary>A metal control's colours: the steel as it is, lit amber under the mouse, darker when pressed.</summary>
        internal static ColorBlock ControlColors(Color normal)
        {
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = normal;
            colors.selectedColor = normal;
            colors.highlightedColor = Color.Lerp(Color.white, UiPalette.Amber, 0.45f);
            colors.pressedColor = Color.Lerp(Color.white, UiPalette.Amber, 0.75f) * 0.85f;
            colors.disabledColor = new Color(normal.r * 0.6f, normal.g * 0.6f, normal.b * 0.6f, normal.a); // (darker, not see-through)
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            return colors;
        }

        /// <summary>A recessed well in a plate: a bar's track, a field, a list.</summary>
        internal static Image Well(RectTransform rt) => SlicedImg(rt, Color.white, "well", 12);

        /// <summary>An item slot's bevelled frame round its dark pane (tinted while something is dragged over it).</summary>
        internal static Image SlotFrame(RectTransform rt) => SlicedImg(rt, Color.white, "slot", 16);

        /// <summary>A metal button's face; <paramref name="hot"/> — the brass one (the main action).</summary>
        internal static Image ButtonFace(RectTransform rt, bool hot = false) => SlicedImg(rt, Color.white, hot ? "button_hot" : "button", 14);

        /// <summary>A tab's face (a menu's tabs): tinted <see cref="UiPalette.Amber"/> when selected.</summary>
        internal static Image TabFace(RectTransform rt) => SlicedImg(rt, Color.white, "tab", 12);

        /// <summary>One pocket of an item grid: a square pressed into the tray (drawn under the items, always).</summary>
        internal static Image Pocket(RectTransform rt)
        {
            var i = SlicedImg(rt, Color.white, "pocket", 8);
            i.raycastTarget = false;
            return i;
        }

        /// <summary>A keyboard key's cap: a small raised steel key (grows with the key's name).</summary>
        internal static Image KeyCapFace(RectTransform rt) => SlicedImg(rt, Color.white, "keycap", 8);

        /// <summary>
        /// A stencil badge for a big moment or a mark on a card (the steel counterpart of the rubber stamp): a dark plate with
        /// a rim and the words in capitals, both in <paramref name="color"/>, turned a little. Returns the words (their parent
        /// is the badge).
        /// </summary>
        internal static Text Badge(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, string text, int fontSize, float angle, Color? color = null)
        {
            var c = color ?? UiPalette.AlertText;
            var root = R(parent, name, anchor, pivot, pos, size);
            root.localEulerAngles = new Vector3(0, 0, angle);
            var back = SlicedImg(root, Color.white, "well", 12);
            back.raycastTarget = false;
            var ring = SlicedImg(Stretch(root, "Rim", 3f), c, "bar_off", 4);
            ring.raycastTarget = false;
            var words = Etched(Stretch(root, "Words", 8f), text, fontSize, TextAnchor.MiddleCenter, Face.Caps, c);
            words.resizeTextForBestFit = true;
            words.resizeTextMinSize = Mathf.Max(8, fontSize / 2);
            words.resizeTextMaxSize = fontSize;
            words.raycastTarget = false;
            return words;
        }

        /// <summary>A thin line on steel between rows: a dark seam with a lit edge under it.</summary>
        internal static Image Rule(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, Color? color = null, float thickness = 2f)
        {
            var i = RuleLine(parent, anchor, pivot, pos, width, color ?? UiPalette.Seam, thickness);
            var lit = Img(R(i.rectTransform, "Lit", BottomLeft, TopLeft, Vector2.zero, new Vector2(width, 1f)), Color.white.A(0.08f));
            lit.rectTransform.anchorMax = new Vector2(1f, 0f);
            lit.rectTransform.sizeDelta = new Vector2(0f, 1f);
            lit.raycastTarget = false;
            return i;
        }

        /// <summary>A screw head in a corner (decoration).</summary>
        internal static void Screw(Transform parent, Vector2 anchor, Vector2 pos)
        {
            var i = Img(R(parent, "Screw", anchor, Center, pos, new Vector2(12, 12)), Color.white, MetalSprite("screw"));
            i.raycastTarget = false;
        }

        /// <summary>Text etched on steel: off-white (or the given colour) with a dark drop under it, the given face.</summary>
        internal static Text Etched(RectTransform rt, string text, int size, TextAnchor anchor, Face face = Face.Bold, Color? color = null)
        {
            var t = Ink(rt, text, size, anchor, face, color ?? UiPalette.Etch);
            var drop = rt.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.8f);
            drop.effectDistance = new Vector2(1f, -1.5f);
            return t;
        }

        /// <summary>A caption on steel: small capitals, soft etched text.</summary>
        internal static Text Caption(RectTransform rt, string text, int size = 13, TextAnchor anchor = TextAnchor.MiddleLeft) =>
            Etched(rt, text, size, anchor, Face.Caps, UiPalette.EtchSoft);

        /// <summary>A bar on steel: a well, a lit fill in it (the presenter colours the fill).</summary>
        internal static BarView MetalBar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill)
        {
            var rt = R(parent, name, anchor, pivot, pos, size);
            Well(rt);
            var area = Stretch(rt, "Area", 3f);
            var f = Stretch(area, "Fill");
            f.anchorMax = new Vector2(0.5f, 1f);
            var view = rt.gameObject.AddComponent<BarView>();
            view.Fill = f;
            view.FillImage = SlicedImg(f, fill, "bar", 4);
            return view;
        }

        /// <summary>
        /// A row of <paramref name="count"/> bar segments in a well (the reference's eye, ear, charge and awareness gauges):
        /// returns the segments, which the presenter lights (<see cref="UiPalette"/>) or dims.
        /// </summary>
        internal static Image[] Segments(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int count, Color rim, float gap = 3f)
        {
            var rt = R(parent, name, anchor, pivot, pos, size);
            Well(rt);
            const float pad = 4f;
            float w = (size.x - 2 * pad - gap * (count - 1)) / count;
            var cells = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var c = R(rt, $"Seg{i}", Left, Left, new Vector2(pad + i * (w + gap), 0), new Vector2(w, size.y - 2 * pad));
                cells[i] = SlicedImg(c, UiPalette.SegmentOff, "bar", 4);
                cells[i].raycastTarget = false;
                // its rim: always there in the gauge's colour, so an empty segment still reads (a child: hidden with it)
                var ring = SlicedImg(Stretch(c, "Rim"), rim, "bar_off", 4);
                ring.raycastTarget = false;
            }
            return cells;
        }

        /// <summary>
        /// The blueprint panel: the dark blue under the glowing graph lines, the body's figure in the middle. Returns the
        /// figure's rect (marks go on it: its size is the figure's 160 x 320 drawing, scaled).
        /// </summary>
        internal static RectTransform Blueprint(RectTransform rt, Vector2 figure)
        {
            SlicedImg(Stretch(rt, "Back"), UiPalette.Blueprint, "well", 12);
            var grid = Img(Stretch(rt, "Grid", 4f), UiPalette.Glow.A(0.35f), MetalSprite("grid"));
            grid.type = Image.Type.Tiled;
            grid.raycastTarget = false;
            var body = Img(R(rt, "Figure", Center, Center, Vector2.zero, figure), UiPalette.Glow, MetalSprite("body"));
            body.raycastTarget = false;
            return body.rectTransform;
        }

        /// <summary>A red warning triangle on the blueprint (hurt legs, hurt lungs); hidden until the presenter shows it.</summary>
        internal static Image WarnMark(RectTransform figure, string name, Vector2 at, float size = 26f)
        {
            var i = Img(R(figure, name, Center, Center, at, new Vector2(size, size)), Color.white, MetalSprite("warn"));
            i.raycastTarget = false;
            i.gameObject.SetActive(false);
            return i;
        }

        /// <summary>
        /// A dark well behind a text a presenter shows and hides (a sibling before it, see <see cref="UiBacking"/>): the steel
        /// counterpart of <see cref="PaperBuilder.Slip"/>.
        /// </summary>
        internal static UiBacking Slip(Text text, bool fit, Vector2 pad)
        {
            var rt = text.rectTransform;
            var slip = R(rt.parent, rt.name + "Slip", rt.anchorMin, rt.pivot, rt.anchoredPosition, rt.sizeDelta);
            slip.anchorMax = rt.anchorMax;
            slip.SetSiblingIndex(rt.GetSiblingIndex());
            var well = Well(slip);
            well.color = Color.white.A(0.94f);
            var b = text.gameObject.AddComponent<UiBacking>();
            b.Backing = slip;
            b.Fit = fit;
            b.Pad = pad;
            if (!fit)
            {
                slip.sizeDelta = rt.sizeDelta + 2f * pad;
                slip.anchoredPosition = rt.anchoredPosition + Vector2.Scale(2f * rt.pivot - Vector2.one, pad);
            }
            slip.gameObject.SetActive(text.gameObject.activeSelf);
            return b;
        }

        /// <summary>The open backpack seen from above (the inventory's grid lies on its lining): Tools/Art/generate_bag_ui.py, drawn at its own size.</summary>
        internal static Image BagFrame(RectTransform rt) => Img(rt, Color.white, BagSprite("bag"));

        /// <summary>The belt bag, open: the same cloth, a leather strip on top for its name.</summary>
        internal static Image PouchFrame(RectTransform rt) => Img(rt, Color.white, BagSprite("pouch"));

        /// <summary>One cell of a bag's lining: threads where cells meet, no pressed steel (drawn under the things, always).</summary>
        internal static Image BagCell(RectTransform rt)
        {
            var i = Img(rt, Color.white, BagSprite("bag_cell"));
            i.raycastTarget = false;
            return i;
        }

        static Sprite BagSprite(string name) => SlicedSprite($"{MetalDir}/{name}.png", B(0f), false, "python Tools/Art/generate_bag_ui.py", 100f * Res);
    }
}
