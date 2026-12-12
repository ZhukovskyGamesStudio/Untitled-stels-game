using System.Collections.Generic;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// The team's cart in the sewer: every item in the team stash lies in its bed, laid out like the stash grid
    /// (one grid cell = one item cell, 0.22 m). Rebuilt when the stash changes; purely visual, on every peer.
    /// </summary>
    public class StashCart : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static TeamStash Stash => Run.Stash;


        [Tooltip("The inner corner of the bed: +X along the grid's columns, +Z along its rows, +Y up.")]
        public Transform Bed;
        [Tooltip("A plain model of an item (mesh and material are set from the visuals).")]
        public MeshRenderer ItemPrefab;
        public ItemVisuals Visuals;

        readonly List<GameObject> m_Shown = new();
        int m_Version = -1;

        void Update()
        {
            if (!InRun || Bed == null || ItemPrefab == null || Visuals == null) return;
            if (Stash.Version == m_Version) return;
            m_Version = Stash.Version;
            foreach (var go in m_Shown) Destroy(go);
            m_Shown.Clear();
            foreach (var e in Stash.Items)
            {
                var (position, rotation, scale) = CartGrid.Place(e);
                var item = Instantiate(ItemPrefab, Bed, false);
                item.transform.localPosition = position;
                item.transform.localRotation = rotation;
                item.transform.localScale = scale;
                item.GetComponent<MeshFilter>().sharedMesh = Visuals.Meshes[Mathf.Clamp(e.Shape, 0, Visuals.Meshes.Length - 1)];
                item.sharedMaterial = Visuals.ColorMaterials[Mathf.Clamp(e.Color, 0, Visuals.ColorMaterials.Length - 1)];
                VisualStyles.Dress(item.gameObject);
                m_Shown.Add(item.gameObject);
            }
        }
    }
}
