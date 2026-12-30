using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// The plate by a hospital room's door (prefab Level/RoomPlate, placed by <see cref="WaySignPlacer"/> from
    /// <see cref="RoomPlates"/>): the room's number, what it is, a strip of its department's colour; under it whose room it is, on a
    /// plate of its own or a paper card; and what time and people did to it (<see cref="SignWear"/>). One prefab a design
    /// (<see cref="SignDesign"/>). Its prefab's +Z is its face.
    /// </summary>
    public class RoomPlate : MonoBehaviour
    {
        [SerializeField] internal Text Number, Title;
        [SerializeField] internal Image Strip;
        [Tooltip("Each department's colour, indexed by HospitalUnit: the same as its corridor stripe (StyleKit.UnitBands)")]
        [SerializeField] internal Color[] UnitColours = new Color[0];
        [Tooltip("The plate with all that is on it: turned about a screw where it hangs askew, put away where it is gone")]
        [SerializeField] internal Transform Plate;
        [Tooltip("A corner's screw from the plate's middle (metres)")]
        [SerializeField] internal Vector2 Screw = new(0.174f, 0.104f);
        [Tooltip("The pale place on the wall under a plate that has moved or gone")]
        [SerializeField] internal GameObject Patch;
        [SerializeField] internal GameObject Dust, Crack, Crossed, Stamped;
        [Tooltip("Whose room it is: a plate, a paper card in a holder; and the name written on each")]
        [SerializeField] internal GameObject NamePlate, NameCard;
        [SerializeField] internal Text PlateName, CardName;
        [Tooltip("The trace a letter leaves that came off")]
        [SerializeField] internal Color Trace = new(1f, 1f, 1f, 0.16f);

        /// <summary>What is written on it.</summary>
        public RoomPlateSpot Shown { get; private set; }

        public void Show(RoomPlateSpot spot)
        {
            Shown = spot;
            Write();
            Wear();
        }

        void OnEnable() => Loc.Changed.Listen(Write);
        void OnDisable() => Loc.Changed.Unlisten(Write);

        void Write()
        {
            if (Shown.Title == null) return;
            if (Number != null) Number.text = Shown.Number.ToString();
            if (Title != null)
            {
                string title = Loc.T(RoomTitles.KeyOf(Shown.Title));
                Title.text = Shown.Wear == PlateWear.Lettering ? SignWear.Lost(title, Shown.Roll, "#" + ColorUtility.ToHtmlStringRGBA(Trace)) : title;
            }
            if (Shown.Person > 0)
            {
                string name = Loc.T(HospitalNames.KeyOf(Shown.Person));
                if (Shown.Doctor) name = Loc.F("room.dr", name);
                if (PlateName != null) PlateName.text = name;
                if (CardName != null) CardName.text = name;
            }
            if (Strip == null) return;
            int unit = (int)Shown.Unit;
            Strip.enabled = unit > 0 && unit < UnitColours.Length;
            if (Strip.enabled) Strip.color = UnitColours[unit];
        }

        /// <summary>What has happened to it: before the house's shell is merged, for good.</summary>
        void Wear()
        {
            var wear = Shown.Wear;
            var rng = new System.Random(Shown.Roll);
            float roll = (float)rng.NextDouble(), other = (float)rng.NextDouble();
            Put(NamePlate, Shown.Person > 0 && !Shown.Card);
            Put(NameCard, Shown.Person > 0 && Shown.Card);
            if (NameCard != null) NameCard.transform.localRotation = Quaternion.Euler(0f, 0f, (other - 0.5f) * 3f); // (somebody slipped it in by hand)
            Put(Patch, wear is PlateWear.Hanging or PlateWear.Gone);
            Put(Dust, Shown.Dusty);
            Put(Crack, wear == PlateWear.Cracked);
            Put(Crossed, Shown.Mark == PlateMark.Crossed);
            Put(Stamped, Shown.Mark == PlateMark.Stamped);
            if (Crack != null && roll < 0.5f) Crack.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            if (Plate == null) return;
            Put(Plate.gameObject, wear != PlateWear.Gone);
            float turn = wear switch { PlateWear.Crooked => 3f + 4f * roll, PlateWear.Hanging => 51f + 7f * roll, _ => 0f };
            if (Shown.Person > 0) turn = Mathf.Min(turn, 1f + 0.8f * roll); // (its lower corner stays off the name under it)
            // about the screw that holds: one that swung down hangs away from the door
            float held = wear == PlateWear.Hanging ? (Shown.DoorAtX ? -1f : 1f) : other < 0.5f ? -1f : 1f;
            var about = new Vector3(held * Screw.x, Screw.y, 0f);
            Plate.localRotation = Quaternion.Euler(0f, 0f, held * turn);
            Plate.localPosition = about - Plate.localRotation * about;
        }

        static void Put(GameObject go, bool on)
        {
            if (go != null) go.SetActive(on);
        }
    }
}
