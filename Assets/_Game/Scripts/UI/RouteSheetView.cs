using System.Collections.Generic;
using Stealth.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The route map drawn in pen on the held shelter map (a world-space canvas on the sheet, the player prefab's HeldMap):
    /// the house the team is in and the ways on from it a few drives ahead (<see cref="RouteSheet"/>), each drive with its
    /// fuel, a conspiracy theorist's house one or two ahead circled in red. Everyone sees it on the map in the holder's hands.
    /// Only shows the elements made from its prefabs; redraws when the team moves on or a price changes.
    /// </summary>
    public class RouteSheetView : MonoBehaviour
    {
        [Tooltip("Where the houses are laid out (0..1 of its rect both ways).")]
        [SerializeField] internal RectTransform Area;
        [SerializeField] internal Image HousePrefab;
        [SerializeField] internal Image LinePrefab;
        [SerializeField] internal Image RingPrefab;
        [SerializeField] internal Text CostPrefab;

        readonly List<SheetNode> m_Nodes = new();
        readonly List<SheetEdge> m_Edges = new();
        readonly List<Image> m_Houses = new(), m_Lines = new(), m_Rings = new();
        readonly List<Text> m_Costs = new();
        int m_Key = int.MinValue;

        // what it takes from the run (null with no game)
        static RunMap Map => Run.Route;
        static IRunView View => Run.View;

        void LateUpdate()
        {
            var gm = View;
            var map = Map;
            if (gm == null || map == null || Area == null) return;
            var level = gm.Level;
            int depth = level.Index, lane = level.Lane; // (in the camp: the start, column -1)
            int key = (depth * 31 + lane) * 31 + map.RunSeed + gm.CostInto(depth + 1, 0) * 7;
            if (key == m_Key) return;
            m_Key = key;
            RouteSheet.Lay(map, depth, lane, m_Nodes, m_Edges);
            Draw(gm);
        }

        void Draw(IRunView gm)
        {
            var size = Area.rect.size;
            Vector2 At(SheetNode n) => new((n.X - 0.5f) * size.x, (0.5f - n.Y) * size.y);
            int lines = 0, costs = 0, rings = 0;
            foreach (var e in m_Edges)
            {
                var a = At(m_Nodes[e.From]);
                var b = At(m_Nodes[e.To]);
                var line = Take(m_Lines, LinePrefab, lines++);
                var d = b - a;
                var rt = line.rectTransform;
                rt.anchoredPosition = (a + b) * 0.5f;
                rt.sizeDelta = new Vector2(d.magnitude - HouseGap, rt.sizeDelta.y);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                var to = m_Nodes[e.To];
                var cost = Take(m_Costs, CostPrefab, costs++);
                cost.rectTransform.anchoredPosition = Vector2.Lerp(a, b, 0.62f) + Vector2.up * CostLift;
                cost.text = gm.CostInto(to.Depth, to.Lane).ToString();
            }
            for (int i = 0; i < m_Nodes.Count; i++)
            {
                var n = m_Nodes[i];
                var house = Take(m_Houses, HousePrefab, i);
                house.rectTransform.anchoredPosition = At(n);
                house.color = n.Here ? UiPalette.Pen : UiPalette.Ink; // (here in blue pen; the red is the circle)
                house.rectTransform.localScale = Vector3.one * (n.Here ? 1.3f : 1f);
                if (!n.Circled) continue;
                var ring = Take(m_Rings, RingPrefab, rings++);
                ring.rectTransform.anchoredPosition = At(n);
            }
            Hide(m_Lines, lines);
            Hide(m_Costs, costs);
            Hide(m_Houses, m_Nodes.Count);
            Hide(m_Rings, rings);
        }

        /// <summary>How much of a drive's line is left out at its ends (round the houses), canvas units.</summary>
        const float HouseGap = 44f;

        /// <summary>How far above its line a drive's price is written, canvas units.</summary>
        const float CostLift = 14f;

        T Take<T>(List<T> pool, T prefab, int i) where T : Component
        {
            while (pool.Count <= i) pool.Add(Instantiate(prefab, Area));
            var c = pool[i];
            if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);
            return c;
        }

        static void Hide<T>(List<T> pool, int from) where T : Component
        {
            for (int i = from; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }
    }
}
