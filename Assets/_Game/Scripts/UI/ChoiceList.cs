using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The settings' drop-down list (uGUI's Dropdown) that knows whether its list is open: Esc closes an open list first,
    /// not the page under it. The list is open exactly while its blocker (the click-anywhere-to-close layer) exists; the
    /// list itself lingers a moment longer, fading out.
    /// </summary>
    public class ChoiceList : Dropdown
    {
        /// <summary>The list is shown (from the click that opened it to the choice, a click outside or Esc).</summary>
        public bool Open { get; private set; }

        protected override GameObject CreateBlocker(Canvas rootCanvas)
        {
            Open = true;
            return base.CreateBlocker(rootCanvas);
        }

        protected override void DestroyBlocker(GameObject blocker)
        {
            Open = false;
            base.DestroyBlocker(blocker);
        }

        protected override void OnDisable()
        {
            Open = false;
            base.OnDisable();
        }
    }
}
