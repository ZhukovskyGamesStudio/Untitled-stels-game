using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// What the inventory shows each frame: the backpack's, the belt's and the hand's grids with their things, the dragged thing's ghost and the cells it would take, the team stash on its board, the tooltip.
    /// </summary>
    public sealed class InventoryGridView
    {
        // what it takes from the run (null with no game)
        static IRunView View => Run.View;

        readonly InventoryUI m_Ui;
        DrawnFrom<(PlayerInventory of, int version, int dragged, int recipes, int language, bool icons)> m_Things;
        DrawnFrom<(TeamStash of, int version, int dragged, int recipes, int language)> m_Stashed;
        DrawnFrom<(PlayerInventory of, int version, int language)> m_Value;
        DrawnFrom<bool> m_Grid;

        /// <summary>The recipes the team has made (a blueprint shows what it makes once it is known), −1 with no run.</summary>
        internal static int Recipes => View != null ? View.KnownRecipes : -1;

        internal InventoryGridView(InventoryUI owner)
        {
            m_Ui = owner;
        }

        internal void Draw(PlayerController me, PlayerInventory inv)
        {
            m_Ui.m_Expand = Mathf.MoveTowards(m_Ui.m_Expand, me.CursorMode ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            // Compact while walking around: small and quiet, it only shows what you carry.
            var scale = Vector3.one * Mathf.Lerp(InventoryUI.CompactScale, 1f, m_Ui.m_Expand);
            if (!m_Ui.Panel.localScale.Equals(scale)) m_Ui.Panel.localScale = scale; // (a write moves the whole canvas: only a change)
            float alpha = Mathf.Lerp(0.3f, 0.6f, m_Ui.m_Expand);
            Ui.Alpha(m_Ui.GridBackground, Mathf.Lerp(0.9f, 1f, m_Ui.m_Expand)); // the backpack itself: solid when open
            Ui.Alpha(m_Ui.HeaderBackground, alpha);
            bool header = m_Ui.m_Expand > 0.5f || inv.Items.Count > 0;
            Ui.Show(m_Ui.Header, header);
            if (header && m_Value.Renew((inv, inv.Version, Loc.Version))) SetIfChanged(m_Ui.ValueLabel, Loc.F("common.points", inv.Backpack.TotalValue));
            // the grid shows only while something is dragged: otherwise it is just the backpack with its things in it
            bool grid = m_Ui.Source != InventoryUI.DragSource.None;
            if (m_Grid.Renew(grid))
            {
                ShowCells(m_Ui.Cells, grid);
                ShowCells(m_Ui.BeltCells, grid); // (the pockets under these and the next show the grid)
                ShowCells(m_Ui.BenchCells, grid);
                ShowCells(m_Ui.CrateCells, grid);
            }
            int held = m_Ui.Source == InventoryUI.DragSource.Inventory ? m_Ui.DragIndex : -1;
            bool renew = m_Things.Renew((inv, inv.Version, held, Recipes, Loc.Version, InventoryUI.HasIcons));
            if (renew) DrawThings(inv, held);
            m_Ui.SlotsView.Draw(me, inv, renew);
            m_Ui.SlotsView.UpdateKeys();
            DrawBody(me);

            bool board = InventoryUI.Board != null && InventoryUI.Board.Visible && m_Ui.m_StashItems != null;
            if (board) DrawStashItems();
            m_Ui.BenchView.DrawBench(me, inv);
            m_Ui.CratesView.DrawCrates(me);

            m_Ui.m_Highlights.Begin();
            m_Ui.m_GhostBlocks.Begin();
            m_Ui.m_GhostIcons.Begin();
            m_Ui.BenchView.BenchHighlightPool?.Begin();
            m_Ui.CratesView.BeginHighlights();
            if (board) m_Ui.m_StashHighlights.Begin();
            bool dragging = m_Ui.Source != InventoryUI.DragSource.None;
            string hint = null;
            bool overSell = false;
            if (dragging)
            {
                var over = m_Ui.MouseTarget(me, out var cell);
                var target = cell - m_Ui.GrabCell;
                if (over is InventoryUI.Target.Backpack or InventoryUI.Target.Belt)
                {
                    bool ok = m_Ui.Source == InventoryUI.DragSource.Inventory
                        ? inv.Backpack.CanPlace(m_Ui.DragShape, m_Ui.DragRot, target.x, target.y, m_Ui.DragIndex)
                        : inv.Backpack.CanPlace(m_Ui.DragShape, m_Ui.DragRot, target.x, target.y);
                    Highlight(m_Ui.m_Highlights, target, ok);
                }
                else if (over == InventoryUI.Target.Bench && InventoryBenchView.BenchStash != null)
                {
                    int ignore = m_Ui.Source == InventoryUI.DragSource.Bench ? InventoryBenchView.BenchStash.IndexOf(m_Ui.DragBenched) : -1;
                    m_Ui.BenchView.HighlightBench(target, InventoryBenchView.BenchStash.CanPlace(m_Ui.DragShape, m_Ui.DragRot, target.x, target.y, ignore));
                }
                else if (over == InventoryUI.Target.Crate) m_Ui.CratesView.HighlightCrate(target);
                else if (over == InventoryUI.Target.Stash && board)
                {
                    int ignore = m_Ui.Source == InventoryUI.DragSource.Stash ? InventoryUI.Stash.IndexOf(m_Ui.m_DragStashed) : -1;
                    Highlight(m_Ui.m_StashHighlights, target, InventoryUI.Stash.CanPlace(m_Ui.DragShape, m_Ui.DragRot, target.x, target.y, ignore));
                }
                else if (over == InventoryUI.Target.Sell)
                {
                    overSell = true;
                    hint = Loc.F("inventory.sell_value", ItemCatalog.Value(m_Ui.DragShape, m_Ui.DragColor));
                }
                else if (m_Ui.Source == InventoryUI.DragSource.Inventory && InventoryDrops.AtHopper(me, me.Camera.ScreenPointToRay(m_Ui.MouseScreen)))
                    hint = Loc.F("use.hopper", ItemCatalog.Value(m_Ui.DragShape, m_Ui.DragColor));
                m_Ui.Ghost.anchoredPosition = m_Ui.MouseCanvas - new Vector2(m_Ui.GrabCell.x * InventoryUI.Cell + InventoryUI.Cell / 2f, -(m_Ui.GrabCell.y * InventoryUI.Cell + InventoryUI.Cell / 2f));
                AddShape(m_Ui.m_GhostBlocks, m_Ui.m_GhostIcons, Vector2Int.zero, m_Ui.DragShape, m_Ui.DragColor, m_Ui.DragRot, 0.75f);
            }
            m_Ui.m_Highlights.End();
            m_Ui.m_GhostBlocks.End();
            m_Ui.m_GhostIcons.EndOnTop();
            m_Ui.BenchView.BenchHighlightPool?.End();
            m_Ui.CratesView.EndHighlights();
            if (board)
            {
                m_Ui.m_StashHighlights.End();
                InventoryUI.Board.SellBackground.color = overSell ? UiPalette.MarkYellow : UiPalette.NoteYellow;
            }

            string tip = hint ?? (me.CursorMode && !dragging ? m_Ui.TooltipText : null);
            bool full = Time.time < m_Ui.FullUntil;
            if (full && tip == null) tip = Loc.T("inventory.full");
            if (tip == null && Time.time < m_Ui.m_FullChargeUntil) tip = Loc.T("inventory.full_charge");
            Ui.Show(m_Ui.Tooltip, tip != null);
            if (tip == null) return;
            var rt = m_Ui.Tooltip.rectTransform;
            if (m_Ui.Tooltip.text != tip)
            {
                // the note as wide as its words up to TooltipWidth, then as many lines tall as they take (its slip follows: UiBacking)
                m_Ui.Tooltip.text = tip;
                rt.sizeDelta = new Vector2(TooltipWidth, TooltipLine);
                float width = Mathf.Min(TooltipWidth, Mathf.Ceil(m_Ui.Tooltip.preferredWidth) + 2f);
                rt.sizeDelta = new Vector2(width, TooltipLine);
                rt.sizeDelta = new Vector2(width, Mathf.Max(TooltipLine, Mathf.Ceil(m_Ui.Tooltip.preferredHeight) + 2f));
            }
            // Without a cursor the note sits under the crosshair; near the screen's right or bottom edge it goes the other way.
            var at = me.CursorMode ? m_Ui.MouseCanvas : m_Ui.Canvas.rect.size / 2f;
            var pos = at + new Vector2(16f, -8f);
            var note = rt.sizeDelta;
            if (pos.x + note.x + 10f > m_Ui.Canvas.rect.width) pos.x = at.x - 16f - note.x;
            if (pos.y - note.y - 6f < 0f) pos.y = note.y + 6f;
            rt.anchoredPosition = pos;
        }

        static void ShowCells(Image[] cells, bool on)
        {
            if (cells != null) foreach (var c in cells) Ui.Alpha(c, on ? 0.16f : 0f);
        }

        /// <summary>The backpack's and the belt's things on their cells, all but the <paramref name="dragged"/> one.</summary>
        void DrawThings(PlayerInventory inv, int dragged)
        {
            m_Ui.m_Items.Begin();
            m_Ui.m_Icons.Begin();
            for (int i = 0; i < inv.Items.Count; i++)
            {
                if (i == dragged) continue;
                var e = inv.Items[i];
                if (InventorySlotsView.InSlot(e)) continue; // the hand, the quick slots, the body's slots: drawn in their slots
                AddShape(m_Ui.m_Items, m_Ui.m_Icons, new Vector2Int(InventoryUI.UiColumn(e.X), e.Y), e.Shape, e.Color, e.Rot, 1f);
            }
            m_Ui.m_Items.End();
            Ui.Show(m_Ui.BeltPanel, inv.Backpack.HasBelt);
            m_Ui.m_Icons.EndOnTop(); // (the pictures over the cells)
        }

        /// <summary>The body panel: shown while the inventory is open, its marks where the body is hurt.</summary>
        void DrawBody(PlayerController me)
        {
            if (m_Ui.BodyPanel == null) return;
            float bodyAlpha = Mathf.InverseLerp(0.5f, 1f, m_Ui.m_Expand);
            if (m_Ui.BodyPanel.alpha != bodyAlpha) m_Ui.BodyPanel.alpha = bodyAlpha;
            if (m_Ui.LegsMark != null) Ui.Show(m_Ui.LegsMark, TraumaRules.Has(me.Traumas, Trauma.Legs));
            if (m_Ui.LungsMark != null) Ui.Show(m_Ui.LungsMark, TraumaRules.Has(me.Traumas, Trauma.Lungs));
        }

        internal void DrawStashItems()
        {
            var stash = InventoryUI.Stash;
            int dragged = stash != null && m_Ui.Source == InventoryUI.DragSource.Stash ? stash.IndexOf(m_Ui.m_DragStashed) : -1;
            if (!m_Stashed.Renew((stash, stash != null ? stash.Version : -1, dragged, Recipes, Loc.Version))) return;
            m_Ui.m_StashItems.Begin();
            m_Ui.m_StashIcons.Begin();
            if (stash != null)
                for (int i = 0; i < stash.Items.Count; i++)
                {
                    if (i == dragged) continue;
                    var e = stash.Items[i];
                    AddShape(m_Ui.m_StashItems, m_Ui.m_StashIcons, new Vector2Int(e.X, e.Y), e.Shape, e.Color, e.Rot, 1f);
                }
            m_Ui.m_StashItems.End();
            m_Ui.m_StashIcons.EndOnTop();
            SetIfChanged(InventoryUI.Board.ValueLabel, Loc.F("stash.title", stash != null ? stash.TotalValue : 0));
        }

        internal static void SetIfChanged(Text t, string text)
        {
            if (t.text != text) t.text = text;
        }

        /// <summary>Marks the cells the dragged item would take at <paramref name="target"/>: green if it fits.</summary>
        internal void Highlight(UiPool<Image> pool, Vector2Int target, bool ok)
        {
            foreach (var cc in ItemCatalog.RotatedCells(m_Ui.DragShape, m_Ui.DragRot))
            {
                var h = pool.Next();
                h.rectTransform.anchoredPosition = new Vector2((InventoryUI.UiColumn(target.x) + cc.x) * InventoryUI.Cell + 1, -((target.y + cc.y) * InventoryUI.Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.45f) : UiPalette.Stamp.A(0.4f);
            }
        }

        internal static void AddShape(UiPool<InventoryBlockView> pool, UiPool<Image> icons, Vector2Int origin, int shape, int color, int rot, float alpha)
        {
            var c = ItemCatalog.UiColor(shape, color);
            foreach (var cell in ItemCatalog.RotatedCells(shape, rot))
                pool.Next().Set(new Vector2((origin.x + cell.x) * InventoryUI.Cell + 2, -((origin.y + cell.y) * InventoryUI.Cell + 2)), InventoryUI.Cell - 4, c, alpha);
            var sprite = InventoryUI.IconOf(shape);
            if (sprite == null) return;
            // the picture over the cells (made for the base turn), turned and mirrored with the item
            var size = ItemCatalog.Size(ItemCatalog.Shapes[shape].Cells);
            var turned = ItemCatalog.Size(ItemCatalog.RotatedCells(shape, rot));
            var img = icons.Next();
            var rt = img.rectTransform;
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, alpha);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size.x * InventoryUI.Cell - 2, size.y * InventoryUI.Cell - 2);
            rt.anchoredPosition = new Vector2((origin.x + turned.x / 2f) * InventoryUI.Cell, -(origin.y + turned.y / 2f) * InventoryUI.Cell);
            rt.localScale = new Vector3(ItemCatalog.IsMirrored(rot) ? -1f : 1f, 1f, 1f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -90f * (rot & 3)); // a quarter turn clockwise per step (RotatedCells)
            if (shape == ItemCatalog.Blueprint) { InventoryBenchView.DrawBlueprint(icons, origin, color, turned, alpha); return; }
            if (shape != ItemCatalog.Flashlight) return;
            // the flashlight's charge: a thin bar along the bottom of its cells, green when full, red when nearly empty
            float k = Mathf.Clamp01(color / (float)ItemCatalog.FullCharge);
            var bar = icons.Next();
            var b = bar.rectTransform;
            bar.sprite = null;
            bar.raycastTarget = false;
            bar.color = new Color(Mathf.Lerp(1f, 0.3f, k), Mathf.Lerp(0.25f, 0.95f, k), 0.2f, alpha);
            b.pivot = new Vector2(0f, 0f);
            b.localScale = Vector3.one;
            b.localRotation = Quaternion.identity;
            float w = turned.x * InventoryUI.Cell - 8f, h = turned.y * InventoryUI.Cell;
            b.sizeDelta = new Vector2(Mathf.Max(2f, w * k), 4f);
            b.anchoredPosition = new Vector2(origin.x * InventoryUI.Cell + 4f, -(origin.y * InventoryUI.Cell + h) + 4f);
        }

        internal void HideDynamic()
        {
            m_Things.Forget();
            m_Ui.m_Items.Begin(); m_Ui.m_Items.End();
            m_Ui.m_Icons.Begin(); m_Ui.m_Icons.End();
            m_Ui.m_GhostBlocks.Begin(); m_Ui.m_GhostBlocks.End();
            m_Ui.m_GhostIcons.Begin(); m_Ui.m_GhostIcons.End();
            m_Ui.SlotsView.Hide();
            if (m_Ui.BodyPanel != null) m_Ui.BodyPanel.alpha = 0f;
            m_Ui.m_Highlights.Begin(); m_Ui.m_Highlights.End();
            m_Ui.BenchView.HideBench();
            m_Ui.CratesView.HideCrates();
            Ui.Show(m_Ui.Tooltip, false);
        }

        /// <summary>The widest a tooltip note gets before its words wrap, and the height of one of its lines (canvas units).</summary>
        const float TooltipWidth = 420f, TooltipLine = 22f;
    }
}
