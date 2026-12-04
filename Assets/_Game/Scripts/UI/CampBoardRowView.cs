using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// One building's line on the camp's progress board (prefab Level/Sewer/Camp/CampBoard, built by the asset builder): its
    /// name and level («?» until built), what it has opened, the next goal with the count and «?» for its reward, and the
    /// «new» sticker of a level the board has not shown yet.
    /// </summary>
    public class CampBoardRowView : MonoBehaviour
    {
        public Text Name;
        [Tooltip("The level: «lvl 2/4».")]
        public Text Level;
        [Tooltip("What the building has opened so far.")]
        public Text Open;
        [Tooltip("The next goal: «Get through 3 houses».")]
        public Text Goal;
        [Tooltip("The count towards it: «1/3».")]
        public Text Count;
        [Tooltip("The next level's reward: always «?».")]
        public Text Reward;
        [Tooltip("The «new» sticker.")]
        public GameObject New;
    }
}
