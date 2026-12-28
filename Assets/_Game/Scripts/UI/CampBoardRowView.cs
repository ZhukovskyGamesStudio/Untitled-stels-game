using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// One building's line on the camp's progress board (prefab Level/Sewer/Bunker/BunkerBoard, built by the asset builder): its
    /// name and level («?» until built), what it has opened, the next goal with the count and «?» for its reward, and the
    /// «new» sticker of a level the board has not shown yet.
    /// </summary>
    public class CampBoardRowView : MonoBehaviour
    {
        [SerializeField] internal Text Name;
        [Tooltip("The level: «lvl 2/4».")]
        [SerializeField] internal Text Level;
        [Tooltip("What the building has opened so far.")]
        [SerializeField] internal Text Open;
        [Tooltip("The next goal: «Get through 3 houses».")]
        [SerializeField] internal Text Goal;
        [Tooltip("The count towards it: «1/3».")]
        [SerializeField] internal Text Count;
        [Tooltip("The next level's reward: always «?».")]
        [SerializeField] internal Text Reward;
        [Tooltip("The «new» sticker.")]
        [SerializeField] internal GameObject New;
    }
}
