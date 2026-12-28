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
using static Stealth.EditorTools.MinigameBuilder;
using static Stealth.EditorTools.InventoryScreenBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's cheat panel (F4, see <see cref="UIBuilder"/>): its tabs and grids of buttons.
    /// </summary>
    public static class CheatPanelBuilder
    {
        /// <summary>
        /// The F4 cheat panel: its own canvas with a raycaster (the HUD takes no clicks), hidden until opened; four tabs along
        /// the top, a page each (<see cref="CheatPanel.Tab"/>): the cheats, the locations, the items, the car.
        /// </summary>
        internal static void BuildCheatPanel(UiElements e, Transform content)
        {
            var holder = R(content, "Cheats", Center, Center, Vector2.zero, Vector2.zero);
            holder.gameObject.AddComponent<Canvas>();
            holder.gameObject.AddComponent<GraphicRaycaster>();
            var panel = holder.gameObject.AddComponent<CheatPanel>();
            var root = R(holder, "Panel", Center, Center, Vector2.zero, new Vector2(960, 580));
            MetalBuilder.Plate(root).raycastTarget = true;
            panel.Root = root.gameObject;
            panel.CurrentColor = UiPalette.Amber;

            // the tabs along the top
            var tabs = R(root, "Tabs", TopCenter, TopCenter, new Vector2(0, -18), new Vector2(900, 36));
            var row = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = true;
            var tabKeys = new[] { "cheats.tab_cheats", "cheats.tab_houses", "cheats.tab_items", "cheats.tab_car", "cheats.tab_camp" };
            if (tabKeys.Length != System.Enum.GetValues(typeof(CheatPanel.Tab)).Length) throw new System.InvalidOperationException("CheatPanel: a label per tab");
            panel.Tabs = tabKeys.Select((k, i) => ButtonIn(e, tabs, "Tab" + (CheatPanel.Tab)i, L(k), 36)).ToArray();
            RuleLine(root, TopCenter, TopCenter, new Vector2(0, -64), 900, UiPalette.Amber.A(0.8f), 2f);
            var pages = tabKeys.Select((_, i) => R(root, "Page" + (CheatPanel.Tab)i, TopCenter, TopCenter, new Vector2(0, -76), new Vector2(900, 488))).ToArray();
            panel.Pages = pages.Select(p => p.gameObject).ToArray();

            // 1: the cheats
            var col = Column(pages[0], "Column", Vector2.zero, 420, 7f);
            panel.KillRobots = ButtonIn(e, col, "KillRobots", L("cheats.kill_robots"), 36);
            panel.Invulnerable = ButtonIn(e, col, "Invulnerable", "", 36);
            panel.Invisible = ButtonIn(e, col, "Invisible", "", 36);
            panel.Ghost = ButtonIn(e, col, "Ghost", "", 36);
            panel.Quota = ButtonIn(e, col, "Quota", L("cheats.quota"), 36);
            panel.ToHatch = ButtonIn(e, col, "ToHatch", L("cheats.to_hatch"), 36);
            panel.RevealMap = ButtonIn(e, col, "RevealMap", L("cheats.reveal_map"), 36);

            // 2: start a house of any kind right now (one button per HouseKind, in its order)
            var houses = CheatGrid(pages[1], "Houses", Vector2.zero, new Vector2(900, 300), new Vector2(288, 40), 3);
            panel.Houses = System.Enum.GetValues(typeof(Stealth.Level.HouseKind)).Cast<Stealth.Level.HouseKind>()
                .Select(k => CheatButton(e, houses, "House" + k, L(Stealth.Level.HouseKinds.NameKey(k)), 17)).ToArray();
            // …and, next to the test rooms, the furniture showroom: everyone onto a flat platform with every piece of furniture
            panel.Showroom = CheatButton(e, houses, "Showroom", L("cheats.showroom"), 17);
            // …and the robot zoo: one robot of every kind, each in a pen it cannot leave
            panel.Zoo = CheatButton(e, houses, "Zoo", L("cheats.zoo"), 17);
            // …and the nurse's ward: one room with a bed and a nurse, to try what her sedative does
            panel.Ward = CheatButton(e, houses, "Ward", L("cheats.ward"), 17);

            // 3: an item of any kind in front of you (its own rarity), its icon left of its name (set by the panel); no old
            // tetris pieces; the check box over them hides what is only fuel
            var filter = CheatGrid(pages[2], "Filter", Vector2.zero, new Vector2(900, 30), new Vector2(320, 30), 1);
            filter.GetComponent<GridLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            panel.OnlyInteractive = CheatButton(e, filter, "OnlyInteractive", "", 15);
            // (every item fits on the page: the rows get lower as the catalogue grows, the icon with them)
            const int itemColumns = 6;
            const float itemGap = 4f, itemsHeight = 450f;
            int itemCount = Enumerable.Range(0, ItemCatalog.Shapes.Length).Count(i => CheatPanel.Shown(i, false));
            int itemRows = (itemCount + itemColumns - 1) / itemColumns;
            float cellHeight = Mathf.Floor(Mathf.Min(36f, (itemsHeight - itemGap * (itemRows - 1)) / itemRows));
            float iconSize = cellHeight - 6f;
            var items = CheatGrid(pages[2], "Items", new Vector2(0, -38), new Vector2(900, itemsHeight), new Vector2(145, cellHeight), itemColumns, itemGap);
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            panel.Items = ItemCatalog.Shapes.Select((s, i) =>
            {
                if (ItemCatalog.IsPiece(i)) return null;
                var b = CheatButton(e, items, "Item_" + s.Id, "", 11);
                var icon = visuals != null && visuals.Icons != null && i < visuals.Icons.Length ? visuals.Icons[i] : null;
                // the icon's left edge 5 from the button's, the name to the right of it (R's pivot is its anchor: the left edge)
                var img = Img(R(b.transform, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5, 0), new Vector2(iconSize, iconSize)), Color.white, icon);
                img.preserveAspect = true;
                img.raycastTarget = false;
                var text = b.GetComponentInChildren<Text>();
                text.rectTransform.offsetMin = new Vector2(5 + iconSize + 4, 1);
                text.rectTransform.offsetMax = new Vector2(-4, -1);
                text.alignment = TextAnchor.MiddleLeft;
                text.verticalOverflow = VerticalWrapMode.Truncate; // (best fit shrinks a long name into the button, never over its edge)
                return b;
            }).ToArray();

            // 4: the car's upgrades at any level (a row per upgrade: its name, then a button per level 0..3)
            const int levels = Stealth.Vehicles.CarUpgrades.MaxLevelled + 1;
            var upgrades = Column(pages[3], "Upgrades", Vector2.zero, 640, 8f);
            var all = System.Enum.GetValues(typeof(Stealth.Vehicles.CarUpgrade)).Cast<Stealth.Vehicles.CarUpgrade>().ToArray();
            panel.UpgradeRows = new GameObject[all.Length];
            panel.UpgradeLevels = new Button[all.Length * levels];
            foreach (var u in all)
            {
                var line = R(upgrades, u.ToString(), Center, Center, Vector2.zero, Vector2.zero);
                Fixed(line, 36);
                var h = line.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 8;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = false;
                h.childForceExpandHeight = true;
                var name = MetalBuilder.Etched(R(line, "Name", Center, Center, Vector2.zero, Vector2.zero), "", 18, TextAnchor.MiddleLeft, Face.Caps);
                SetText(name, L(Stealth.Game.GameManager.UpgradeKey(u)));
                Fixed(name, 36, 280);
                for (int level = 0; level < levels; level++)
                {
                    var b = ButtonIn(e, line, "Level" + level, level.ToString(), 36);
                    Fixed(b, 36, 76);
                    panel.UpgradeLevels[(int)u * levels + level] = b;
                }
                panel.UpgradeRows[(int)u] = line.gameObject;
            }

            // 5: the camp of survivors (Docs/Metaprogression.md): a row per building — its name, a button per level 0..4
            // (above its top hidden by the panel) — and «start the camp from nothing»
            var campCol = Column(pages[4], "Camp", Vector2.zero, 640, 8f);
            panel.CampButtons = new Button[Stealth.Game.MetaProgress.BuildingCount * CheatPanel.CampLevels];
            for (int bi = 0; bi < Stealth.Game.MetaProgress.BuildingCount; bi++)
            {
                var building = (Stealth.Game.CampBuilding)bi;
                var line = R(campCol, building.ToString(), Center, Center, Vector2.zero, Vector2.zero);
                Fixed(line, 36);
                var h = line.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 8;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = false;
                h.childForceExpandHeight = true;
                var name = MetalBuilder.Etched(R(line, "Name", Center, Center, Vector2.zero, Vector2.zero), "", 18, TextAnchor.MiddleLeft, Face.Caps);
                SetText(name, L(Stealth.Game.MetaRules.NameKey(building)));
                Fixed(name, 36, 240);
                for (int level = 0; level < CheatPanel.CampLevels; level++)
                {
                    var b = ButtonIn(e, line, "Level" + level, level.ToString(), 36);
                    Fixed(b, 36, 64);
                    panel.CampButtons[bi * CheatPanel.CampLevels + level] = b;
                }
            }
            Spacer(campCol, 10);
            panel.CampReset = ButtonIn(e, campCol, "CampReset", L("cheats.camp_reset"), 36);

            for (int i = 1; i < pages.Length; i++) pages[i].gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        /// <summary>A grid of equal buttons on a cheat panel page, top centre.</summary>
        internal static RectTransform CheatGrid(Transform page, string name, Vector2 pos, Vector2 size, Vector2 cell, int columns, float gap = 8f)
        {
            var rt = R(page, name, TopCenter, TopCenter, pos, size);
            var grid = rt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = cell;
            grid.spacing = new Vector2(gap, gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.childAlignment = TextAnchor.UpperCenter;
            return rt;
        }

        /// <summary>A button of a cheat grid: its label shrinks to fit (long item names).</summary>
        internal static Button CheatButton(UiElements e, Transform grid, string name, string label, int size)
        {
            var b = Instance<Button>(e.Button, grid, name);
            var t = b.GetComponentInChildren<Text>();
            SetText(t, label);
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 9;
            t.resizeTextMaxSize = size;
            return b;
        }
    }
}
