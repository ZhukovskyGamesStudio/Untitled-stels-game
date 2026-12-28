using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// One drawer or door of a piece of furniture (<see cref="Storage"/>) as a hand works it: pulled by its handle, pushed
    /// shut by the palm (<see cref="PartHandle"/>), the hand riding on it as it moves.
    /// </summary>
    internal sealed class StoragePart : IHandThing
    {
        readonly Storage m_Storage;
        readonly int m_Part;

        internal StoragePart(Storage storage, int part)
        {
            m_Storage = storage;
            m_Part = part;
        }

        public UseKind Kind => UseKind.StoragePart;
        public int Index => m_Storage.Index < 0 ? -1 : OpenKeys.StoragePart(m_Storage.Index, m_Part);
        public bool Stands => m_Storage != null;
        public Vector3 Point => m_Storage.HandPlaceOf(m_Part, HandJob.Lever).Point;
        public float OpenShare => m_Storage.ShownOpen(m_Part);
        public int StandsAs => m_Storage.IsOpen(m_Part) ? 1 : 0;
        public bool Stoops => true;
        public bool AmongKeys => false;
        public bool Usable(PlayerController player) => !m_Storage.Locked;

        public HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = Vector3.Dot(from - m_Storage.ClosedMiddle(m_Part), m_Storage.Front) > 0f ? 0 : -1;
            return side < 0 ? HandJob.None : OpenShare > 0.5f && m_Storage.MotionOf(m_Part) != PartMotion.Sash ? HandJob.Shove : HandJob.Lever;
        }

        public HandPlace HandOn(HandJob job, int side) => side < 0 ? default : m_Storage.HandPlaceOf(m_Part, job);

        public HandPlace Beside => default;
        public float WalksUp => 0f;

        /// <summary>(Nothing on it turns under the hand: it goes with the part itself.)</summary>
        public void HandWorks(int side, float amount) { }

        public Vector3 StepClear(Vector3 from, Vector3 step) => OpenShare > 0.5f ? step : m_Storage.StepClear(m_Part, from, step);
    }
}
