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
    /// The inventory and the shelves of the car's bed: surfaces like the bed (play of P48c, 2026-12-06 — they were grids
    /// opened with E). With the inventory open at the car each fitted shelf in reach shows its grid on its board
    /// (<see cref="CarShelf.Surface"/>); a thing of the backpack goes onto the cells under the cursor, a thing lying there
    /// is dragged off it (or onto other cells of the same shelf), a click takes it into the backpack.
    /// </summary>
    public sealed class InventoryShelfView
    {
        readonly InventoryUI m_Ui;

        internal InventoryShelfView(InventoryUI owner)
        {
            m_Ui = owner;
        }

        readonly UiPool<Image>[] m_ShelfHighlights = new UiPool<Image>[CarShelves.Count];

        static CarShelf ShelfOf(int number) => Car.Active != null ? Car.Active.Shelf(number) : null;

        /// <summary>The car's surfaces (the bed, the shelves) show their grids: the inventory open or a drag, at the car.</summary>
        internal bool SurfacesShown(PlayerController me)
        {
            var gm = GameManager.Instance;
            return Car.Active != null && gm != null && me != null && (me.CursorMode || m_Ui.Source != InventoryUI.DragSource.None) &&
                   gm.Phase is RunPhase.Sewer or RunPhase.Playing &&
                   (Car.Active.transform.position - me.transform.position).magnitude <= InventoryCarBed.CarReach;
        }

        /// <summary>The cell of a grid board the ray meets on its face (and how far along the ray), if it meets it within the grid.</summary>
        static bool CellOnRay(RectTransform grid, Ray ray, out Vector2Int cell, out float distance)
        {
            cell = default;
            var plane = new Plane(grid.forward, grid.position);
            if (!plane.Raycast(ray, out distance) || distance <= 0f) return false;
            Vector2 local = grid.InverseTransformPoint(ray.GetPoint(distance));
            cell = new Vector2Int(Mathf.FloorToInt(local.x / InventoryUI.Cell), Mathf.FloorToInt(-local.y / InventoryUI.Cell));
            return grid.rect.Contains(local);
        }

        /// <summary>The nearest fitted shelf in reach whose grid the ray meets (−1 none), and the cell it meets.</summary>
        static int ShelfUnder(PlayerController me, Ray ray, out Vector2Int cell)
        {
            cell = default;
            var gm = GameManager.Instance;
            if (gm == null || me == null) return -1;
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int n = 0; n < CarShelves.Count; n++)
            {
                var shelf = ShelfOf(n);
                if (shelf == null || shelf.Surface == null || shelf.Surface.Grid == null || !gm.UpgradeBench.AtShelf(me.transform.position, n)) continue;
                if (!CellOnRay(shelf.Surface.Grid, ray, out var c, out float d) || d >= bestDistance) continue;
                best = n;
                bestDistance = d;
                cell = c;
            }
            return best;
        }

        /// <summary>The thing lying on a shelf where the ray points (its shelf, −1 none).</summary>
        internal static int ShelvedUnder(PlayerController me, Ray ray, out InventoryEntry thing, out Vector2Int cell)
        {
            thing = default;
            int n = ShelfUnder(me, ray, out cell);
            var stash = n >= 0 ? GameManager.Instance.UpgradeBench.Shelf(n) : null;
            int idx = stash != null ? stash.IndexAt(cell) : -1;
            if (idx < 0) return -1;
            thing = stash.Items[idx];
            return n;
        }

        /// <summary>A cell of a shelf's grid under the cursor (while the car's surfaces are shown).</summary>
        internal InventoryUI.Target ShelfTarget(PlayerController me, out Vector2Int cell)
        {
            cell = default;
            // a shelf takes what the backpack holds and its own things (nothing else: the bed's, the world's, another
            // shelf's are let go there as off a grid — into the backpack); with nothing dragged, its things are picked up
            bool takes = m_Ui.Source is InventoryUI.DragSource.None or InventoryUI.DragSource.Inventory or InventoryUI.DragSource.Shelf;
            m_Ui.OverShelf = takes && SurfacesShown(me) ? ShelfUnder(me, me.Camera.ScreenPointToRay(m_Ui.MouseScreen), out cell) : -1;
            if (m_Ui.Source == InventoryUI.DragSource.Shelf && m_Ui.OverShelf != m_Ui.DragShelf) m_Ui.OverShelf = -1;
            return m_Ui.OverShelf >= 0 ? InventoryUI.Target.Shelf : InventoryUI.Target.None;
        }

        internal void BeginShelfDrag(int number, Vector2Int cell, bool press)
        {
            var stash = GameManager.Instance != null ? GameManager.Instance.UpgradeBench.Shelf(number) : null;
            int idx = stash != null ? stash.IndexAt(cell) : -1;
            if (idx < 0) return;
            var e = stash.Items[idx];
            m_Ui.TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
            if (!press) return;
            m_Ui.Source = InventoryUI.DragSource.Shelf;
            m_Ui.DragShelved = e;
            m_Ui.DragShelf = number;
            m_Ui.StartShape(e, cell);
            if (m_Ui.ShelfFor[number] != null) m_Ui.BedView.GridToScreen(m_Ui.ShelfFor[number].Grid, new Vector2Int(e.X, e.Y)); // (drawn as it is seen lying there)
        }

        /// <summary>The dragged thing is still where it was picked up from (the shelf in reach, the thing on it).</summary>
        internal bool ShelvedStillThere(PlayerController me)
        {
            var gm = GameManager.Instance;
            var stash = gm != null ? gm.UpgradeBench.Shelf(m_Ui.DragShelf) : null;
            return stash != null && gm.UpgradeBench.AtShelf(me.transform.position, m_Ui.DragShelf) && stash.IndexOf(m_Ui.DragShelved) >= 0;
        }

        /// <summary>The dragged thing let go over a cell of the shelf under the cursor.</summary>
        internal void DropOnShelf(PlayerInventory inv, byte x, byte y, byte rot)
        {
            var stash = GameManager.Instance != null ? GameManager.Instance.UpgradeBench.Shelf(m_Ui.OverShelf) : null;
            if (stash == null) return;
            bool placed = true;
            if (m_Ui.Source == InventoryUI.DragSource.Inventory && stash.CanPlace(m_Ui.DragShape, rot, x, y)) inv.Bench.RequestShelf(m_Ui.OverShelf, m_Ui.DragIndex, x, y, rot);
            else if (m_Ui.Source == InventoryUI.DragSource.Shelf && m_Ui.DragShelf == m_Ui.OverShelf && stash.CanPlace(m_Ui.DragShape, rot, x, y, stash.IndexOf(m_Ui.DragShelved)))
                inv.Bench.RequestShelfMove(m_Ui.DragShelf, m_Ui.DragShelved, x, y, rot);
            else placed = false;
            var shelf = ShelfOf(m_Ui.OverShelf);
            if (placed && shelf != null) Sfx.At(Sfx.Bank?.Drop, shelf.Point, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from the shelf into a cell of the backpack (or the hand: <see cref="Backpack.HandX"/>).</summary>
        internal void UnshelfTo(PlayerInventory inv, byte x, byte y, byte rot)
        {
            inv.Bench.RequestUnshelf(m_Ui.DragShelf, m_Ui.DragShelved, x, y, rot);
            Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from the shelf let go off its grid (or clicked): into the first free spot of the backpack.</summary>
        internal void ShelfToBackpack(PlayerInventory inv)
        {
            if (inv.Backpack.FindSpot(m_Ui.DragShape, out var x, out var y, out var r)) UnshelfTo(inv, x, y, r);
            else m_Ui.FullUntil = Time.time + 1.5f;
        }

        internal void HighlightShelf(Vector2Int target, int rot)
        {
            var gm = GameManager.Instance;
            var stash = gm != null ? gm.UpgradeBench.Shelf(m_Ui.OverShelf) : null;
            var pool = m_Ui.OverShelf >= 0 ? m_ShelfHighlights[m_Ui.OverShelf] : null;
            var board = m_Ui.OverShelf >= 0 ? m_Ui.ShelfFor[m_Ui.OverShelf] : null;
            if (stash == null || pool == null || board == null) return;
            bool own = m_Ui.Source == InventoryUI.DragSource.Shelf && m_Ui.DragShelf == m_Ui.OverShelf;
            bool ok = (m_Ui.Source == InventoryUI.DragSource.Inventory || own) && stash.CanPlace(m_Ui.DragShape, rot, target.x, target.y, own ? stash.IndexOf(m_Ui.DragShelved) : -1);
            foreach (var cc in ItemCatalog.RotatedCells(m_Ui.DragShape, rot))
            {
                int cx = target.x + cc.x, cy = target.y + cc.y;
                if (cx < 0 || cy < 0 || cx >= CarShelves.Columns || cy >= CarShelves.Rows) continue; // (off the board: no cell to light)
                var h = pool.Next();
                h.gameObject.layer = board.gameObject.layer;
                h.rectTransform.anchoredPosition = new Vector2(cx * InventoryUI.Cell + 1, -(cy * InventoryUI.Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.55f) : UiPalette.Stamp.A(0.5f);
            }
        }

        /// <summary>Each shelf's grid shown while the car's surfaces are (the fitted shelves in reach).</summary>
        internal void DrawShelf(PlayerController me)
        {
            var gm = GameManager.Instance;
            bool shown = SurfacesShown(me);
            for (int n = 0; n < CarShelves.Count; n++)
            {
                var shelf = ShelfOf(n);
                var board = shelf != null ? shelf.Surface : null;
                if (!ReferenceEquals(board, m_Ui.ShelfFor[n])) // (not Unity's ==: a destroyed car's board must drop its pool)
                {
                    m_Ui.ShelfFor[n] = board;
                    m_ShelfHighlights[n] = board != null ? new UiPool<Image>(m_Ui.HighlightPrefab, board.Highlights) : null;
                }
                if (board != null) board.Show(shown && gm.UpgradeBench.AtShelf(me.transform.position, n));
            }
        }

        internal void BeginShelfHighlights() { foreach (var pool in m_ShelfHighlights) pool?.Begin(); }

        internal void EndShelfHighlights() { foreach (var pool in m_ShelfHighlights) pool?.End(); }

        internal void HideShelf()
        {
            foreach (var board in m_Ui.ShelfFor) if (board != null) board.Show(false);
        }
    }
}
