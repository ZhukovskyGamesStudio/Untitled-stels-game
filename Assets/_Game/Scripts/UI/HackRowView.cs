using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>A row of the hacking terminal's list (GameHUD): the robot's kind icon, its name, its state, the hold's progress.</summary>
    public class HackRowView : MonoBehaviour
    {
        [SerializeField] internal Image Back;
        [SerializeField] internal Image Icon;
        [SerializeField] internal Image Fill;
        [SerializeField] internal Text Name;
        [SerializeField] internal Text State;
    }
}
