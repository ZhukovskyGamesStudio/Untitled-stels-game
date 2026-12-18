using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>A teammate's line on the HUD's roster plate (UI/Elements/TeamRow): the name in their colour, then a state word or their traumas.</summary>
    public class TeamRowView : MonoBehaviour
    {
        [SerializeField] internal Text Name;
        [Tooltip("Down / in the hatch; empty while they are up (the trauma marks say how they are).")]
        [SerializeField] internal Text State;
        [Tooltip("Hurt legs, hurt lungs: the status row's icons, shown while the teammate has them.")]
        [SerializeField] internal Image Legs, Lungs;
    }
}
