using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The last house's report on the drive (prefab UI/DriveReport): a steel plate on a world-space canvas before the car's
    /// windscreen from outside, its lower edge a few centimetres off the glass, leaning back half as far as the glass (the
    /// glass's full slant read as lying flat; upright looked like a board in the road) — the game's steel interface, but in
    /// the world and the same one for the whole team (<see cref="GameHUD"/> puts it there and fills it). A row per player:
    /// who, their title, what they did, a few numbers.
    /// </summary>
    public class DriveReportView : MonoBehaviour
    {
        [SerializeField] internal GameObject Panel;
        [SerializeField] internal Text Header;
        [SerializeField] internal StatsRowView[] Rows = new StatsRowView[0];
        [Tooltip("How far the sheet leans back, a share of the glass's own lean (the whole of it read as lying flat, none as a board in the road)")]
        [SerializeField] internal float TiltShare = 0.5f;
        [Tooltip("How far out from the glass the sheet's lower edge is, metres (the sheet leans less: its top stands further off)")]
        [SerializeField] internal float Gap = 0.05f;
        [Tooltip("The sheet's height, metres (about a windscreen's along its slope)")]
        [SerializeField] internal float Height = 0.68f;

        /// <summary>Before this car's own windscreen (<see cref="Car.Windscreen"/>), with its body: it sways on the road.</summary>
        public void PlaceBefore(Car car)
        {
            var body = car.Body != null ? car.Body : car.transform;
            var (at, turn) = Pose(body.InverseTransformPoint(car.Windscreen.position), Quaternion.Inverse(body.rotation) * car.Windscreen.rotation, TiltShare, Gap, Height);
            transform.SetPositionAndRotation(body.TransformPoint(at), body.rotation * turn);
            var sheet = (RectTransform)transform;
            if (sheet.rect.height > 0f) sheet.localScale = Vector3.one * (Height / sheet.rect.height);
        }

        /// <summary>
        /// Where the sheet's middle is in the car body's space (pure), its face to the cab: its lower edge
        /// <paramref name="gap"/> out from the windscreen's outer face (<paramref name="windscreen"/> its middle,
        /// <paramref name="glass"/> forward along its normal, up its slope) where the glass's lower part is, the sheet
        /// leaning back by <paramref name="tiltShare"/> of the glass's lean — so it stands up from that edge, away from
        /// the glass, never into the cab.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) Pose(Vector3 windscreen, Quaternion glass, float tiltShare, float gap, float height)
        {
            var turn = Quaternion.Slerp(Quaternion.identity, glass, tiltShare);   // the canvas's forward — the reader's look — tipped up by the tilt
            var edge = windscreen - glass * Vector3.up * (height / 2f) + glass * Vector3.forward * gap;
            return (edge + turn * Vector3.up * (height / 2f), turn);
        }
    }
}
