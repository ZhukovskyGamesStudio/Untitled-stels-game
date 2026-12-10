using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The dull grey filler of a piece of furniture (built into the prefab by the asset builder, AssetBuilder.Filler): rows
    /// of grey books on a bookcase's boards, grey magazines in a rack, grey shoes on a shoe rack's tiers, and in the
    /// compartments of what opens — behind a cupboard's door, in a drawer — grey boxes, binders, jars, folded cloth. It is
    /// scenery: one flat grey material, no colliders, nothing to use or take, never loot; it merges with the furniture
    /// (a drawer's rides with the drawer). Each set holds its looks as children, hidden; <see cref="Fill"/> shows one —
    /// from the house's seed and the piece's index (<see cref="FillerRules"/>), so every peer sees the same:
    /// a board's rows always, a compartment's filler with the house's chance, a spot's grey stand-in only where the real
    /// thing does not lie (<see cref="Items.PropDressing.Dressed"/>). The filler of a compartment keeps to its sides and
    /// says where (<see cref="ZonesOf"/>): loot is hidden only where it would not meet it (<see cref="Items.Storage.Fits"/>).
    /// </summary>
    public class PropFiller : MonoBehaviour
    {
        /// <summary>One place of filler and its looks.</summary>
        [System.Serializable]
        public class Set
        {
            [Tooltip("The looks: each child one way the place is filled (one shows, or none).")]
            public Transform Root;
            [Tooltip("The compartment it fills (Items.Storage part index), −1: not a compartment.")]
            public int Part = -1;
            [Tooltip("The spot (Items.PropSpots index) it stands in for while no real thing lies there, −1: not a stand-in.")]
            public int Spot = -1;
            [Tooltip("Where each look's filler stands, in the prefab's space with the parts closed (a compartment's).")]
            public Bounds[] Zones = new Bounds[0];
            [Tooltip("The look of each zone (index of the child of Root).")]
            [SerializeField] internal int[] ZoneLook = new int[0];
            /// <summary>The look shown in this house (−1: none).</summary>
            [System.NonSerialized] public int Shown = -1;
        }

        [SerializeField] internal Set[] Sets = new Set[0];

        [Tooltip("The bookcase's frame: while a style shows a model of its own for it (other boards), the boards' filler hides.")]
        [SerializeField] internal MeshFilter Frame;

        bool m_Filled;

        void OnEnable() { VisualStyles.GeometryChanged.Listen(Refresh); Refresh(); }
        void OnDisable() => VisualStyles.GeometryChanged.Unlisten(Refresh);

        /// <summary>
        /// Shows this house's filler: <paramref name="seed"/> the house's, <paramref name="prop"/> the piece's index,
        /// <paramref name="chance"/> a compartment's chance to be filled, <paramref name="dressed"/> the spots where the real
        /// thing lies (their stand-ins stay hidden).
        /// </summary>
        public void Fill(int seed, int prop, float chance, ICollection<int> dressed)
        {
            for (int s = 0; s < Sets.Length; s++)
            {
                var set = Sets[s];
                if (set == null || set.Root == null) continue;
                bool on = set.Spot >= 0 ? dressed == null || !dressed.Contains(set.Spot)
                        : set.Part < 0 || FillerRules.Fills(seed, prop, set.Part, chance);
                int n = set.Root.childCount;
                int pick = FillerRules.Pick(seed, prop, s, n);
                for (int i = 0; i < n; i++) set.Root.GetChild(i).gameObject.SetActive(on && i == pick);
                set.Shown = on && n > 0 ? pick : -1;
            }
            m_Filled = true;
            Refresh();
        }

        /// <summary>
        /// The zones (world bounds, the parts closed) the filler shown in compartment <paramref name="part"/> stands in —
        /// none when it is empty in this house.
        /// </summary>
        public List<Bounds> ZonesOf(int part)
        {
            var list = new List<Bounds>();
            if (!m_Filled) return list;
            var m = transform.localToWorldMatrix;
            foreach (var set in Sets)
            {
                if (set == null || set.Part != part || set.Shown < 0) continue;
                for (int z = 0; z < set.Zones.Length && z < set.ZoneLook.Length; z++)
                {
                    if (set.ZoneLook[z] != set.Shown) continue;
                    var b = set.Zones[z];
                    var w = new Bounds(m.MultiplyPoint3x4(b.min), Vector3.zero);
                    for (int k = 1; k < 8; k++)
                        w.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
                    list.Add(w);
                }
            }
            return list;
        }

        /// <summary>A style with a model of its own for the frame (its own boards): the boards' filler and stand-ins hide; the compartments' stay.</summary>
        void Refresh()
        {
            if (Frame == null) return;
            bool own = VisualStyles.IsOwnStyleMesh(Frame.sharedMesh);
            foreach (var set in Sets)
                if (set != null && set.Root != null && set.Part < 0) set.Root.gameObject.SetActive(!own);
        }
    }
}
