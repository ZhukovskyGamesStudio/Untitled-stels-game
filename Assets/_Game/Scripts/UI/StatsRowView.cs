using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>A row of the drive's panel of titles: who, their title for the house, what they did, a few numbers.</summary>
    public class StatsRowView : MonoBehaviour
    {
        [SerializeField] internal Text Name;
        [SerializeField] internal Text Title;
        [SerializeField] internal Text Did;
        [SerializeField] internal Text Numbers;
        [Tooltip("A strip in the player's team colour.")]
        [SerializeField] internal Image Bar;
    }
}
