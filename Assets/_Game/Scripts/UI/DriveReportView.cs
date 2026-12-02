using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The last house's report on the drive (prefab UI/DriveReport): a sheet on a world-space canvas lying on the car's
    /// windscreen from outside, a few centimetres off the glass and leaning with it — still the game's paper interface, but in
    /// the world and the same one for the whole team (<see cref="GameHUD"/> puts it there and fills it). A row per player:
    /// who, their title, what they did, a few numbers.
    /// </summary>
    public class DriveReportView : MonoBehaviour
    {
        public GameObject Panel;
        public Text Header;
        public StatsRowView[] Rows = new StatsRowView[0];
        [Tooltip("The windscreen's middle in the car body's space, metres (Tools/Blender/car.py, glass(): Unity z = −Blender y)")]
        public Vector3 Windscreen = new(0f, 1.515f, 0.52f);
        [Tooltip("How far the windscreen leans back from upright, degrees (car.py: atan(0.44 / 0.55) from the horizontal)")]
        public float Lean = 38.66f;
        [Tooltip("How far out from the glass the sheet lies, metres")]
        public float Gap = 0.05f;
        [Tooltip("The sheet's height, metres (the windscreen is 0.74 m tall along its slope)")]
        public float Height = 0.68f;

        /// <summary>Half the glass's thickness (car.py: 0.014 m): the gap is counted from its outer face.</summary>
        const float GlassHalf = 0.007f;

        /// <summary>
        /// Where the sheet lies in the car body's space (pure): <paramref name="gap"/> out from the windscreen's outer face,
        /// along its normal (forward and up), its face to the cab and leaning back with the glass.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) Pose(Vector3 windscreen, float lean, float gap)
        {
            var turn = Quaternion.Euler(-lean, 0f, 0f); // the canvas's forward — the reader's look — tipped up with the glass
            return (windscreen + turn * Vector3.forward * (GlassHalf + gap), turn);
        }
    }
}
