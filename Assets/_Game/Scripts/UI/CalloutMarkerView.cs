using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>A ping or a marked robot on screen, seen through walls (clamped to the screen edge).</summary>
    public class CalloutMarkerView : MonoBehaviour
    {
        [SerializeField] internal RectTransform Rect;
        [SerializeField] internal Image Diamond;
        [SerializeField] internal Image Ring;
        [SerializeField] internal Text Label;
    }
}
