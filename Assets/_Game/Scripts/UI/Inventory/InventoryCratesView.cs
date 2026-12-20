using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The inventory and the car's crates (<see cref="CarCrateStack"/>): the grid of every fitted crate in a row above the
    /// backpack, while the crates are open (<see cref="PlayerController.AtCrates"/>) or the workbench is (over its panel,
    /// so a recipe's things go from the crates onto the bench straight away — the user, 2026-12-18). Things go between the
    /// backpack, the crates and the bench by drag; a click takes one into the backpack.
    /// </summary>
    public sealed class InventoryCratesView
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static GameUpgradeBench UpgradeBench => Run.UpgradeBench;

        readonly InventoryUI m_Ui;

        internal InventoryCratesView(InventoryUI owner)
        {
            m_Ui = owner;
        }

        UiPool<InventoryBlockView>[] m_Items;
        UiPool<Image>[] m_Icons, m_Highlights;
        DrawnFrom<(TeamStash of, int version, int dragged, int recipes, int language)>[] m_Things;

        /// <summary>The thing dragged out of a crate, and its crate.</summary>
        internal InventoryEntry DragCrated;
        internal int DragCrate = -1;

        /// <summary>The crate whose cell <see cref="InventoryUI.MouseTarget"/> found under the cursor (−1 none).</summary>
        internal int OverCrate = -1;

        /// <summary>The gap between the bench's panel and the crates' over it, canvas units.</summary>
        internal const float OverBench = 10f;

        float m_Base = float.NaN;

        internal void AwakeCrates()
        {
            var items = m_Ui.CrateItems;
            if (items == null || items.Length == 0) return;
            int n = items.Length;
            m_Items = new UiPool<InventoryBlockView>[n];
            m_Things = new DrawnFrom<(TeamStash of, int version, int dragged, int recipes, int language)>[n];
            m_Icons = new UiPool<Image>[n];
            m_Highlights = new UiPool<Image>[n];
            for (int i = 0; i < n; i++)
            {
                m_Items[i] = new UiPool<InventoryBlockView>(m_Ui.BlockPrefab, items[i]);
                m_Icons[i] = new UiPool<Image>(m_Ui.HighlightPrefab, items[i]);
                m_Highlights[i] = new UiPool<Image>(m_Ui.HighlightPrefab, m_Ui.CrateHighlights[i]);
            }
        }

        /// <summary>A crate of the stack that is fitted (null: not fitted, or no game).</summary>
        internal static TeamStash CrateOf(int number) => InRun && number >= 0 && UpgradeBench.CrateFitted(number) ? UpgradeBench.Crate(number) : null;

        bool Open(PlayerController me) => m_Ui.CratesPanel != null && m_Items != null && me != null && (me.AtCrates || me.AtBench) && InRun;

        int Shown => m_Ui.CrateGrids != null ? Mathf.Min(m_Ui.CrateGrids.Length, CarCrates.Count) : 0;

        /// <summary>A cell of a crate's grid under the cursor.</summary>
        internal InventoryUI.Target CrateTarget(PlayerController me, out Vector2Int cell)
        {
            cell = default;
            OverCrate = -1;
            if (!Open(me)) return InventoryUI.Target.None;
            for (int n = 0; n < Shown; n++)
            {
                if (CrateOf(n) == null || !InventoryUI.CellIn(m_Ui.CrateGrids[n], null, m_Ui.MouseScreen, out cell)) continue;
                OverCrate = n;
                return InventoryUI.Target.Crate;
            }
            return InventoryUI.Target.None;
        }

        internal void BeginCrateDrag(Vector2Int cell, bool press)
        {
            var crate = CrateOf(OverCrate);
            int idx = crate != null ? crate.IndexAt(cell) : -1;
            if (idx < 0) return;
            var e = crate.Items[idx];
            m_Ui.TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
            if (!press) return;
            m_Ui.Source = InventoryUI.DragSource.Crate;
            DragCrated = e;
            DragCrate = OverCrate;
            m_Ui.StartShape(e, cell);
        }

        /// <summary>The dragged thing still lies in its crate.</summary>
        internal bool StillThere()
        {
            var crate = CrateOf(DragCrate);
            return crate != null && crate.IndexOf(DragCrated) >= 0;
        }

        /// <summary>The dragged thing let go over a cell of the crate under the cursor: from the backpack, another crate or the bench.</summary>
        internal void DropOnCrate(PlayerInventory inv, byte x, byte y, byte rot)
        {
            var crate = CrateOf(OverCrate);
            if (crate == null) return;
            bool placed = true;
            var from = m_Ui.Source;
            if (from == InventoryUI.DragSource.Inventory && crate.CanPlace(m_Ui.DragShape, rot, x, y)) inv.Bench.RequestCrate(OverCrate, m_Ui.DragIndex, x, y, rot);
            else if (from == InventoryUI.DragSource.Crate && crate.CanPlace(m_Ui.DragShape, rot, x, y, DragCrate == OverCrate ? crate.IndexOf(DragCrated) : -1))
                inv.Bench.RequestCrateMove(CarCrates.Pair(DragCrate, OverCrate), DragCrated, x, y, rot);
            else if (from == InventoryUI.DragSource.Bench && crate.CanPlace(m_Ui.DragShape, rot, x, y))
                inv.Bench.RequestCrateMove(CarCrates.Pair(CarCrates.Bench, OverCrate), m_Ui.DragBenched, x, y, rot);
            else placed = false;
            if (placed) Sfx.Ui(Sfx.Bank?.Stash, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from a crate onto a cell of the workbench.</summary>
        internal void CrateToBench(PlayerInventory inv, byte x, byte y, byte rot)
        {
            inv.Bench.RequestCrateMove(CarCrates.Pair(DragCrate, CarCrates.Bench), DragCrated, x, y, rot);
            Sfx.Ui(Sfx.Bank?.Stash, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from a crate into a cell of the backpack (or the hand: <see cref="Backpack.HandX"/>).</summary>
        internal void UncrateTo(PlayerInventory inv, byte x, byte y, byte rot)
        {
            inv.Bench.RequestUncrate(DragCrate, DragCrated, x, y, rot);
            Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from a crate let go off every grid (or clicked): into the first free spot of the backpack.</summary>
        internal void CrateToBackpack(PlayerInventory inv)
        {
            if (inv.Backpack.FindSpot(m_Ui.DragShape, out var x, out var y, out var r)) UncrateTo(inv, x, y, r);
            else m_Ui.FullUntil = Time.time + 1.5f;
        }

        internal void BeginHighlights()
        {
            if (m_Highlights == null) return;
            foreach (var h in m_Highlights) h.Begin();
        }

        internal void EndHighlights()
        {
            if (m_Highlights == null) return;
            foreach (var h in m_Highlights) h.End();
        }

        /// <summary>The cells the dragged thing would take in the crate under the cursor: green if it fits, red if not.</summary>
        internal void HighlightCrate(Vector2Int target)
        {
            var crate = CrateOf(OverCrate);
            if (crate == null || m_Highlights == null) return;
            int ignore = m_Ui.Source == InventoryUI.DragSource.Crate && DragCrate == OverCrate ? crate.IndexOf(DragCrated) : -1;
            bool ok = crate.CanPlace(m_Ui.DragShape, m_Ui.DragRot, target.x, target.y, ignore);
            foreach (var cc in ItemCatalog.RotatedCells(m_Ui.DragShape, m_Ui.DragRot))
            {
                var h = m_Highlights[OverCrate].Next();
                h.rectTransform.anchoredPosition = new Vector2((target.x + cc.x) * InventoryUI.Cell + 1, -((target.y + cc.y) * InventoryUI.Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.45f) : UiPalette.Stamp.A(0.4f);
            }
        }

        internal void DrawCrates(PlayerController me)
        {
            bool open = Open(me);
            if (m_Ui.CratesPanel == null) return;
            if (m_Ui.CratesPanel.activeSelf != open) m_Ui.CratesPanel.SetActive(open);
            if (!open) return;
            // over the bench's panel while it is open, else where the bench's would be
            var panel = (RectTransform)m_Ui.CratesPanel.transform;
            if (float.IsNaN(m_Base)) m_Base = panel.anchoredPosition.y;
            float y = m_Base;
            if (m_Ui.BenchPanel != null && m_Ui.BenchPanel.activeSelf)
            {
                var bench = (RectTransform)m_Ui.BenchPanel.transform;
                y = bench.anchoredPosition.y + bench.rect.height + OverBench;
            }
            if (!Mathf.Approximately(panel.anchoredPosition.y, y)) panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, y);
            for (int n = 0; n < Shown; n++)
            {
                var crate = CrateOf(n);
                var box = m_Ui.CrateBoxes != null && n < m_Ui.CrateBoxes.Length ? m_Ui.CrateBoxes[n] : null;
                if (box != null && box.activeSelf != (crate != null)) box.SetActive(crate != null);
                int dragged = crate != null && m_Ui.Source == InventoryUI.DragSource.Crate && DragCrate == n ? crate.IndexOf(DragCrated) : -1;
                if (m_Things[n].Renew((crate, crate != null ? crate.Version : -1, dragged, InventoryGridView.Recipes, Loc.Version))) DrawThings(n, crate, dragged);
            }
        }

        void DrawThings(int n, TeamStash crate, int dragged)
        {
            m_Items[n].Begin();
            m_Icons[n].Begin();
            if (crate != null)
                for (int i = 0; i < crate.Items.Count; i++)
                {
                    if (i == dragged) continue;
                    var e = crate.Items[i];
                    InventoryGridView.AddShape(m_Items[n], m_Icons[n], new Vector2Int(e.X, e.Y), e.Shape, e.Color, e.Rot, 1f);
                }
            m_Items[n].End();
            m_Icons[n].EndOnTop();
        }

        internal void HideCrates()
        {
            if (m_Ui.CratesPanel != null && m_Ui.CratesPanel.activeSelf) m_Ui.CratesPanel.SetActive(false);
        }
    }
}
