using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's sign hung from the ceiling at a corridor fork (prefab Level/WaySign, placed by <see cref="WaySignPlacer"/>
    /// from <see cref="Wayfinding"/>): the floor over its rows, each row a department's colour (the same as its corridor
    /// stripe), an arrow — left, ahead or right —, its name and the numbers of its rooms, or the stairs or the way out. The
    /// plate is as tall as its rows. One prefab a design (<see cref="SignDesign"/>).
    /// Its prefab's +Z is its face.
    /// </summary>
    public class WaySign : MonoBehaviour
    {
        [Tooltip("The plate's frame, its pivot at its top edge: scaled in Y to the rows shown (metres)")]
        [SerializeField] internal Transform Plate;
        [Tooltip("What closes the plate below (a frame's lower rail): moved to the plate's lower edge")]
        [SerializeField] internal Transform Foot;
        [Tooltip("The film of dust on the plate (where nobody wipes it)")]
        [SerializeField] internal GameObject Dust;
        [Tooltip("The trace a letter leaves that came off")]
        [SerializeField] internal Color Trace = new(1f, 1f, 1f, 0.2f);
        [Tooltip("The floor's line over the rows")]
        [SerializeField] internal Text Floor;
        [Tooltip("One per row, top down (as many as Wayfinding.MaxRows)")]
        [SerializeField] internal Text[] Names = new Text[0];
        [Tooltip("The numbers of a department's rooms, at the row's right end")]
        [SerializeField] internal Text[] Numbers = new Text[0];
        [SerializeField] internal Image[] Swatches = new Image[0];
        [SerializeField] internal Image[] Arrows = new Image[0];
        [Tooltip("Each department's colour, indexed by HospitalUnit: the same as its corridor stripe (StyleKit.UnitBands)")]
        [SerializeField] internal Color[] UnitColours = new Color[0];
        [Tooltip("The swatch of the stairs' row and of the way out's")]
        [SerializeField] internal Color StairsColour = Color.white, ExitColour = Color.green;

        /// <summary>The plate's height over the rows (the floor's line) and each row's, in metres.</summary>
        public const float HeadHeight = 0.075f, RowHeight = 0.065f;

        WayPost m_Post;
        int m_Ground;
        string[] m_Ranges;
        /// <summary>The row whose name lost a letter (−1: none), and the roll it is picked by.</summary>
        int m_Lost = -1, m_Roll;

        /// <summary>Writes the sign of <paramref name="post"/> in the house of <paramref name="layout"/>.</summary>
        public void Show(WayPost post, LevelLayout layout)
        {
            m_Post = post;
            m_Ground = layout.Ground;
            m_Ranges = new string[post.Rows.Count];
            for (int i = 0; i < m_Ranges.Length; i++)
                m_Ranges[i] = post.Rows[i].Target == WayTarget.Unit ? RoomPlates.RangeOf(layout, post.Floor, post.Rows[i].Unit) : "";
            Write();
        }

        /// <summary>What time did to it (<see cref="SignWear.OfPost"/>): a letter off a row's name, dust.</summary>
        internal void Wear(int lostRow, int roll, bool dusty)
        {
            (m_Lost, m_Roll) = (lostRow, roll);
            if (Dust != null) Dust.SetActive(dusty);
            Write();
        }

        void OnEnable() => Loc.Changed.Listen(Write);
        void OnDisable() => Loc.Changed.Unlisten(Write);

        void Write()
        {
            if (m_Post == null) return;
            int n = Mathf.Min(m_Post.Rows.Count, Names.Length);
            if (Floor != null) Floor.text = Loc.F("way.floor_n", m_Post.Floor - m_Ground + 1);
            for (int i = 0; i < Names.Length; i++)
            {
                bool on = i < n;
                if (Names[i] != null) Names[i].gameObject.SetActive(on);
                if (i < Numbers.Length && Numbers[i] != null) Numbers[i].gameObject.SetActive(on);
                if (i < Swatches.Length && Swatches[i] != null) Swatches[i].gameObject.SetActive(on);
                if (i < Arrows.Length && Arrows[i] != null) Arrows[i].gameObject.SetActive(on);
                if (!on) continue;
                var row = m_Post.Rows[i];
                if (Names[i] != null) Names[i].text = i == m_Lost ? SignWear.Lost(Loc.T(KeyOf(row)), m_Roll, "#" + ColorUtility.ToHtmlStringRGBA(Trace)) : Loc.T(KeyOf(row));
                if (i < Numbers.Length && Numbers[i] != null) Numbers[i].text = m_Ranges[i];
                if (i < Swatches.Length && Swatches[i] != null) Swatches[i].color = ColourOf(row);
                if (i < Arrows.Length && Arrows[i] != null) Arrows[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, AngleOf(row.Turn));
            }
            float h = HeadHeight + n * RowHeight;
            if (Plate != null) Plate.localScale = new Vector3(1f, h, 1f);
            if (Foot != null) Foot.localPosition = new Vector3(0f, -h, 0f);
            // the face as tall as the board: hung from its top, in mm
            var face = GetComponentInChildren<Canvas>(true)?.transform as RectTransform;
            if (face != null) face.sizeDelta = new Vector2(face.sizeDelta.x, h * 1000f);
        }

        /// <summary>The text key of a row: a department's name, the stairs, the way out.</summary>
        public static string KeyOf(WayRow row) => row.Target switch
        {
            WayTarget.Stairs => "way.stairs",
            WayTarget.Exit => "way.exit",
            _ => "way." + row.Unit.ToString().ToLowerInvariant(),
        };

        /// <summary>The arrow's turn on the plate (it points up: ahead).</summary>
        public static float AngleOf(WayTurn turn) => turn switch { WayTurn.Left => 90f, WayTurn.Right => -90f, _ => 0f };

        Color ColourOf(WayRow row) => row.Target switch
        {
            WayTarget.Stairs => StairsColour,
            WayTarget.Exit => ExitColour,
            _ => (int)row.Unit < UnitColours.Length ? UnitColours[(int)row.Unit] : Color.grey,
        };
    }
}
