using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>A row of the controls panel: what it does and the key (a button: click and press another key to rebind).</summary>
    public class ControlRowView : MonoBehaviour
    {
        [SerializeField] internal Text Title;
        [SerializeField] internal Button Key;
        [SerializeField] internal Text KeyLabel;
        [SerializeField] internal Image KeyBackground;
    }
}
