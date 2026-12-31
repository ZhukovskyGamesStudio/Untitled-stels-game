using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// A screen in the car the team reads (the van's: the wide one over the terminal for the couch, the one on the dash for the
    /// front seats): the drive's report of the last house, then the run's map, are shown on it (UI.DriveReportView). The transform is the middle of the
    /// picture just off the glass: +Z into the screen, the way its reader looks, +Y up it. It hangs under the car's body, not
    /// under the model: a mirrored model would mirror the words (<see cref="Car"/> moves it to the other side by itself).
    /// </summary>
    public class CarScreen : MonoBehaviour
    {
        [Tooltip("The picture's width and height, metres.")]
        [SerializeField] internal Vector2 Size = new(1f, 0.59f);

        /// <summary>The picture's width and height, metres.</summary>
        public Vector2 Picture => Size;
    }
}
