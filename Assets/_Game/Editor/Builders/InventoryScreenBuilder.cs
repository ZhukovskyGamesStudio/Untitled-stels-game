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
using static Stealth.EditorTools.MinigameBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's inventory screens (see <see cref="UIBuilder"/>): the inventory with the car's bench panel, and the stash board in the world above the hatch.
    /// </summary>
    public static class InventoryScreenBuilder
    {
        /// <summary>
        /// The backpack as an inventory form: a card on a clip with graph paper where the grid is, the total typed on a
        /// highlighted caption above it; the belt bag and the hand slot are sticky notes stuck beside it.
        /// </summary>
        internal static GameObject BuildInventoryScreen(UiElements e)
        {
            var root = CanvasRoot("Inventory", 5, false);
            var ui = root.AddComponent<InventoryUI>();
            ui.Canvas = (RectTransform)root.transform;
            const float c = InventoryUI.Cell;
            float gw = InventoryLayout.Width * c, gh = InventoryLayout.Height * c;

            const float pad = 16f;
            ui.Panel = R(root.transform, "Panel", BottomCenter, BottomCenter, new Vector2(0, 13), new Vector2(gw + 2 * pad, gh + 2 * pad + 24));
            ui.GridBackground = Card(R(ui.Panel, "GridBackground", BottomCenter, BottomCenter, Vector2.zero, new Vector2(gw + 2 * pad + 4, gh + 2 * pad + 4)));
            var paper = Img(R(ui.GridBackground.rectTransform, "Graph", TopLeft, TopLeft, new Vector2(pad, -pad), new Vector2(gw, gh)), UiPalette.Rule.A(0.55f), PaperSprite("graph"));
            paper.type = Image.Type.Tiled;
            var header = R(ui.Panel, "Header", BottomCenter, BottomCenter, new Vector2(0, gh + 2 * pad + 2), new Vector2(gw + 2 * pad, 24));
            ui.Header = header.gameObject;
            ui.HeaderBackground = Sliced(Img(R(header, "Mark", Left, Left, new Vector2(2, 0), new Vector2(130, 20)), UiPalette.NoteYellow, HighlightSprite));
            ui.ValueLabel = Ink(R(header, "Value", Left, Left, new Vector2(8, 0), new Vector2(200, 22)), "0", 15, TextAnchor.MiddleLeft, Face.Mono);
            ui.ValueLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            WorldRim(ui.ValueLabel, 0.6f); // the compact backpack lies over the world: a light rim keeps the total readable there

            ui.Grid = R(ui.Panel, "Grid", BottomCenter, TopCenter, new Vector2(0, pad + gh), new Vector2(gw, gh));
            ui.Grid.pivot = TopLeft;
            ui.Grid.anchoredPosition = new Vector2(-gw / 2f, pad + gh + 2);
            var cells = new List<Image>();
            for (int y = 0; y < InventoryLayout.Height; y++)
                for (int x = 0; x < InventoryLayout.Width; x++)
                    if (InventoryLayout.IsCell(x, y))
                        cells.Add(Img(R(ui.Grid, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Pen.A(0f)));
            ui.Cells = cells.ToArray();
            ui.ItemLayer = Stretch(ui.Grid, "Items");
            ui.ItemLayer.pivot = TopLeft;
            ui.HighlightLayer = Stretch(ui.Grid, "Highlights");
            ui.HighlightLayer.pivot = TopLeft;

            // the belt bag's 4 x 4 grid left of the backpack (shown while one is worn): in the grid's cell space, columns BeltUi..
            int bs = Stealth.Player.Backpack.BeltSize;
            var belt = R(ui.Grid, "Belt", TopLeft, TopLeft, new Vector2(InventoryUI.BeltUi * c, 0f), new Vector2(bs * c, bs * c));
            belt.pivot = TopLeft;
            belt.anchoredPosition = new Vector2(InventoryUI.BeltUi * c, 0f);
            // the note reaches above the grid for its handwritten label (below it would leave the screen)
            var beltNote = Note(belt, "Background", Center, Center, new Vector2(0, 11), new Vector2(bs * c + 16, bs * c + 40), UiPalette.NoteGreen, 1.2f);
            beltNote.SetAsFirstSibling();
            var beltCells = new List<Image>();
            for (int y = 0; y < bs; y++)
                for (int x = 0; x < bs; x++)
                    beltCells.Add(Img(R(belt, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Ink.A(0.06f)));
            var beltLabel = Ink(R(belt, "Label", TopCenter, BottomCenter, new Vector2(0, 1), new Vector2(bs * c, 24)), L("inventory.belt"), 20, TextAnchor.MiddleCenter, Face.Hand, UiPalette.Pen);
            beltLabel.resizeTextForBestFit = true;
            beltLabel.resizeTextMinSize = 12;
            beltLabel.resizeTextMaxSize = 20;
            ui.BeltPanel = belt.gameObject;
            ui.BeltGrid = belt;
            ui.BeltCells = beltCells.ToArray();
            belt.gameObject.SetActive(false);
            // (the items and highlights layers are drawn after it: the grid's own Items/Highlights children come later)
            ui.ItemLayer.SetAsLastSibling();
            ui.HighlightLayer.SetAsLastSibling();

            // the hand slot right of the backpack: one held item (the flashlight, batteries), used with the hand key
            ui.HandSlot = R(ui.Panel, "HandSlot", new Vector2(1, 0), BottomLeft, new Vector2(10, 0), new Vector2(2 * c + 14, 3 * c + 32));
            ui.HandBackground = NoteBack(ui.HandSlot, UiPalette.NoteYellow);
            ui.HandSlot.localEulerAngles = new Vector3(0, 0, -1.5f);
            var hole = R(ui.HandSlot, "Hole", TopCenter, TopCenter, new Vector2(0, -8), new Vector2(2 * c - 4, 3 * c + 32 - 32));
            ui.HandItems = R(hole, "HandItems", Center, TopLeft, Vector2.zero, Vector2.zero);
            ui.HandLabel = Ink(R(ui.HandSlot, "Label", BottomCenter, BottomCenter, new Vector2(0, 1), new Vector2(2 * c + 14, 22)), "", 18, TextAnchor.MiddleCenter, Face.Hand, UiPalette.Pen);

            BuildBenchPanel(e, root.transform, ui);

            ui.Ghost = R(root.transform, "DragGhost", BottomLeft, TopLeft, Vector2.zero, Vector2.zero);
            ui.BlockPrefab = e.InventoryBlock;
            ui.HighlightPrefab = e.CellHighlight;
            ui.Tooltip = Ink(R(root.transform, "Tooltip", BottomLeft, TopLeft, Vector2.zero, new Vector2(340, 22)), "", 14, TextAnchor.MiddleLeft, Face.Sans);
            Slip(ui.Tooltip, true, new Vector2(8, 3)).MinWidth = 40f;
            return root;
        }

        /// <summary>A light ink rim round a text that sits on paper and, at times, over the world.</summary>
        internal static void WorldRim(Text t, float alpha)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = UiPalette.Paper.A(alpha);
            o.effectDistance = new Vector2(1, -1);
        }

        /// <summary>
        /// The car's workbench above the open backpack (shown while the bench is open, InventoryUI.Bench): a card with its
        /// 4 x 4 grid on graph paper on the left, «combine» right of it a little under the middle with what comes of it
        /// over the button (a picture and a name, or «result unknown»), and an (i) in the corner whose rules show on hover.
        /// </summary>
        internal static void BuildBenchPanel(UiElements e, Transform root, InventoryUI ui)
        {
            const float c = InventoryUI.Cell, pad = 14f, title = 30f, side = 170f, gap = 14f;
            int n = Stealth.Items.CraftBook.BenchSize;
            float gw = n * c, gh = n * c;
            float w = pad + gw + gap + side + pad, h = title + pad + gh + pad;
            // above the backpack (its panel is ~190 px high, 13 px off the bottom)
            var panel = R(root, "Bench", BottomCenter, BottomCenter, new Vector2(0, 222), new Vector2(w, h));
            Card(Stretch(panel, "Background"));
            Ink(R(panel, "Title", TopLeft, TopLeft, new Vector2(pad, -4), new Vector2(gw + gap + side - 24, 24)), L("bench.title"), 16, TextAnchor.LowerLeft, Face.Caps);
            RuleLine(panel, TopLeft, TopLeft, new Vector2(pad, -title), w - 2 * pad, UiPalette.Ink, 1.5f);

            var grid = R(panel, "Grid", TopLeft, TopLeft, new Vector2(pad, -(title + pad)), new Vector2(gw, gh));
            grid.pivot = TopLeft;
            grid.anchoredPosition = new Vector2(pad, -(title + pad));
            FormBox(R(grid, "Lining", Center, Center, Vector2.zero, new Vector2(gw + 6, gh + 6)), UiPalette.PaperShade);
            var paper = Img(R(grid, "Graph", Center, Center, Vector2.zero, new Vector2(gw, gh)), UiPalette.Rule.A(0.7f), PaperSprite("graph"));
            paper.type = Image.Type.Tiled;
            var cells = new List<Image>();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    cells.Add(Img(R(grid, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Ink.A(0.04f)));
            ui.BenchGrid = grid;
            ui.BenchCells = cells.ToArray();
            ui.BenchItems = Stretch(grid, "Items");
            ui.BenchItems.pivot = TopLeft;
            ui.BenchHighlights = Stretch(grid, "Highlights");
            ui.BenchHighlights.pivot = TopLeft;

            // the right side: the result over the button, the button a little under the middle of the grid
            float sx = pad + gw + gap;
            float mid = -(title + pad + gh / 2f);
            var button = R(panel, "Combine", TopLeft, TopLeft, new Vector2(sx, mid - 14f), new Vector2(side, 36f));
            ui.CombineButton = button;
            ui.CombineBackground = Sliced(Img(Stretch(button, "Background"), UiPalette.NoteOrange, PaperSprite("button", B(8))));
            ui.CombineLabel = Ink(Stretch(button, "Label"), L("bench.combine"), 15, TextAnchor.MiddleCenter, Face.Bold);
            ui.ResultLabel = Ink(R(panel, "Result", TopLeft, BottomLeft, new Vector2(sx, mid - 14f + 4f), new Vector2(side, 36f)), "", 13, TextAnchor.LowerCenter, Face.Sans);
            ui.ResultIcon = Img(R(panel, "ResultIcon", TopLeft, BottomLeft, new Vector2(sx + side / 2f - 20f, mid - 14f + 42f), new Vector2(40f, 40f)), Color.white);
            ui.ResultIcon.preserveAspect = true;
            ui.ResultIcon.raycastTarget = false;
            ui.ResultIcon.gameObject.SetActive(false);

            // the (i): its tip over the panel while hovered
            var info = R(panel, "Info", TopRight, TopRight, new Vector2(-8, -5), new Vector2(20, 20));
            Img(info, Color.white, HudBuilder.Icon("info"));
            ui.InfoZone = info;
            var tip = R(panel, "InfoTip", TopRight, BottomRight, new Vector2(0, 8), new Vector2(370, 84));
            Card(Stretch(tip, "Background"), UiPalette.NoteYellow);
            Ink(Stretch(tip, "Text", 10f), L("bench.info"), 13, TextAnchor.MiddleLeft, Face.Sans);
            tip.gameObject.SetActive(false);
            ui.InfoTip = tip.gameObject;
            ui.QuestionIcon = HudBuilder.Icon("question");

            ui.BenchPanel = panel.gameObject;
            panel.gameObject.SetActive(false);
        }

        /// <summary>
        /// Team stash over Linus: a world-space clipboard with the stash grid on graph paper and a "burn" sticky note
        /// beside it ("put everything in" is the key in the hint stack). Same units as the inventory
        /// (<see cref="InventoryUI.Cell"/> per cell), scaled to metres; <see cref="StashBoard.Fit"/> sizes the paper to its rows.
        /// </summary>
        internal static GameObject BuildStashBoard(UiElements e)
        {
            const float c = InventoryUI.Cell, pad = 10f, gap = 12f, header = 30f, sellW = 96f;
            // (built for the biggest box, the backpack's top level: StashBoard.Fit shows the columns and rows the stash has)
            float gw = TeamStash.MaxWidth * c, gh = TeamStash.MaxHeight * c;
            var go = new GameObject("StashBoard", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = StashBoard.Size(new Vector2(pad, -(header + pad)), gw, gh, gap + sellW, pad);
            rt.localScale = Vector3.one * 0.0042f; // ~1.6 m wide with the burn note, 1.15 m without (over Linus: no burning)
            var board = go.AddComponent<StashBoard>();
            board.Canvas = canvas;
            board.Root = rt;
            board.Pad = pad;

            Sliced(Img(Stretch(go.transform, "Background"), UiPalette.PaperDim, SheetSprite));
            board.ValueLabel = Ink(R(go.transform, "Title", TopLeft, TopLeft, new Vector2(pad, -2f), new Vector2(gw, header - 4)),
                "0", 17, TextAnchor.LowerLeft, Face.Mono);
            // «Рюкзак Линуса · N очк.» on one line, as wide as the grid: smaller type on a narrow board, never wrapped or cut
            board.ValueLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            board.ValueLabel.verticalOverflow = VerticalWrapMode.Truncate;
            board.ValueLabel.resizeTextForBestFit = true;
            board.ValueLabel.resizeTextMinSize = 8;
            board.ValueLabel.resizeTextMaxSize = 17;
            board.TitleRule = RuleLine(go.transform, TopLeft, TopLeft, new Vector2(pad, -header + 1), gw + gap + sellW, UiPalette.Ink, 1.5f).rectTransform;
            board.SellSpan = gap + sellW;
            board.Grid = R(go.transform, "Grid", TopLeft, TopLeft, new Vector2(pad, -(header + pad)), new Vector2(gw, gh));
            board.GridBox = R(board.Grid, "Box", Center, Center, Vector2.zero, new Vector2(gw + 4, gh + 4));
            FormBox(board.GridBox, UiPalette.PaperShade);
            var paper = Img(R(board.Grid, "Graph", Center, Center, Vector2.zero, new Vector2(gw, gh)), UiPalette.Rule.A(0.8f), PaperSprite("graph"));
            paper.type = Image.Type.Tiled;
            board.GraphPaper = paper.rectTransform;
            board.BuiltColumns = TeamStash.MaxWidth;
            board.BuiltRows = TeamStash.MaxHeight;
            var cells = new List<Image>();
            for (int y = 0; y < TeamStash.MaxHeight; y++)
                for (int x = 0; x < TeamStash.MaxWidth; x++)
                    cells.Add(Img(R(board.Grid, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Ink.A(0.05f)));
            board.Cells = cells.ToArray();
            board.ItemLayer = Stretch(board.Grid, "Items");
            board.ItemLayer.pivot = TopLeft;
            board.HighlightLayer = Stretch(board.Grid, "Highlights");
            board.HighlightLayer.pivot = TopLeft;

            board.SellZone = R(go.transform, "Sell", TopLeft, TopLeft, new Vector2(pad + gw + gap, -(header + pad)), new Vector2(sellW, gh));
            board.SellBackground = Sliced(Img(board.SellZone, UiPalette.NoteYellow, StickySprite));
            var sell = Ink(Stretch(board.SellZone, "Label", 6f), L("stash.sell"), 26, TextAnchor.MiddleCenter, Face.Hand, UiPalette.Pen);
            sell.resizeTextForBestFit = true; // whole words on the narrow note: «сжечь в топливо» never splits a word
            sell.resizeTextMinSize = 12;
            sell.resizeTextMaxSize = 26;
            SetLayerRecursive(go, Stealth.Level.LevelMetrics.WorldTextLayer); // drawn after the style filter: readable in every style
            return go;
        }
    }
}
