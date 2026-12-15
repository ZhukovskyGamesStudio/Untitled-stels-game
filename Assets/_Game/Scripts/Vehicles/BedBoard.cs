using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Vehicles
{
    /// <summary>
    /// A grid drawn on a surface of the car (a world-space canvas: the bed's floor on <see cref="Car.Bed"/>, a shelf's board —
    /// <see cref="CarShelf.Surface"/>): hidden until a player at the car opens the inventory or drags a thing, then its cells
    /// (the bed's without its closed corner, <see cref="Cargo.Open"/>) show where things go, and the cells under a dragged thing
    /// light up green or red (UI.InventoryUI; play of P48b–P48c, 2026-12-06). Cells are <see cref="UI.InventoryUI.Cell"/> units, as every grid.
    /// </summary>
    public class BedBoard : MonoBehaviour
    {
        [SerializeField] internal Canvas Canvas;
        [Tooltip("The grid: its corner (pivot top-left) at the bed's row 0, column 0; rows run down, toward the tailgate.")]
        public RectTransform Grid;
        [Tooltip("Where the cells under a dragged thing are lit.")]
        public RectTransform Highlights;

        public bool Visible => Canvas != null && Canvas.enabled;

        public void Show(bool on)
        {
            if (Canvas != null && Canvas.enabled != on) Canvas.enabled = on;
        }
    }
}
