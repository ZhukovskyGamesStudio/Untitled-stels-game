using Unity.Netcode.Components;

namespace Stealth.Net
{
    /// <summary>
    /// The car's NetworkTransform: on a peer that does not drive, it moves the car when the car asks (<see cref="Place"/>),
    /// at the start of its frame — not at Netcode's own moment between Update and LateUpdate, when everyone riding in the
    /// car has already been put on their places in it.
    /// </summary>
    public class CarTransform : NetworkTransform
    {
        /// <summary>Netcode's moment: nothing, the car has been placed already this frame.</summary>
        public override void OnUpdate() { }

        /// <summary>The car where its driver has it now (nothing on the driver's own peer).</summary>
        public void Place() => base.OnUpdate();
    }
}
