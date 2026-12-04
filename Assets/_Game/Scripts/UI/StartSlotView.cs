using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// One player's card on the camp's start screen, under their figure on its spot: their name; on the local player's own
    /// card the character they come as, with arrows; on a teammate's, that they are still choosing.
    /// </summary>
    public class StartSlotView : MonoBehaviour
    {
        public RectTransform Rect;
        public Text Name;
        [Tooltip("The local player's own card only: which of their saved characters they come as (HumanRoster), with arrows")]
        public Text LookName;
        public Button LookPrev, LookNext;
        [Tooltip("A teammate's card: «choosing…».")]
        public Text Status;
    }
}
