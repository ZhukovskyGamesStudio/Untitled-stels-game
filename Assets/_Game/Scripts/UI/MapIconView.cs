using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>An icon on the map: a teammate's arrow, a ping, a marked robot (with an optional label).</summary>
    public class MapIconView : MonoBehaviour
    {
        [SerializeField] internal RectTransform Rect;
        [SerializeField] internal Image Arrow;
        [SerializeField] internal Image Dot;
        [SerializeField] internal Image Diamond;
        [Tooltip("A robot or a device: the picture of its kind.")]
        [SerializeField] internal Image Glyph;
        [SerializeField] internal Text Label;
    }
}
