using System.Collections.Generic;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// A shelf of the trunk upgrade in the car's bed (Tools/Blender/car_upgrades.py car_shelves; 1, 2, 4 by the trunk's level,
    /// shown by <see cref="CarUpgradeLook"/>): a surface like the bed — with the inventory open at the car its grid shows on
    /// its board (<see cref="Surface"/>), things are dragged onto its cells and off them (UI.InventoryUI; play of P48c,
    /// 2026-12-06: it was a grid opened with E). What the team keeps there (<see cref="GameManager.Shelves"/>) lies on its
    /// board in its own size, as on the grid (<see cref="CarShelves.Place"/>) — on every peer, rebuilt when the shelf changes.
    /// </summary>
    public class CarShelf : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static GameUpgradeBench UpgradeBench => Run.UpgradeBench;

        [Tooltip("Which shelf: 0 the low one on the right wall (trunk level 1), 1 the rack over it (2), 2 and 3 the same pair on the left wall (3).")]
        [SerializeField] internal int Number;
        [Tooltip("The grid's corner on the board's top: +X along the board, rows along −Z, +Y up (CarShelves.Place).")]
        public Transform Board;
        [Tooltip("The grid drawn on the board's top (shown with the inventory open at the car).")]
        public BedBoard Surface;
        [Tooltip("The board's pieces (each a MeshFilter with a MeshRenderer under Board, hidden until a thing lies there): one per cell of the grid at most.")]
        [SerializeField] internal MeshFilter[] Pieces;
        public ItemVisuals Visuals;

        /// <summary>How far from the board's middle a player reaches it (the server checks the same: <see cref="GameManager.AtShelf"/>).</summary>
        public const float Reach = 2.2f; // from beside the car over its wall, or standing in the bed
        /// <summary>The middle of the board's grid, a little over it.</summary>
        public Vector3 Point => Board != null ? Board.TransformPoint(new Vector3(CarShelves.GridSize.x / 2f, 0.08f, -CarShelves.GridSize.y / 2f)) : transform.position;

        readonly GameObject[] m_Models = new GameObject[CarShelves.Columns * CarShelves.Rows];
        int m_Version = -1;

        void Update()
        {
            var shelf = InRun ? UpgradeBench.Shelf(Number) : null;
            if (shelf == null || Board == null || Pieces == null || Visuals == null || shelf.Version == m_Version) return;
            m_Version = shelf.Version;
            Show(shelf.Items);
        }

        /// <summary>The things of the shelf on its board: each a plain piece, or its own model laid flat on the board.</summary>
        void Show(IReadOnlyList<InventoryEntry> items)
        {
            for (int i = 0; i < Pieces.Length && i < m_Models.Length; i++)
            {
                var filter = Pieces[i];
                if (filter == null) continue;
                var piece = filter.GetComponent<MeshRenderer>();
                bool on = i < items.Count;
                var model = on && Visuals.Models != null && items[i].Shape < Visuals.Models.Length ? Visuals.Models[items[i].Shape] : null;
                if (m_Models[i] != null && (model == null || m_Models[i].name != model.name)) { Destroy(m_Models[i]); m_Models[i] = null; }
                if (!on) { piece.enabled = false; continue; }
                var e = items[i];
                var (position, rotation, scale) = CarShelves.Place(e);
                filter.transform.SetLocalPositionAndRotation(position + Vector3.up * 0.003f, rotation);
                filter.transform.localScale = scale;
                filter.sharedMesh = Visuals.Meshes[Mathf.Clamp(e.Shape, 0, Visuals.Meshes.Length - 1)];
                piece.sharedMaterial = Visuals.ColorMaterials[Mathf.Clamp(e.Color, 0, Visuals.ColorMaterials.Length - 1)];
                if (model != null && m_Models[i] == null)
                {
                    m_Models[i] = Instantiate(model, filter.transform);
                    m_Models[i].name = model.name;
                    foreach (var c in m_Models[i].GetComponentsInChildren<Collider>(true)) c.enabled = false; // (only to look at)
                }
                if (m_Models[i] != null)
                {
                    // lying on its thinnest side, its length along the grid's (as on Linus's pack)
                    var rest = RaccoonPack.RestOf(e.Shape, model, filter.sharedMesh);
                    m_Models[i].transform.SetLocalPositionAndRotation(rest.Offset, rest.Turn);
                    CargoPiece.ShowSheet(m_Models[i], e.Shape, e.Color, Visuals); // (a blueprint's face)
                }
                piece.enabled = m_Models[i] == null;
                VisualStyles.Dress(filter.gameObject);
            }
        }
    }
}
