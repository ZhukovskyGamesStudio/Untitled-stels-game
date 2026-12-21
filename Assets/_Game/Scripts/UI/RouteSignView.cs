using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A panel over a sewer tunnel (world-space canvas), read at a glance from the hall: the house kind's icon, the kind in
    /// big letters, on the right what the way costs in fuel with the fuel drop. Under the name, only while there is one,
    /// a short status in stamp red (the countdown, «everyone in the car», who stands there).
    /// </summary>
    public class RouteSignView : MonoBehaviour
    {
        [SerializeField] internal CanvasGroup Group;
        [SerializeField] internal Text Title;
        [Tooltip("The fuel the way costs (hidden with its drop while the way is free).")]
        [SerializeField] internal Text Fuel;
        [SerializeField] internal Image FuelIcon;
        [SerializeField] internal Text Votes;
        [SerializeField] internal Image Frame;
        [Tooltip("A dark sheet over the whole sign: as dark as the tunnel is where it hangs (world UI takes no light of its own)")]
        [SerializeField] internal Image Shade;
        [Tooltip("How dark the sign gets in full darkness (the shade's opacity)")]
        [SerializeField] internal float DarkShade = 0.82f;
        [Tooltip("What the house is (office, hospital, garage…).")]
        [SerializeField] internal Image KindIcon;
        [Tooltip("One per HouseKind, in its order.")]
        [SerializeField] internal Sprite[] KindIcons;
        [Tooltip("The name's vertical place alone on the panel and with a status under it (anchored Y).")]
        [SerializeField] internal float TitleAlone, TitleOverStatus;
        [Tooltip("The name's biggest size; a long name («Заброшенный комплекс») gets smaller to stay on one line.")]
        [SerializeField] internal int TitleSize = 30;

        /// <summary>The smallest the name gets.</summary>
        const int TitleMin = 14;

        readonly LabelCache m_FuelText = new();

        /// <summary>Shows the house's kind icon.</summary>
        public void ShowIcons(Stealth.Level.HouseKind kind)
        {
            int k = (int)kind;
            if (KindIcon == null) return;
            var s = KindIcons != null && k < KindIcons.Length ? KindIcons[k] : null;
            if (KindIcon.sprite != s) KindIcon.sprite = s;
            KindIcon.enabled = s != null;
        }

        /// <summary>Fills the panel: the kind's name, the fuel cost (≤ 0: free, no number), the status (empty: none — the name stands alone in the middle).</summary>
        public void Show(string title, int fuel, string status)
        {
            if (Title.text != title)
            {
                Title.text = title;
                // as big as it goes on one line in its box
                float room = Title.rectTransform.rect.width;
                int size = TitleSize;
                Title.fontSize = size;
                while (size > TitleMin && Title.preferredWidth > room) Title.fontSize = --size;
            }
            bool cost = fuel > 0;
            if (Fuel != null)
            {
                Fuel.enabled = cost;
                string n = cost ? m_FuelText.Number(fuel) : "";
                if (Fuel.text != n) Fuel.text = n;
            }
            if (FuelIcon != null) FuelIcon.enabled = cost;
            status ??= "";
            if (Votes.text != status) Votes.text = status;
            Votes.enabled = status.Length > 0;
            var p = Title.rectTransform.anchoredPosition;
            float y = status.Length > 0 ? TitleOverStatus : TitleAlone;
            if (!Mathf.Approximately(p.y, y)) Title.rectTransform.anchoredPosition = new Vector2(p.x, y);
        }

        float m_NextLight;

        /// <summary>
        /// The sign is as lit as the spot before it: the light there (<see cref="Enemies.Perception.Illumination"/> — the
        /// ambient light and the lamps in range with nothing in between, what the robots see a player by) darkens it. A
        /// world canvas is drawn unlit and shone at full brightness in the darkest tunnel. Twice a second.
        /// </summary>
        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("RouteSignView.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Shade == null || Time.time < m_NextLight) return;
            m_NextLight = Time.time + 0.5f;
            var s = Configs.Tuning.Perception.Illumination;
            float light = Enemies.Perception.Illumination(transform.position - transform.forward * 0.3f, s);
            float lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.DarkLevel, s.LitLevel, light));
            var c = Shade.color;
            c.a = (1f - lit) * DarkShade;
            Shade.color = c;
        }
    }
}
