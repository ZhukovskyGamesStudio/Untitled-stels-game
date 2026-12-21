using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A backing (a paper slip, a shade) drawn under an element that presenters show and hide on its own: it is a sibling
    /// placed before the element (a child would cover it) and comes and goes with it. With <see cref="Fit"/> it also wraps
    /// the text of this object: as wide as the words (plus <see cref="Pad"/>), wherever the text is moved.
    /// </summary>
    [ExecuteAlways]
    public class UiBacking : MonoBehaviour
    {
        [SerializeField] internal RectTransform Backing;
        [Tooltip("Wrap the Text on this object (its preferred width, the rect's height), following it when it moves.")]
        [SerializeField] internal bool Fit;
        [Tooltip("The margin round the words when fitting, in canvas units.")]
        [SerializeField] internal Vector2 Pad = new(8f, 3f);
        [Tooltip("When fitting: never narrower than this.")]
        [SerializeField] internal float MinWidth;

        Text m_Text;

        /// <summary>What the fit was made from: the same again, nothing to measure (preferredWidth lays the words out anew at each call).</summary>
        struct FitKey
        {
            public string Text;
            public Font Font;
            public int Size;
            public FontStyle Style;
            public float Spacing, PixelsPerUnit, MinWidth;
            public bool Rich, BestFit;
            public TextAnchor Alignment;
            public Rect Rect;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector2 Pad;

            // (exact: Vector3 and Quaternion == round)
            public bool Same(in FitKey o) => string.Equals(Text, o.Text) && ReferenceEquals(Font, o.Font) && Size == o.Size && Style == o.Style
                && Spacing.Equals(o.Spacing) && PixelsPerUnit.Equals(o.PixelsPerUnit) && MinWidth.Equals(o.MinWidth) && Rich == o.Rich
                && BestFit == o.BestFit && Alignment == o.Alignment && Rect.Equals(o.Rect) && Position.Equals(o.Position)
                && Rotation.Equals(o.Rotation) && Pad.Equals(o.Pad);
        }

        FitKey m_Fitted;
        bool m_HasFit;

        void OnEnable()
        {
            m_HasFit = false; // (the backing was just shown again: fit anew)
            if (Backing != null && !Backing.gameObject.activeSelf) Backing.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            m_HasFit = false;
            if (Backing != null && Backing.gameObject.activeSelf) Backing.gameObject.SetActive(false);
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("UiBacking.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            Refit();
        }

        /// <summary>Wrap the words now (LateUpdate does it every frame; editor tools that render the prefab call it).</summary>
        public void Refit()
        {
            if (!Fit || Backing == null) return;
            if (m_Text == null && !TryGetComponent(out m_Text)) return;
            var rt = m_Text.rectTransform;
            var rect = rt.rect;
            var key = new FitKey
            {
                Text = m_Text.text, Font = m_Text.font, Size = m_Text.fontSize, Style = m_Text.fontStyle, Spacing = m_Text.lineSpacing,
                PixelsPerUnit = m_Text.pixelsPerUnit, MinWidth = MinWidth, Rich = m_Text.supportRichText, BestFit = m_Text.resizeTextForBestFit,
                Alignment = m_Text.alignment, Rect = rect, Position = rt.localPosition, Rotation = rt.localRotation, Pad = Pad,
            };
            if (m_HasFit && key.Same(m_Fitted)) return;
            m_Fitted = key;
            m_HasFit = true;
            bool empty = string.IsNullOrEmpty(m_Text.text);
            if (Backing.gameObject.activeSelf == empty) Backing.gameObject.SetActive(!empty);
            if (empty) return;
            float words = Mathf.Min(m_Text.preferredWidth, rect.width);
            float x = UiMath.AlignedLeft(rect.xMin, rect.width, words, m_Text.alignment);
            var centre = (Vector2)rt.localPosition + new Vector2(x + words / 2f, rect.center.y);
            var size = new Vector2(Mathf.Max(MinWidth, words + 2f * Pad.x), rect.height + 2f * Pad.y);
            // (the backing's parent is the text's: a sibling, in the same space)
            Backing.anchorMin = Backing.anchorMax = new Vector2(0.5f, 0.5f);
            Backing.pivot = new Vector2(0.5f, 0.5f);
            if ((Vector2)Backing.localPosition != centre) Backing.localPosition = new Vector3(centre.x, centre.y, 0f);
            if (Backing.sizeDelta != size) Backing.sizeDelta = size;
            if (Backing.localRotation != rt.localRotation) Backing.localRotation = rt.localRotation;
        }
    }
}
