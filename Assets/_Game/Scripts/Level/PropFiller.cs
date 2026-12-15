using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The filler of a piece of furniture (built into the prefab by the asset builder, FillerBuilder): rows of books on a
    /// bookcase's boards and magazines in a rack, in muted covers of one palette (browns and blacks), so the real book or
    /// magazine stands out among them. It is scenery: no colliders, nothing to use or take, never loot; it merges with the
    /// furniture. Each set holds its looks as children, hidden; <see cref="Fill"/> shows one — from the house's seed and
    /// the piece's index (<see cref="FillerRules"/>), so every peer sees the same: a board's rows always, a spot's
    /// stand-in only where the real thing does not lie (<see cref="Items.PropDressing.Dressed"/>).
    /// </summary>
    public class PropFiller : MonoBehaviour
    {
        /// <summary>One place of filler and its looks.</summary>
        [System.Serializable]
        public class Set
        {
            [Tooltip("The looks: each child one way the place is filled (one shows, or none).")]
            public Transform Root;
            [Tooltip("The spot (Items.PropSpots index) it stands in for while no real thing lies there, −1: not a stand-in.")]
            public int Spot = -1;
        }

        /// <summary>
        /// The muted cover tones (materials) of the books and magazines: browns and blacks close to one another, so the one
        /// real book (its red cover) or magazine stands out among them (user, 2026-12-14: grey ones read as things to take).
        /// </summary>
        public static readonly string[] Tones = { "FillerBrown", "FillerDarkBrown", "FillerBlack", "FillerTan", "FillerUmber" };

        [SerializeField] internal Set[] Sets = new Set[0];

        [Tooltip("The bookcase's frame: while a style shows a model of its own for it (other boards), the boards' filler hides.")]
        [SerializeField] internal MeshFilter Frame;

        void OnEnable() { VisualStyles.GeometryChanged.Listen(Refresh); Refresh(); }
        void OnDisable() => VisualStyles.GeometryChanged.Unlisten(Refresh);

        /// <summary>
        /// Shows this house's filler: <paramref name="seed"/> the house's, <paramref name="prop"/> the piece's index,
        /// <paramref name="dressed"/> the spots where the real thing lies (their stand-ins stay hidden).
        /// </summary>
        public void Fill(int seed, int prop, ICollection<int> dressed)
        {
            for (int s = 0; s < Sets.Length; s++)
            {
                var set = Sets[s];
                if (set == null || set.Root == null) continue;
                bool on = set.Spot < 0 || dressed == null || !dressed.Contains(set.Spot);
                int n = set.Root.childCount;
                int pick = FillerRules.Pick(seed, prop, s, n);
                for (int i = 0; i < n; i++) set.Root.GetChild(i).gameObject.SetActive(on && i == pick);
            }
            Refresh();
        }

        /// <summary>A style with a model of its own for the frame (its own boards): the boards' filler and stand-ins hide.</summary>
        void Refresh()
        {
            if (Frame == null) return;
            bool own = VisualStyles.IsOwnStyleMesh(Frame.sharedMesh);
            foreach (var set in Sets)
                if (set != null && set.Root != null) set.Root.gameObject.SetActive(!own);
        }
    }
}
