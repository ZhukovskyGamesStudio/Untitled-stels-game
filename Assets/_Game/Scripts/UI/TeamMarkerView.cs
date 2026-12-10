using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>Marker over a teammate (name, or a red cross through walls when downed).</summary>
    public class TeamMarkerView : MonoBehaviour
    {
        [SerializeField] internal RectTransform Rect;
        [SerializeField] internal GameObject Cross;
        [SerializeField] internal Image[] CrossBars;
        [SerializeField] internal Text Label;
    }
}
