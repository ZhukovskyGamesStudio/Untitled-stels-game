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
        /// The backpack as the reference draws it: a leather bag with a steel tray where the grid is, the total etched beside
        /// the quick slots above it (keys 1–3), the hand's slot right of it, the belt bag's grid on a plate left of it; the
        /// body panel at the screen's right while the inventory is open — the blueprint with its hurt marks and the head,
        /// belt and feet slots.
        /// </summary>
        internal static GameObject BuildInventoryScreen(UiElements e)
        {
            var root = CanvasRoot("Inventory", 5, false);
            var ui = root.AddComponent<InventoryUI>();
            ui.Canvas = (RectTransform)root.transform;
            const float c = InventoryUI.Cell;
            float gw = InventoryLayout.Width * c, gh = InventoryLayout.Height * c;
            var slots = new List<ItemSlot>();

            const float pad = 24f, quick = 46f, row = quick + 8f;
            float bw = gw + 2 * pad + 20, bh = gh + 2 * pad;
            ui.Panel = R(root.transform, "Panel", BottomCenter, BottomCenter, new Vector2(0, 13), new Vector2(bw, bh + row));
            ui.GridBackground = MetalBuilder.BagFrame(R(ui.Panel, "GridBackground", BottomCenter, BottomCenter, Vector2.zero, new Vector2(bw, bh)));

            // the quick slots above the bag's left half, their keys in their corners
            for (int q = 0; q < Stealth.Player.Backpack.QuickSlots; q++)
            {
                var rt = R(ui.Panel, $"Quick{q + 1}", BottomLeft, BottomLeft, new Vector2(10 + q * (quick + 6), bh + 4), new Vector2(quick, quick));
                var key = MetalBuilder.Etched(R(rt, "Key", TopLeft, TopLeft, new Vector2(5, -2), new Vector2(quick - 8, 16)), (q + 1).ToString(), 13, TextAnchor.UpperLeft, Face.Mono, UiPalette.Amber);
                slots.Add(Slot(rt, (byte)(Stealth.Player.Backpack.QuickX0 + q), quick - 12, key, false));
                key.transform.SetAsLastSibling(); // (the key's digit over the thing in the slot)
            }
            // the total right of the quick slots, in what is left of the bag's width (a long one shrinks, never overlaps them)
            float quickEnd = 10 + Stealth.Player.Backpack.QuickSlots * (quick + 6);
            float headerW = bw - quickEnd - 8;
            var header = R(ui.Panel, "Header", BottomRight, BottomRight, new Vector2(-8, bh + 10), new Vector2(headerW, 30));
            ui.Header = header.gameObject;
            ui.HeaderBackground = MetalBuilder.Well(header);
            ui.ValueLabel = MetalBuilder.Etched(Stretch(header, "Value", 5f), "0", 15, TextAnchor.MiddleCenter, Face.Mono, UiPalette.Amber);
            ui.ValueLabel.resizeTextForBestFit = true;
            ui.ValueLabel.resizeTextMinSize = 9;
            ui.ValueLabel.resizeTextMaxSize = 15;
            ui.ValueLabel.horizontalOverflow = HorizontalWrapMode.Wrap; // (best fit shrinks only inside its rect)
            ui.ValueLabel.verticalOverflow = VerticalWrapMode.Truncate;

            ui.Grid = R(ui.Panel, "Grid", BottomCenter, TopCenter, Vector2.zero, new Vector2(gw, gh));
            ui.Grid.pivot = TopLeft;
            ui.Grid.anchoredPosition = new Vector2(-gw / 2f, pad + gh);
            // the pockets pressed into the bag's tray, always there under the things (the reference's grid)
            for (int y = 0; y < InventoryLayout.Height; y++)
                for (int x = 0; x < InventoryLayout.Width; x++)
                    if (InventoryLayout.IsCell(x, y))
                        MetalBuilder.Pocket(R(ui.Grid, $"Pocket_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)));
            var cells = new List<Image>();
            for (int y = 0; y < InventoryLayout.Height; y++)
                for (int x = 0; x < InventoryLayout.Width; x++)
                    if (InventoryLayout.IsCell(x, y))
                        cells.Add(Img(R(ui.Grid, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Glow.A(0f)));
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
            // the plate reaches above the grid for its label (below it would leave the screen)
            var beltPlate = R(belt, "Background", Center, Center, new Vector2(0, 12), new Vector2(bs * c + 28, bs * c + 52));
            MetalBuilder.Plate(beltPlate);
            beltPlate.SetAsFirstSibling();
            MetalBuilder.Well(R(belt, "Tray", Center, Center, Vector2.zero, new Vector2(bs * c + 6, bs * c + 6)));
            for (int y = 0; y < bs; y++)
                for (int x = 0; x < bs; x++)
                    MetalBuilder.Pocket(R(belt, $"Pocket_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)));
            var beltCells = new List<Image>();
            for (int y = 0; y < bs; y++)
                for (int x = 0; x < bs; x++)
                    beltCells.Add(Img(R(belt, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Glow.A(0.06f)));
            var beltLabel = MetalBuilder.Caption(R(belt, "Label", TopCenter, BottomCenter, new Vector2(0, 4), new Vector2(bs * c, 20)), L("inventory.belt"), 13, TextAnchor.MiddleCenter);
            beltLabel.resizeTextForBestFit = true;
            beltLabel.resizeTextMinSize = 9;
            beltLabel.resizeTextMaxSize = 13;
            ui.BeltPanel = belt.gameObject;
            ui.BeltGrid = belt;
            ui.BeltCells = beltCells.ToArray();
            belt.gameObject.SetActive(false);
            // (the items and highlights layers are drawn after it: the grid's own Items/Highlights children come later)
            ui.ItemLayer.SetAsLastSibling();
            ui.HighlightLayer.SetAsLastSibling();

            // the hand slot right of the backpack: one held item (the flashlight, batteries), used with the hand key
            var hand = R(ui.Panel, "HandSlot", BottomRight, BottomLeft, new Vector2(10, 0), new Vector2(2 * c + 20, 3 * c + 20));
            var handLabel = MetalBuilder.Caption(R(hand, "Label", TopCenter, BottomCenter, new Vector2(0, 2), new Vector2(2 * c + 40, 18)), L("inventory.hand"), 13, TextAnchor.LowerCenter);
            slots.Add(Slot(hand, Stealth.Player.Backpack.HandX, 2 * c, handLabel, false));

            BuildBodyPanel(root.transform, ui, slots);
            ui.Slots = slots.ToArray();

            BuildBenchPanel(e, root.transform, ui);
            BuildCratesPanel(root.transform, ui);

            ui.Ghost = R(root.transform, "DragGhost", BottomLeft, TopLeft, Vector2.zero, Vector2.zero);
            ui.BlockPrefab = e.InventoryBlock;
            ui.HighlightPrefab = e.CellHighlight;
            ui.Tooltip = MetalBuilder.Etched(R(root.transform, "Tooltip", BottomLeft, TopLeft, Vector2.zero, new Vector2(340, 22)), "", 14, TextAnchor.MiddleLeft, Face.Sans);
            MetalBuilder.Slip(ui.Tooltip, true, new Vector2(9, 5)).MinWidth = 40f;
            return root;
        }

        /// <summary>Where the bench's and the crates' cards stand: over the open backpack with its row of quick slots.</summary>
        static float AboveBackpack(InventoryUI ui) => ui.Panel.anchoredPosition.y + ui.Panel.sizeDelta.y + 8f;

        /// <summary>An item slot on <paramref name="rt"/>: its frame, the layer its thing is drawn on, its caption.</summary>
        static ItemSlot Slot(RectTransform rt, byte place, float fit, Text label, bool openOnly)
        {
            var frame = MetalBuilder.SlotFrame(Stretch(rt, "Frame"));
            frame.transform.SetAsFirstSibling();
            var items = R(rt, "Items", Center, TopLeft, Vector2.zero, Vector2.zero);
            return new ItemSlot { X = place, Root = rt, Background = frame, Items = items, Label = label, Fit = fit, OpenOnly = openOnly };
        }

        /// <summary>
        /// The body panel at the screen's right (shown while the inventory is open): a steel plate with the blueprint of the
        /// body — a red mark on the legs or the chest while they are hurt — and the head, belt and feet slots beside it,
        /// and under them the radio everybody carries (its name; what is wrong with it is the tooltip).
        /// </summary>
        static void BuildBodyPanel(Transform root, InventoryUI ui, List<ItemSlot> slots)
        {
            const float w = 300f, h = 458f, slot = 64f, radio = 60f;
            var panel = R(root, "Body", Right, Right, new Vector2(-20, 30), new Vector2(w, h));
            ui.BodyPanel = panel.gameObject.AddComponent<CanvasGroup>();
            ui.BodyPanel.alpha = 0f;
            ui.BodyPanel.blocksRaycasts = false;
            MetalBuilder.Plate(Stretch(panel, "Plate"));
            MetalBuilder.Caption(R(panel, "Title", TopLeft, TopLeft, new Vector2(22, -12), new Vector2(w - 44, 20)), L("inventory.body"), 14);
            var print = R(panel, "Blueprint", TopLeft, TopLeft, new Vector2(18, -38), new Vector2(170, h - 58 - radio - 18f));
            var figure = MetalBuilder.Blueprint(print, new Vector2(150, 300));
            // the figure's own drawing is 160 x 320: the chest about 85 down from its top, the knees about 236
            float k = 300f / 320f;
            ui.LungsMark = MetalBuilder.WarnMark(figure, "Lungs", new Vector2(0, (160 - 88) * k));
            ui.LegsMark = MetalBuilder.WarnMark(figure, "Legs", new Vector2(0, (160 - 240) * k));
            var places = new[] { (Stealth.Player.Backpack.HeadX, "inventory.head"), (Stealth.Player.Backpack.WornX, "inventory.belt_slot"), (Stealth.Player.Backpack.FeetX, "inventory.feet") };
            for (int i = 0; i < places.Length; i++)
            {
                var rt = R(panel, $"Slot{i}", TopRight, TopRight, new Vector2(-28, -48 - i * (slot + 40)), new Vector2(slot, slot));
                var label = MetalBuilder.Caption(R(rt, "Label", BottomCenter, TopCenter, new Vector2(0, -2), new Vector2(slot + 30, 18)), L(places[i].Item2), 12, TextAnchor.UpperCenter);
                slots.Add(Slot(rt, places[i].Item1, slot - 12, label, true));
            }
            // the radio: no slot — it is never put down or handed over
            var row = R(panel, "Radio", BottomLeft, BottomLeft, new Vector2(18, 18), new Vector2(w - 36, radio));
            MetalBuilder.Well(Stretch(row, "Well"));
            ui.RadioIcon = Img(R(row, "Icon", Left, Left, new Vector2(8, 0), new Vector2(radio - 14, radio - 14)), Color.white);
            ui.RadioIcon.preserveAspect = true;
            ui.RadioIcon.raycastTarget = false;
            MetalBuilder.Caption(R(row, "Caption", TopLeft, TopLeft, new Vector2(radio + 6, -7), new Vector2(w - 36 - radio - 14, 16)), L("inventory.radio"), 12);
            ui.RadioName = MetalBuilder.Etched(R(row, "Name", BottomLeft, BottomLeft, new Vector2(radio + 6, 7), new Vector2(w - 36 - radio - 14, 28)), "", 17, TextAnchor.MiddleLeft, Face.Bold);
            ui.RadioRow = row;
            ui.RadioIcons = HudBuilder.RadioIcons();
        }

        /// <summary>
        /// The car's workbench above the open backpack (shown while the bench is open, InventoryUI.Bench): a steel plate with
        /// its 4 x 4 grid of pockets in a well on the left, «combine» right of it a little under the middle with what comes of it
        /// over the button (a picture and a name, or «result unknown»), and an (i) in the corner whose rules show on hover.
        /// </summary>
        internal static void BuildBenchPanel(UiElements e, Transform root, InventoryUI ui)
        {
            const float c = InventoryUI.Cell, pad = 14f, title = 30f, side = 170f, gap = 14f;
            int n = Stealth.Items.CraftBook.BenchSize;
            float gw = n * c, gh = n * c;
            float w = pad + gw + gap + side + pad, h = title + pad + gh + pad;
            var panel = R(root, "Bench", BottomCenter, BottomCenter, new Vector2(0, AboveBackpack(ui)), new Vector2(w, h));
            MetalBuilder.Plate(Stretch(panel, "Background", -8f));
            MetalBuilder.Caption(R(panel, "Title", TopLeft, TopLeft, new Vector2(pad, -4), new Vector2(gw + gap + side - 24, 24)), L("bench.title"), 16, TextAnchor.LowerLeft);
            MetalBuilder.Rule(panel, TopLeft, TopLeft, new Vector2(pad, -title), w - 2 * pad, UiPalette.Amber.A(0.7f));

            var grid = R(panel, "Grid", TopLeft, TopLeft, new Vector2(pad, -(title + pad)), new Vector2(gw, gh));
            grid.pivot = TopLeft;
            grid.anchoredPosition = new Vector2(pad, -(title + pad));
            MetalBuilder.Well(R(grid, "Lining", Center, Center, Vector2.zero, new Vector2(gw + 8, gh + 8)));
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    MetalBuilder.Pocket(R(grid, $"Pocket_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)));
            var cells = new List<Image>();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    cells.Add(Img(R(grid, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Glow.A(0f)));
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
            ui.CombineBackground = MetalBuilder.ButtonFace(Stretch(button, "Background"), hot: true);
            ui.CombineLabel = MetalBuilder.Etched(Stretch(button, "Label"), L("bench.combine"), 15, TextAnchor.MiddleCenter, Face.Bold);
            ui.ResultLabel = MetalBuilder.Etched(R(panel, "Result", TopLeft, BottomLeft, new Vector2(sx, mid - 14f + 4f), new Vector2(side, 36f)), "", 13, TextAnchor.LowerCenter, Face.Sans);
            ui.ResultIcon = Img(R(panel, "ResultIcon", TopLeft, BottomLeft, new Vector2(sx + side / 2f - 20f, mid - 14f + 42f), new Vector2(40f, 40f)), Color.white);
            ui.ResultIcon.preserveAspect = true;
            ui.ResultIcon.raycastTarget = false;
            ui.ResultIcon.gameObject.SetActive(false);

            // the (i): its tip over the panel while hovered
            var info = R(panel, "Info", TopRight, TopRight, new Vector2(-8, -5), new Vector2(20, 20));
            Img(info, Color.white, HudBuilder.Icon("info"));
            ui.InfoZone = info;
            var tip = R(panel, "InfoTip", TopRight, BottomRight, new Vector2(0, 8), new Vector2(370, 84));
            MetalBuilder.Plate(Stretch(tip, "Background"));
            MetalBuilder.Etched(Stretch(tip, "Text", 14f), L("bench.info"), 13, TextAnchor.MiddleLeft, Face.Sans);
            tip.gameObject.SetActive(false);
            ui.InfoTip = tip.gameObject;
            ui.QuestionIcon = HudBuilder.Icon("question");

            ui.BenchPanel = panel.gameObject;
            panel.gameObject.SetActive(false);
        }

        /// <summary>
        /// The car's crates above the open backpack (shown while the crates or the bench are open — over the bench's panel
        /// then, InventoryCratesView): a riveted plate with a 4 x 4 grid per crate in a row in a steel well, each with its number;
        /// a crate not fitted yet is hidden.
        /// </summary>
        internal static void BuildCratesPanel(Transform root, InventoryUI ui)
        {
            const float c = InventoryUI.Cell, pad = 14f, title = 30f, gap = 18f, label = 18f;
            int n = Stealth.Vehicles.CarCrates.Count, cols = Stealth.Vehicles.CarCrates.Columns, rows = Stealth.Vehicles.CarCrates.Rows;
            float gw = cols * c, gh = rows * c;
            float w = pad + n * gw + (n - 1) * gap + pad, h = title + label + gh + pad;
            // where the bench's panel is (InventoryCratesView lifts it over the bench's while that is open)
            var panel = R(root, "Crates", BottomCenter, BottomCenter, new Vector2(0, AboveBackpack(ui)), new Vector2(w, h));
            MetalBuilder.Plate(Stretch(panel, "Background", -8f));
            MetalBuilder.Caption(R(panel, "Title", TopLeft, TopLeft, new Vector2(pad, -4), new Vector2(w - 2 * pad, 24)), L("crates.title"), 16, TextAnchor.LowerLeft);
            MetalBuilder.Rule(panel, TopLeft, TopLeft, new Vector2(pad, -title), w - 2 * pad, UiPalette.Amber.A(0.7f));
            var boxes = new GameObject[n];
            var grids = new RectTransform[n];
            var items = new RectTransform[n];
            var highlights = new RectTransform[n];
            var cells = new List<Image>();
            for (int k = 0; k < n; k++)
            {
                float x0 = pad + k * (gw + gap);
                var box = R(panel, $"Crate{k + 1}", TopLeft, TopLeft, new Vector2(x0, -title), new Vector2(gw, label + gh));
                box.pivot = TopLeft;
                box.anchoredPosition = new Vector2(x0, -title);
                MetalBuilder.Etched(R(box, "Number", TopLeft, TopLeft, new Vector2(0, -1), new Vector2(gw, label - 2)), $"{k + 1}", 14, TextAnchor.MiddleLeft, Face.Mono);
                var grid = R(box, "Grid", TopLeft, TopLeft, new Vector2(0, -label), new Vector2(gw, gh));
                grid.pivot = TopLeft;
                grid.anchoredPosition = new Vector2(0, -label);
                MetalBuilder.Well(R(grid, "Lining", Center, Center, Vector2.zero, new Vector2(gw + 8, gh + 8)));
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                        MetalBuilder.Pocket(R(grid, $"Pocket_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)));
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                        cells.Add(Img(R(grid, $"Cell_{x}_{y}", TopLeft, TopLeft, new Vector2(x * c + 1, -(y * c + 1)), new Vector2(c - 2, c - 2)), UiPalette.Glow.A(0f)));
                items[k] = Stretch(grid, "Items");
                items[k].pivot = TopLeft;
                highlights[k] = Stretch(grid, "Highlights");
                highlights[k].pivot = TopLeft;
                boxes[k] = box.gameObject;
                grids[k] = grid;
            }
            ui.CratesPanel = panel.gameObject;
            ui.CrateBoxes = boxes;
            ui.CrateGrids = grids;
            ui.CrateItems = items;
            ui.CrateHighlights = highlights;
            ui.CrateCells = cells.ToArray();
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
