using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// The floor's number on a hospital stairwell's wall beside its door onto the floor (prefab Level/FloorSign, placed by
    /// <see cref="WaySignPlacer"/> from <see cref="Wayfinding"/>): a big number and the word «floor» under it. Its prefab's
    /// +Z is its face.
    /// </summary>
    public class FloorSign : MonoBehaviour
    {
        [SerializeField] internal Text Number;
        [SerializeField] internal Text Word;

        /// <summary>The floor written on it (the ground floor is 1).</summary>
        public int Shown { get; private set; }

        public void Show(int number)
        {
            Shown = number;
            Write();
        }

        void OnEnable() => Loc.Changed.Listen(Write);
        void OnDisable() => Loc.Changed.Unlisten(Write);

        void Write()
        {
            if (Number != null) Number.text = Shown.ToString();
            if (Word != null) Word.text = Loc.T("way.floor");
        }
    }
}
