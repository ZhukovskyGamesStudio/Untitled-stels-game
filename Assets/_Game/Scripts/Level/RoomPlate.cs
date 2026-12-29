using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// The plate by a hospital room's door (prefab Level/RoomPlate, placed by <see cref="WaySignPlacer"/> from
    /// <see cref="RoomPlates"/>): the room's number, what it is, a strip of its department's colour. One prefab a design (<see cref="SignDesign"/>). Its prefab's +Z is its face.
    /// </summary>
    public class RoomPlate : MonoBehaviour
    {
        [SerializeField] internal Text Number, Title;
        [SerializeField] internal Image Strip;
        [Tooltip("Each department's colour, indexed by HospitalUnit: the same as its corridor stripe (StyleKit.UnitBands)")]
        [SerializeField] internal Color[] UnitColours = new Color[0];

        /// <summary>What is written on it.</summary>
        public RoomPlateSpot Shown { get; private set; }

        public void Show(RoomPlateSpot spot)
        {
            Shown = spot;
            Write();
        }

        void OnEnable() => Loc.Changed.Listen(Write);
        void OnDisable() => Loc.Changed.Unlisten(Write);

        void Write()
        {
            if (Shown.Title == null) return;
            if (Number != null) Number.text = Shown.Number.ToString();
            if (Title != null) Title.text = Loc.T(RoomTitles.KeyOf(Shown.Title));
            if (Strip == null) return;
            int unit = (int)Shown.Unit;
            Strip.enabled = unit > 0 && unit < UnitColours.Length;
            if (Strip.enabled) Strip.color = UnitColours[unit];
        }
    }
}
