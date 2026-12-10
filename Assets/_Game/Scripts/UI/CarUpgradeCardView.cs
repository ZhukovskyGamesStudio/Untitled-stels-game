using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// One upgrade's index card on the car upgrade bench's screen (prefab UI/HUD, built by the asset builder): its picture,
    /// name and level boxes, what it gives and has given, the things of its next level (ticked when the backpack has
    /// them), the «upgrade» button — or a stamp when it is at its top, a note when it is not made yet.
    /// </summary>
    public class CarUpgradeCardView : MonoBehaviour
    {
        [SerializeField] internal Image Icon;
        [SerializeField] internal Text Name;
        [Tooltip("The level boxes (3; a unique upgrade uses the first) and the ticks in them.")]
        [SerializeField] internal Image[] Boxes;
        [SerializeField] internal Image[] Ticks;
        [SerializeField] internal Text What;
        [Tooltip("What it gives now, as short as it goes, top right of the card: a caption and a value (fuel saved 10%, shelves 1…).")]
        [SerializeField] internal Text StatusLabel;
        [SerializeField] internal Text Status;
        [Tooltip("The next level's recipe: a caption, the things' pictures, and a tick or a cross on each.")]
        [SerializeField] internal GameObject Recipe;
        [SerializeField] internal Image[] Things;
        [SerializeField] internal Image[] Marks;
        [SerializeField] internal Button Raise;
        [SerializeField] internal Text RaiseLabel;
        [Tooltip("Stamped over the card at its top level.")]
        [SerializeField] internal GameObject Done;
        [Tooltip("Shown on an upgrade not made yet (instead of the recipe and the button).")]
        [SerializeField] internal GameObject Planned;
    }
}
