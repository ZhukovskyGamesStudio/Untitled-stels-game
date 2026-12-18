using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.UI;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;
using static Stealth.EditorTools.MenuBuilder;
using static Stealth.EditorTools.CheatPanelBuilder;
using static Stealth.EditorTools.InventoryScreenBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's minigame screens (see <see cref="UIBuilder"/>): the safe's dial and its ink trace, on the panel the minigames share.
    /// </summary>
    public static class MinigameBuilder
    {
        /// <summary>A picture from <c>Art/Sprites/UI/Minigame</c> (Tools/Art/generate_minigame_ui.py), 9-sliced when a border is given.</summary>
        internal static Sprite MgSprite(string name, int border = 0)
        {
            var path = $"{SpritesDir}/UI/Minigame/{name}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                Debug.LogWarning($"[Builder] {path} missing: run python Tools/Art/generate_minigame_ui.py");
                return null;
            }
            var want = new Vector4(border, border, border, border);
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || !importer.alphaIsTransparency || importer.spriteBorder != want)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.spriteBorder = want;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static Image Sliced(Image i)
        {
            i.type = Image.Type.Sliced;
            return i;
        }

        /// <summary>
        /// A minigame's steel sheet: a riveted plate with a soft shadow under it, a red flash over it for a wrong try, the
        /// title in etched capitals with an amber line under it. Returns the sheet, the flash and the title.
        /// </summary>
        internal static (RectTransform root, Image flash, Text title) MinigamePanel(Transform holder, Vector2 pos, Vector2 size, string title, float titleWidth)
        {
            var (root, _) = MetalBuilder.Sheet(holder, "Panel", Center, Center, pos, size);
            var flash = Img(Stretch(root, "Flash", 11f), UiPalette.Alert.A(0.3f));
            flash.raycastTarget = false;
            var text = MetalBuilder.Etched(R(root, "Title", TopCenter, TopCenter, new Vector2(0, -22), new Vector2(titleWidth, 30)), title, 20, TextAnchor.LowerCenter, Face.Caps);
            MetalBuilder.Rule(root, TopCenter, TopCenter, new Vector2(0, -56), size.x - 60f, UiPalette.Amber.A(0.7f));
            return (root, flash, text);
        }

        /// <summary>
        /// The safe minigame on a steel sheet: three wells the numbers light up in, a lamp under each that lights while that
        /// number is listened for; the combination dial — a dark steel face in a knurled bezel (ticks and numbers added by
        /// the view) with a fluted knob that turns with it, the number on its cap, a brass pointer; under it a recorder's
        /// dark screen where every click of the dial is a trace as tall as the dial is close.
        /// </summary>
        internal static void BuildSafeCrack(UiElements e, Transform content)
        {
            // The view stays active and shows / hides its panel (a component that hides its own object stops updating).
            var holder = R(content, "SafeCrack", Center, Center, Vector2.zero, Vector2.zero);
            var view = holder.gameObject.AddComponent<SafeCrackView>();
            var all = R(holder, "All", Center, Center, Vector2.zero, Vector2.zero);
            view.Root = all.gameObject;
            var (root, flash, _) = MinigamePanel(all, new Vector2(0, 0), new Vector2(470, 640), L("safe.title"), 400);
            view.Panel = all;
            view.Flash = flash;

            // Code boxes with a sticker under each.
            view.Slots = new Image[3];
            view.SlotGlows = new Image[3];
            view.SlotTexts = new Text[3];
            view.SlotLeds = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var slot = R(root, $"Slot{i}", TopCenter, TopCenter, new Vector2((i - 1) * 86f, -82), new Vector2(70, 46));
                view.Slots[i] = MetalBuilder.Well(slot);
                var mark = R(slot, "Glow", Center, Center, new Vector2(0, -2), new Vector2(78, 26));
                view.SlotGlows[i] = Sliced(Img(mark, Color.clear, HighlightSprite));
                view.SlotTexts[i] = MetalBuilder.Etched(Stretch(slot, "Digit"), "", 30, TextAnchor.MiddleCenter, Face.Mono, UiPalette.Amber);
                view.SlotLeds[i] = Img(R(slot, "Led", Center, Center, new Vector2(0, -36), new Vector2(14, 14)), UiPalette.SteelDeep, MgSprite("mg_led"));
            }

            // The dial.
            var face = R(root, "Dial", Center, Center, new Vector2(0, -2), new Vector2(262, 262));
            Img(R(face, "Shadow", Center, Center, new Vector2(3, -6), new Vector2(300, 300)), new Color(0, 0, 0, 0.35f), S("SoftGlow"));
            view.Ring = Img(R(face, "Ring", Center, Center, Vector2.zero, new Vector2(300, 300)), UiPalette.Ready.A(0.8f), S("Ring"));
            Img(R(face, "Face", Center, Center, Vector2.zero, new Vector2(262, 262)), Color.white, MgSprite("mg_dial_face"));
            Img(R(face, "Bezel", Center, Center, Vector2.zero, new Vector2(276, 276)), Color.white, MgSprite("mg_dial_bezel")).raycastTarget = false;
            view.Dial = R(face, "Turning", Center, Center, Vector2.zero, Vector2.zero);
            view.TickPrefab = e.DialTick;
            view.NumberPrefab = e.DialNumber;
            view.TickRadius = 124f;
            view.NumberRadius = 88f;
            // the knob turns with the dial (its flutes and notch show it turning)
            Img(R(view.Dial, "Knob", Center, Center, Vector2.zero, new Vector2(118, 118)), Color.white, MgSprite("mg_knob"));
            view.ReadoutGlow = Img(R(face, "ReadoutGlow", Center, Center, Vector2.zero, new Vector2(84, 56)), UiPalette.MarkYellow.A(0.15f), S("SoftGlow"));
            view.Readout = MetalBuilder.Etched(R(face, "Readout", Center, Center, new Vector2(0, -1), new Vector2(80, 40)), "00", 30, TextAnchor.MiddleCenter, Face.Mono, UiPalette.Amber);
            view.FaceFlash = Img(R(face, "Flash", Center, Center, Vector2.zero, new Vector2(256, 256)), UiPalette.Alert.A(0.35f), S("Disc"));
            Img(R(face, "Pointer", Center, Center, new Vector2(0, 146), new Vector2(26, 26)), Color.white, MgSprite("mg_pointer"));

            // The recorder: a dark screen with a faint grid, the trace one soft-edged line.
            var scope = R(root, "Scope", BottomCenter, BottomCenter, new Vector2(0, 44), new Vector2(330, 86));
            MetalBuilder.Well(scope);
            var grid = Img(Stretch(scope, "Graph", 4f), UiPalette.Glow.A(0.18f), MetalBuilder.MetalSprite("grid"));
            grid.type = Image.Type.Tiled;
            var trace = R(scope, "Trace", Center, Center, Vector2.zero, new Vector2(310, 72));
            view.Trace = trace;
            (view.TraceGlow, view.TraceLine) = InkTrace(trace, new Vector2(310, 72));

            view.Hint = MetalBuilder.Etched(R(root, "Hint", BottomCenter, BottomCenter, new Vector2(0, 14), new Vector2(420, 26)), "", 13, TextAnchor.MiddleCenter, Face.Sans, UiPalette.EtchSoft);
            all.gameObject.SetActive(false);

            // At a safe the dial turns on its door: on screen only the recorder — a bare dark strip low in the middle
            // (over it the safe stays in view; the numbers found light on the safe itself).
            var at = R(content, "SafeScope", BottomCenter, BottomCenter, new Vector2(0, 150), Vector2.zero);
            view.ScopeRoot = at.gameObject;
            // (only the strip itself: no sheet with its border round it — it took too much of the screen)
            var box = R(at, "Scope", Center, Center, Vector2.zero, new Vector2(360, 82));
            view.ScopePanel = box;
            MetalBuilder.Well(box);
            var paper = Img(Stretch(box, "Graph", 4f), UiPalette.Glow.A(0.18f), MetalBuilder.MetalSprite("grid"));
            paper.type = Image.Type.Tiled;
            view.ScopeFlash = Img(Stretch(box, "Flash", 3f), UiPalette.Alert.A(0.3f));
            var line = R(box, "Trace", Center, Center, Vector2.zero, new Vector2(340, 68));
            view.ScopeTrace = line;
            (view.ScopeGlow, view.ScopeLine) = InkTrace(line, new Vector2(340, 68));
            at.gameObject.SetActive(false);
        }

        /// <summary>The recorder's trace: a wide faint glow under a thin line with soft edges (one mesh each).</summary>
        internal static (InkLine glow, InkLine line) InkTrace(RectTransform trace, Vector2 size)
        {
            InkLine Make(string name, float width, float feather, Color color)
            {
                var ink = R(trace, name, Center, Center, Vector2.zero, size).gameObject.AddComponent<InkLine>();
                ink.Width = width;
                ink.Feather = feather;
                ink.color = color;
                ink.raycastTarget = false;
                return ink;
            }
            return (Make("Glow", 3f, 4f, Color.clear), Make("Line", 1.6f, 1.1f, UiPalette.Glow));
        }
    }
}
