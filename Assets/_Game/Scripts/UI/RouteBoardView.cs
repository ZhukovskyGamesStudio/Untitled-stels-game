using System.Collections.Generic;
using Stealth.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The run's whole map on the car's screens during the drive (<see cref="RouteBoard"/>): every house by its kind's icon, the
    /// ways between them, where the team is going — and the car on that way, as far along it as the next house is loaded. Part of
    /// the drive's report (<see cref="DriveReportView"/>), which shows the results first. Only shows the elements made from its
    /// templates, a few new ones a frame: the drive goes on around it.
    /// </summary>
    public class RouteBoardView : MonoBehaviour
    {
        [Tooltip("The place the car drives to, by name.")]
        [SerializeField] internal Text Title;
        [Tooltip("Where the map is laid out; its ways and its places (over the ways) are put in the two under it.")]
        [SerializeField] internal RectTransform Area;
        [SerializeField] internal RectTransform Ways;
        [SerializeField] internal RectTransform Stops;
        [SerializeField] internal Image WayPrefab;
        [SerializeField] internal Image StopPrefab;
        [Tooltip("The part of the way behind the car, and the car: on a canvas of their own, the rest of the map is not drawn anew as they move.")]
        [SerializeField] internal RectTransform Driven;
        [SerializeField] internal RectTransform Car;
        [Tooltip("The houses' icons, indexed by HouseKind.")]
        [SerializeField] internal Sprite[] KindIcons;
        [SerializeField] internal Sprite CampIcon;

        // sizes on the longest run's map, map units; a shorter run's are larger (RouteBoard.Lay)
        /// <summary>A place's icon; the two ends of the car's way are drawn larger.</summary>
        const float StopSize = 27f, EndSize = 36f;
        /// <summary>How much of a way is left out at each end, round the icons.</summary>
        const float Gap = 11f, EndGap = 18f;
        /// <summary>How far from its way's ends the car's middle stops: half its length.</summary>
        const float CarInset = 21f;
        const float CarSize = 38f, WayWidth = 2.5f, DrivenWidth = 5f;
        /// <summary>Places and ways put on the map a frame.</summary>
        const int AFrame = 12;

        readonly List<BoardStop> m_Stops = new();
        readonly List<BoardWay> m_Ways = new();
        readonly List<Image> m_StopImages = new(), m_WayImages = new();
        (int run, int houses, int from, int depth, int lane) m_For = (0, 0, -1, -1, -1);
        float m_Scale = 1f;
        int m_Drawn;
        int m_Titled = -1; // the language the title is written in
        Vector2 m_From, m_To;

        /// <summary>The map of the drive into this house (its column and row), the car <paramref name="progress"/> of the way there. Called every frame of the drive: while it is not <paramref name="seen"/> yet its pieces are made ahead, a few a frame, and put on it as many a frame once it is.</summary>
        public void Show(RunMap map, int fromLane, int toDepth, int toLane, float progress, bool seen = true)
        {
            var what = (map.RunSeed, map.Houses, fromLane, toDepth, toLane);
            if (what != m_For)
            {
                m_For = what;
                m_Drawn = 0;
                m_Titled = -1;
                var size = Area.rect.size;
                m_Scale = RouteBoard.Lay(map, fromLane, toDepth, toLane, size.x, size.y, m_Stops, m_Ways);
                Hide(m_WayImages, 0);
                Hide(m_StopImages, 0);
                foreach (var w in m_Ways)
                {
                    if (!w.Driven) continue;
                    (m_From, m_To) = Ends(w);
                    Lay(Driven, m_From, m_From, DrivenWidth * m_Scale);
                }
                Car.sizeDelta = Vector2.one * (CarSize * CarScale);
            }
            if (m_Titled != Loc.Version)
            {
                m_Titled = Loc.Version;
                Ui.Set(Title, RouteNode.KindName(map.Node(toDepth, toLane).Kind), UiPalette.Amber);
            }
            if (!seen)
            {
                for (int i = 0; i < AFrame; i++)
                    if (m_WayImages.Count < m_Ways.Count) m_WayImages.Add(Instantiate(WayPrefab, Ways));
                    else if (m_StopImages.Count < m_Stops.Count) m_StopImages.Add(Instantiate(StopPrefab, Stops));
                    else break;
                return;
            }
            for (int i = 0; i < AFrame && m_Drawn < m_Ways.Count + m_Stops.Count; i++, m_Drawn++)
                if (m_Drawn < m_Ways.Count) DrawWay(m_Drawn);
                else DrawStop(m_Drawn - m_Ways.Count);
            var inset = (m_To - m_From).normalized * (CarInset * CarScale); // (it stands beside a place's icon, not on it)
            var at = Vector2.Lerp(m_From + inset, m_To - inset, progress);
            Lay(Driven, m_From, at, DrivenWidth * m_Scale);
            Car.anchoredPosition = at;
        }

        /// <summary>The car grows half as much as the places: the larger it is, the less way is left for it.</summary>
        float CarScale => (1f + m_Scale) * 0.5f;

        /// <summary>Everything of the map is on it.</summary>
        internal bool Whole => m_Drawn >= m_Ways.Count + m_Stops.Count;

        static Vector2 At(BoardStop s) => new(s.X, -s.Y); // (from the area's top left)

        (Vector2 from, Vector2 to) Ends(BoardWay w)
        {
            var (a, b) = (At(m_Stops[w.From]), At(m_Stops[w.To]));
            var along = (b - a).normalized;
            return (a + along * GapAt(m_Stops[w.From]), b - along * GapAt(m_Stops[w.To]));
        }

        float GapAt(BoardStop s) => m_Scale * (s.Look is StopLook.From or StopLook.To ? EndGap : Gap);

        void DrawWay(int i)
        {
            var w = m_Ways[i];
            var line = Take(m_WayImages, WayPrefab, Ways, i);
            var (a, b) = Ends(w);
            Lay(line.rectTransform, a, b, WayWidth * m_Scale);
            line.color = w.Driven ? UiPalette.EtchSoft : w.Open ? UiPalette.EtchFaint : UiPalette.EtchFaint.A(0.3f);
        }

        void DrawStop(int i)
        {
            var s = m_Stops[i];
            var icon = Take(m_StopImages, StopPrefab, Stops, i);
            icon.sprite = s.Camp ? CampIcon : KindIcons[(int)s.Kind];
            var rt = icon.rectTransform;
            rt.anchoredPosition = At(s);
            rt.sizeDelta = Vector2.one * (m_Scale * (s.Look is StopLook.From or StopLook.To ? EndSize : StopSize));
            icon.color = s.Look switch
            {
                StopLook.To => UiPalette.Amber,
                StopLook.From => UiPalette.Etch,
                StopLook.Open => UiPalette.EtchSoft,
                _ => UiPalette.EtchFaint.A(0.4f),
            };
        }

        static void Lay(RectTransform line, Vector2 a, Vector2 b, float width)
        {
            var d = b - a;
            line.anchoredPosition = (a + b) * 0.5f;
            line.sizeDelta = new Vector2(d.magnitude, width);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        static Image Take(List<Image> pool, Image prefab, RectTransform under, int i)
        {
            if (pool.Count <= i) pool.Add(Instantiate(prefab, under));
            var image = pool[i];
            image.gameObject.SetActive(true);
            return image;
        }

        static void Hide(List<Image> pool, int from)
        {
            for (int i = from; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }
    }
}
