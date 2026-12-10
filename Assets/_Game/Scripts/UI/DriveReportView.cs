using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The last house's report on the drive (prefab UI/DriveReport): a sheet on a world-space canvas before the car's
    /// windscreen from outside, its lower edge a few centimetres off the glass, leaning back half as far as the glass (the
    /// glass's full slant read as lying flat; upright looked like a board in the road) — still the game's paper interface, but in
    /// the world and the same one for the whole team (<see cref="GameHUD"/> puts it there and fills it). A row per player:
    /// who, their title, what they did, a few numbers.
    /// </summary>
    public class DriveReportView : MonoBehaviour
    {
        [SerializeField] internal GameObject Panel;
        [SerializeField] internal Text Header;
        [SerializeField] internal StatsRowView[] Rows = new StatsRowView[0];
        [Tooltip("The windscreen's middle in the car body's space, metres (Tools/Blender/car.py, glass(): Unity z = −Blender y)")]
        [SerializeField] internal Vector3 Windscreen = new(0f, 1.515f, 0.52f);
        [Tooltip("How far the windscreen leans back from upright, degrees (car.py: atan(0.44 / 0.55) from the horizontal)")]
        [SerializeField] internal float Lean = 38.66f;
        [Tooltip("How far the sheet leans back from upright, degrees: half the glass's lean (the glass's own read as lying flat)")]
        [SerializeField] internal float Tilt = 19.33f;
        [Tooltip("How far out from the glass the sheet's lower edge is, metres (the sheet leans less: its top stands further off)")]
        [SerializeField] internal float Gap = 0.05f;
        [Tooltip("The sheet's height, metres (the windscreen is 0.74 m tall along its slope)")]
        [SerializeField] internal float Height = 0.68f;

        /// <summary>Half the glass's thickness (car.py: 0.014 m): the gap is counted from its outer face.</summary>
        const float GlassHalf = 0.007f;

        /// <summary>
        /// Where the sheet's middle is in the car body's space (pure), its face to the cab: its lower edge
        /// <paramref name="gap"/> out from the windscreen's outer face (along the glass's normal, forward and up) where the
        /// glass's lower part is, the sheet leaning back by <paramref name="tilt"/> — less than the glass's
        /// <paramref name="lean"/>, so it stands up from that edge, away from the glass, never into the cab.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) Pose(Vector3 windscreen, float lean, float tilt, float gap, float height)
        {
            var glass = Quaternion.Euler(-lean, 0f, 0f);  // the glass's normal (forward) and its slope up (up)
            var turn = Quaternion.Euler(-tilt, 0f, 0f);   // the canvas's forward — the reader's look — tipped up by the tilt
            var edge = windscreen - glass * Vector3.up * (height / 2f) + glass * Vector3.forward * (GlassHalf + gap);
            return (edge + turn * Vector3.up * (height / 2f), turn);
        }
    }
}
