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
    /// The inventory and the car's bed: with the inventory open (or a drag) near the car the bed's grid shows on its floor
    /// (so it reads as a place to put things at first sight — play of P48c), and a thing of the backpack or the bed dragged there (<see cref="BedBoard"/>) and the thing goes onto exactly the cells under the cursor
    /// (<see cref="PlayerInventory.RequestCargo"/>, <see cref="PlayerInventory.RequestCargoMove"/>) — lit green where it
    /// fits, red where not (play of P48b, 2026-12-06).
    /// </summary>
    public partial class InventoryUI
    {
        UiPool<Image> m_BedHighlights;
        BedBoard m_BedFor;

        static BedBoard BedGrid => Car.Active != null ? Car.Active.Board : null;

        /// <summary>The bed's grid is a place to drop on: shown (<see cref="SurfacesShown"/>), a thing of the backpack or the bed dragged.</summary>
        bool BedOpen(PlayerController me) => BedGrid != null && m_Source is DragSource.Inventory or DragSource.Cargo && SurfacesShown(me);

        /// <summary>The cell of the bed's grid under the cursor (a cell of the bed, not Linus's place).</summary>
        Target BedTarget(PlayerController me, out Vector2Int cell)
        {
            cell = default;
            return BedOpen(me) && CellIn(BedGrid.Grid, me.Camera, MouseScreen, out cell) && Cargo.Open(cell.x, cell.y) ? Target.Bed : Target.None;
        }

        void DropOnBed(PlayerInventory inv, byte x, byte y, byte rot)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var cargo = gm.Cargo;
            bool placed = true;
            if (m_Source == DragSource.Inventory && cargo.CanPlace((byte)m_DragShape, rot, x, y)) inv.RequestCargo(m_DragIndex, x, y, rot);
            else if (m_Source == DragSource.Cargo && cargo.CanPlace((byte)m_DragShape, rot, x, y, cargo.IndexOf(m_DragCargo))) inv.RequestCargoMove(m_DragCargo, x, y, rot);
            else placed = false;
            if (placed && Car.Active != null && Car.Active.Bed != null) Sfx.At(Sfx.Bank?.Drop, Car.Active.Bed.position, 0.8f, Sfx.Group.Items);
        }

        /// <summary>The bed's grid shown while it is a place to drop on (its cells brighter than the floor).</summary>
        void DrawBed(PlayerController me)
        {
            var board = BedGrid;
            if (!ReferenceEquals(board, m_BedFor)) // (not Unity's ==: a destroyed car's board must drop its pool)
            {
                m_BedFor = board;
                m_BedHighlights = board != null ? new UiPool<Image>(HighlightPrefab, board.Highlights) : null;
            }
            if (board != null) board.Show(SurfacesShown(me)); // with the inventory open, not only in a drag: it reads as a place to put things
        }

        void HighlightBed(Vector2Int target)
        {
            var board = BedGrid;
            var gm = GameManager.Instance;
            if (m_BedHighlights == null || board == null || gm == null) return;
            int ignore = m_Source == DragSource.Cargo ? gm.Cargo.IndexOf(m_DragCargo) : -1;
            bool ok = gm.Cargo.CanPlace((byte)m_DragShape, (byte)m_DragRot, target.x, target.y, ignore);
            foreach (var cc in ItemCatalog.RotatedCells(m_DragShape, m_DragRot))
            {
                int cx = target.x + cc.x, cy = target.y + cc.y;
                if (!Cargo.Open(cx, cy)) continue; // (off the bed or on Linus: no cell to light)
                var h = m_BedHighlights.Next();
                h.gameObject.layer = board.gameObject.layer;
                h.rectTransform.anchoredPosition = new Vector2(cx * Cell + 1, -(cy * Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.55f) : UiPalette.Stamp.A(0.5f);
            }
        }

        void HideBed()
        {
            var board = BedGrid;
            if (board != null) board.Show(false);
        }
    }
}
