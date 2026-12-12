using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A sticky note with a code safe's code written on it by hand (prefab Level/CodeNote, <see cref="LevelLayout.CodeSafes"/>):
    /// it lies on a desk, a table or a shelf, built by every peer with the house. It is only read where it lies — nothing
    /// takes it, nothing says which safe it opens.
    /// </summary>
    public class CodeNote : MonoBehaviour
    {
        [Tooltip("The code written on the note (world-space text on its face).")]
        [SerializeField] internal Text Label;

        /// <summary>The code it shows («471», «CHB»).</summary>
        public string Code { get; private set; } = "";

        public void Show(string code)
        {
            Code = code ?? "";
            if (Label != null) Label.text = Code;
        }
    }
}
