using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The last house's report on the drive, on a world-space canvas. In the van — on the car's own screens (prefab
    /// UI/DriveScreen: lit letters on dark glass; <see cref="PlaceOn"/>): the wide one over the terminal, the one on the
    /// dash. In the pickup (prefab UI/DriveReport) — a steel plate before the car's windscreen from outside, its lower edge a few centimetres off the glass, leaning back half as far as the glass (the
    /// glass's full slant read as lying flat; upright looked like a board in the road) — the game's steel interface, but in
    /// the world and the same one for the whole team (<see cref="GameHUD"/> puts it there and fills it). A row per player:
    /// who, their title, what they did, a few numbers. After them the run's map takes the sheet (<see cref="RouteBoardView"/>).
    /// </summary>
    public class DriveReportView : MonoBehaviour
    {
        [SerializeField] internal GameObject Panel;
        [Tooltip("The results' page: the header and the rows")]
        [SerializeField] internal GameObject Results;
        [Tooltip("The map's page: the run's houses and the car on its way")]
        [SerializeField] internal RouteBoardView Map;
        [SerializeField] internal Text Header;
        [SerializeField] internal StatsRowView[] Rows = new StatsRowView[0];
        [Tooltip("How far the sheet leans back, a share of the glass's own lean (the whole of it read as lying flat, none as a board in the road)")]
        [SerializeField] internal float TiltShare = 0.5f;
        [Tooltip("How far out from the glass the sheet's lower edge is, metres (the sheet leans less: its top stands further off)")]
        [SerializeField] internal float Gap = 0.05f;
        [Tooltip("The sheet's height, metres (about a windscreen's along its slope)")]
        [SerializeField] internal float Height = 0.68f;

        /// <summary>How many rows the sheet holds at their full size; a bigger team's are smaller.</summary>
        const int FullRows = 4;

        /// <summary>Where a row's top is on the sheet at the full size (the builder's place for it).</summary>
        public static Vector2 RowAt(int row) => new(0f, -68f - row * 92f);

        int m_Fitted = FullRows;

        /// <summary>The rows made to fit the sheet for this many players.</summary>
        public void Fit(int players)
        {
            players = Mathf.Max(FullRows, players);
            if (m_Fitted == players) return;
            m_Fitted = players;
            float scale = (float)FullRows / players;
            for (int i = 0; i < Rows.Length; i++)
            {
                var row = (RectTransform)Rows[i].transform;
                row.localScale = Vector3.one * scale;
                row.anchoredPosition = RowAt(0) + (RowAt(i) - RowAt(0)) * scale;
            }
        }

        /// <summary>On a screen of the car (<see cref="CarScreen"/>), filling its picture, with the car's body.</summary>
        public void PlaceOn(CarScreen screen)
        {
            transform.SetPositionAndRotation(screen.transform.position, screen.transform.rotation);
            var sheet = (RectTransform)transform;
            var picture = screen.Picture;
            if (sheet.rect.height > 0f && sheet.rect.width > 0f)
                sheet.localScale = Vector3.one * Mathf.Min(picture.y / sheet.rect.height, picture.x / sheet.rect.width);
        }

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
