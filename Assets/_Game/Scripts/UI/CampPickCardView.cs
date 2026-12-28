using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// One thing on a camp stand's sheet (prefab UI/HUD, built by the asset builder): a class, a start item or a radio — its picture
    /// and name, ticked when it is this player's pick; a closed one shows only a question mark. The whole card is the button.
    /// </summary>
    public class CampPickCardView : MonoBehaviour
    {
        [SerializeField] internal Button Button;
        [SerializeField] internal Image Icon;
        [Tooltip("The big «?» of a thing the building has not opened yet.")]
        [SerializeField] internal Text Unknown;
        [SerializeField] internal Text Name;
        [Tooltip("The tick on this player's pick.")]
        [SerializeField] internal Image Picked;
        [Tooltip("The card's plate: warmed amber on this player's pick, plain steel on the others, darker while closed.")]
        [SerializeField] internal Image Plate;
        [Tooltip("The badge «picked» across this player's pick.")]
        [SerializeField] internal GameObject PickedStamp;
    }
}
