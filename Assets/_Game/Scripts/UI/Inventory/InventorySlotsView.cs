using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The inventory's one-thing slots (<see cref="ItemSlot"/>): the hand, the quick slots above the backpack (their keys on
    /// them), the body's head, belt and feet. Draws each slot's thing upright and fitted, finds the slot under the cursor,
    /// tints the one something is dragged over: green if it would go there, red if not.
    /// </summary>
    public sealed class InventorySlotsView
    {
        readonly InventoryUI m_Ui;
        DrawnFrom<(int keys, int language)> m_Keys;

        internal InventorySlotsView(InventoryUI owner)
        {
            m_Ui = owner;
        }

        internal void Awake()
        {
            foreach (var s in m_Ui.Slots)
            {
                if (s == null || s.Items == null) continue;
                s.Blocks = new UiPool<InventoryBlockView>(m_Ui.BlockPrefab, s.Items);
                s.Icons = new UiPool<Image>(m_Ui.HighlightPrefab, s.Items);
                if (s.Background != null) s.Own = s.Background.color;
            }
        }

        /// <summary>Whether a slot can be used now: the body's slots only while the inventory is open.</summary>
        bool Live(ItemSlot s) => s != null && s.Root != null && s.Root.gameObject.activeInHierarchy && (!s.OpenOnly || m_Ui.m_Expand > 0.5f);

        /// <summary>The slot under the cursor (its place code), false if none.</summary>
        internal bool Under(Vector2 screen, out byte place)
        {
            foreach (var s in m_Ui.Slots)
                if (Live(s) && RectTransformUtility.RectangleContainsScreenPoint(s.Root, screen, null))
                {
                    place = s.X;
                    return true;
                }
            place = 0;
            return false;
        }

        /// <summary>Whether a thing is drawn in a slot rather than on a grid.</summary>
        internal static bool InSlot(InventoryEntry e) => Backpack.InHand(e) || Backpack.InQuick(e) || Backpack.WornIn(e) != WearSlot.None;

        /// <summary>The slots' things, when they are to be drawn anew (<paramref name="renew"/>), and the tint of the slot something is dragged over.</summary>
        internal void Draw(PlayerController me, PlayerInventory inv, bool renew)
        {
            bool dragging = m_Ui.Source != InventoryUI.DragSource.None;
            bool over = dragging && m_Ui.MouseTarget(me, out _) == InventoryUI.Target.Slot;
            foreach (var s in m_Ui.Slots)
            {
                if (s?.Blocks == null) continue;
                if (renew) DrawThing(s, inv);
                if (s.Background == null) continue;
                var tint = over && m_Ui.OverSlot == s.X ? (m_Ui.Drops.SlotTakes(inv, s.X) ? UiPalette.Ready : UiPalette.Alert) : s.Own;
                s.Background.color = tint;
            }
        }

        void DrawThing(ItemSlot s, PlayerInventory inv)
        {
            s.Blocks.Begin();
            s.Icons.Begin();
            int idx = inv.Backpack.IndexIn(s.X);
            if (idx >= 0 && !(m_Ui.Source == InventoryUI.DragSource.Inventory && idx == m_Ui.DragIndex))
            {
                // the thing upright in the slot, centred, scaled down to fit
                var e = inv.Items[idx];
                var size = ItemCatalog.Size(ItemCatalog.Shapes[e.Shape].Cells);
                float k = Mathf.Min(1f, s.Fit / (Mathf.Max(size.x, size.y) * InventoryUI.Cell));
                s.Items.localScale = Vector3.one * k;
                s.Items.anchoredPosition = new Vector2(-size.x * InventoryUI.Cell * k / 2f, size.y * InventoryUI.Cell * k / 2f);
                InventoryGridView.AddShape(s.Blocks, s.Icons, Vector2Int.zero, e.Shape, e.Color, 0, 1f);
            }
            s.Blocks.End();
            s.Icons.EndOnTop();
        }

        internal void Hide()
        {
            foreach (var s in m_Ui.Slots)
            {
                if (s?.Blocks == null) continue;
                s.Blocks.Begin(); s.Blocks.End();
                s.Icons.Begin(); s.Icons.End();
            }
        }

        /// <summary>The quick slots' captions: the keys bound to them now (rebindable in the Controls tab).</summary>
        internal void UpdateKeys()
        {
            if (!m_Keys.Renew((Controls.Version, Loc.Version))) return;
            foreach (var s in m_Ui.Slots)
            {
                if (s?.Label == null) continue;
                string text = s.X >= Backpack.QuickX0 && s.X < Backpack.QuickX0 + Backpack.QuickSlots
                    ? Controls.Label(Controls.QuickAction(s.X - Backpack.QuickX0))
                    : s.X == Backpack.HandX ? Loc.T("inventory.hand")
                    : s.X == Backpack.HeadX ? Loc.T("inventory.head")
                    : s.X == Backpack.WornX ? Loc.T("inventory.belt_slot")
                    : s.X == Backpack.FeetX ? Loc.T("inventory.feet") : "";
                if (s.Label.text != text) s.Label.text = text;
            }
        }
    }
}
