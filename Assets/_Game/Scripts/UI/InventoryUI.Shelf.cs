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
    /// The inventory and the shelves of the car's bed: surfaces like the bed (play of P48c, 2026-12-06 — they were grids
    /// opened with E). With the inventory open at the car each fitted shelf in reach shows its grid on its board
    /// (<see cref="CarShelf.Surface"/>); a thing of the backpack goes onto the cells under the cursor, a thing lying there
    /// is dragged off it (or onto other cells of the same shelf), a click takes it into the backpack.
    /// </summary>
    public partial class InventoryUI
    {
        readonly UiPool<Image>[] m_ShelfHighlights = new UiPool<Image>[CarShelves.Count];
        readonly BedBoard[] m_ShelfFor = new BedBoard[CarShelves.Count];
        InventoryEntry m_DragShelved;
        int m_DragShelf = -1;
        /// <summary>The shelf whose cell <see cref="MouseTarget"/> found under the cursor (−1 none).</summary>
        int m_OverShelf = -1;
        /// <summary>The shelf and its thing under the crosshair (the camera free: a press grabs it, as a thing in the bed).</summary>
        int m_HoverShelf = -1;
        InventoryEntry m_HoverShelved;
        Vector2Int m_HoverShelfCell;

        static CarShelf ShelfOf(int number) => Car.Active != null ? Car.Active.Shelf(number) : null;

        /// <summary>The car's surfaces (the bed, the shelves) show their grids: the inventory open or a drag, at the car.</summary>
        bool SurfacesShown(PlayerController me)
        {
            var gm = GameManager.Instance;
            return Car.Active != null && gm != null && me != null && (me.CursorMode || m_Source != DragSource.None) &&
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
            cell = new Vector2Int(Mathf.FloorToInt(local.x / Cell), Mathf.FloorToInt(-local.y / Cell));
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
                if (shelf == null || shelf.Surface == null || shelf.Surface.Grid == null || !gm.AtShelf(me.transform.position, n)) continue;
                if (!CellOnRay(shelf.Surface.Grid, ray, out var c, out float d) || d >= bestDistance) continue;
                best = n;
                bestDistance = d;
                cell = c;
            }
            return best;
        }

        /// <summary>The thing lying on a shelf where the ray points (its shelf, −1 none).</summary>
        static int ShelvedUnder(PlayerController me, Ray ray, out InventoryEntry thing, out Vector2Int cell)
        {
            thing = default;
            int n = ShelfUnder(me, ray, out cell);
            var stash = n >= 0 ? GameManager.Instance.Shelf(n) : null;
            int idx = stash != null ? stash.IndexAt(cell) : -1;
            if (idx < 0) return -1;
            thing = stash.Items[idx];
            return n;
        }

        /// <summary>A cell of a shelf's grid under the cursor (while the car's surfaces are shown).</summary>
        Target ShelfTarget(PlayerController me, out Vector2Int cell)
        {
            cell = default;
            // a shelf takes what the backpack holds and its own things (nothing else: the bed's, the world's, another
            // shelf's are let go there as off a grid — into the backpack); with nothing dragged, its things are picked up
            bool takes = m_Source is DragSource.None or DragSource.Inventory or DragSource.Shelf;
            m_OverShelf = takes && SurfacesShown(me) ? ShelfUnder(me, me.Camera.ScreenPointToRay(MouseScreen), out cell) : -1;
            if (m_Source == DragSource.Shelf && m_OverShelf != m_DragShelf) m_OverShelf = -1;
            return m_OverShelf >= 0 ? Target.Shelf : Target.None;
        }

        void BeginShelfDrag(int number, Vector2Int cell, bool press)
        {
            var stash = GameManager.Instance != null ? GameManager.Instance.Shelf(number) : null;
            int idx = stash != null ? stash.IndexAt(cell) : -1;
            if (idx < 0) return;
            var e = stash.Items[idx];
            m_Tooltip = ItemCatalog.Describe(e.Shape, e.Color);
            if (!press) return;
            m_Source = DragSource.Shelf;
            m_DragShelved = e;
            m_DragShelf = number;
            StartShape(e, cell);
            if (m_ShelfFor[number] != null) GridToScreen(m_ShelfFor[number].Grid, new Vector2Int(e.X, e.Y)); // (drawn as it is seen lying there)
        }

        /// <summary>The dragged thing is still where it was picked up from (the shelf in reach, the thing on it).</summary>
        bool ShelvedStillThere(PlayerController me)
        {
            var gm = GameManager.Instance;
            var stash = gm != null ? gm.Shelf(m_DragShelf) : null;
            return stash != null && gm.AtShelf(me.transform.position, m_DragShelf) && stash.IndexOf(m_DragShelved) >= 0;
        }

        /// <summary>The dragged thing let go over a cell of the shelf under the cursor.</summary>
        void DropOnShelf(PlayerInventory inv, byte x, byte y, byte rot)
        {
            var stash = GameManager.Instance != null ? GameManager.Instance.Shelf(m_OverShelf) : null;
            if (stash == null) return;
            bool placed = true;
            if (m_Source == DragSource.Inventory && stash.CanPlace(m_DragShape, rot, x, y)) inv.Bench.RequestShelf(m_OverShelf, m_DragIndex, x, y, rot);
            else if (m_Source == DragSource.Shelf && m_DragShelf == m_OverShelf && stash.CanPlace(m_DragShape, rot, x, y, stash.IndexOf(m_DragShelved)))
                inv.Bench.RequestShelfMove(m_DragShelf, m_DragShelved, x, y, rot);
            else placed = false;
            var shelf = ShelfOf(m_OverShelf);
            if (placed && shelf != null) Sfx.At(Sfx.Bank?.Drop, shelf.Point, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from the shelf into a cell of the backpack (or the hand: <see cref="Backpack.HandX"/>).</summary>
        void UnshelfTo(PlayerInventory inv, byte x, byte y, byte rot)
        {
            inv.Bench.RequestUnshelf(m_DragShelf, m_DragShelved, x, y, rot);
            Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from the shelf let go off its grid (or clicked): into the first free spot of the backpack.</summary>
        void ShelfToBackpack(PlayerInventory inv)
        {
            if (inv.Backpack.FindSpot(m_DragShape, out var x, out var y, out var r)) UnshelfTo(inv, x, y, r);
            else m_FullUntil = Time.time + 1.5f;
        }

        void HighlightShelf(Vector2Int target, int rot)
        {
            var gm = GameManager.Instance;
            var stash = gm != null ? gm.Shelf(m_OverShelf) : null;
            var pool = m_OverShelf >= 0 ? m_ShelfHighlights[m_OverShelf] : null;
            var board = m_OverShelf >= 0 ? m_ShelfFor[m_OverShelf] : null;
            if (stash == null || pool == null || board == null) return;
            bool own = m_Source == DragSource.Shelf && m_DragShelf == m_OverShelf;
            bool ok = (m_Source == DragSource.Inventory || own) && stash.CanPlace(m_DragShape, rot, target.x, target.y, own ? stash.IndexOf(m_DragShelved) : -1);
            foreach (var cc in ItemCatalog.RotatedCells(m_DragShape, rot))
            {
                int cx = target.x + cc.x, cy = target.y + cc.y;
                if (cx < 0 || cy < 0 || cx >= CarShelves.Columns || cy >= CarShelves.Rows) continue; // (off the board: no cell to light)
                var h = pool.Next();
                h.gameObject.layer = board.gameObject.layer;
                h.rectTransform.anchoredPosition = new Vector2(cx * Cell + 1, -(cy * Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.55f) : UiPalette.Stamp.A(0.5f);
            }
        }

        /// <summary>Each shelf's grid shown while the car's surfaces are (the fitted shelves in reach).</summary>
        void DrawShelf(PlayerController me)
        {
            var gm = GameManager.Instance;
            bool shown = SurfacesShown(me);
            for (int n = 0; n < CarShelves.Count; n++)
            {
                var shelf = ShelfOf(n);
                var board = shelf != null ? shelf.Surface : null;
                if (!ReferenceEquals(board, m_ShelfFor[n])) // (not Unity's ==: a destroyed car's board must drop its pool)
                {
                    m_ShelfFor[n] = board;
                    m_ShelfHighlights[n] = board != null ? new UiPool<Image>(HighlightPrefab, board.Highlights) : null;
                }
                if (board != null) board.Show(shown && gm.AtShelf(me.transform.position, n));
            }
        }

        void BeginShelfHighlights() { foreach (var pool in m_ShelfHighlights) pool?.Begin(); }
        void EndShelfHighlights() { foreach (var pool in m_ShelfHighlights) pool?.End(); }

        void HideShelf()
        {
            foreach (var board in m_ShelfFor) if (board != null) board.Show(false);
        }
    }
}
