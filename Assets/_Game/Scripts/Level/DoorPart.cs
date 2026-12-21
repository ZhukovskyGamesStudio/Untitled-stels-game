using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Something used on a door (its leaves, its key lock, the vault's wheel): whether it can be used, and as which, follows
    /// the door — told by it when its lock or its place in the house changes (<see cref="AutoDoor.WordChanged"/>).
    /// </summary>
    public abstract class DoorPart : Interactable
    {
        [SerializeField] internal AutoDoor Door;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (Door == null) return;
            Door.WordChanged += Follow;
            Follow();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Door != null) Door.WordChanged -= Follow;
        }

        /// <summary>The door as it is now: sets <see cref="Interactable.Index"/> (−1: not to be used).</summary>
        protected abstract void Follow();
    }
}
