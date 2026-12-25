using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>A thing lying loose on the car's floor (prefab Vehicles/CargoPiece, shown by <see cref="Car"/> at <see cref="Cargo.Place"/>): E takes it into the backpack.</summary>
    public class CargoPiece : Interactable
    {
        readonly ItemModel m_Model = new();

        public CargoItem Item { get; private set; }
        /// <summary>A piece on the floor is taken with E; one in the shredder's mouth (index −1) only shows what is being eaten.</summary>
        public override bool Usable(PlayerController player) => Index >= 0;

        public override UseKind Kind => UseKind.CarCargo;
        public override float Reach => 2.2f;
        public override Vector3 Point => transform.position;
        public override float AimRadius => 0.3f; // pieces lie close together: the one looked at
        public override Transform ReachRoot => GetComponentInParent<Car>() is Car car ? car.transform : transform; // inside the bed's walls

        public void Show(int index, CargoItem item, ItemVisuals visuals)
        {
            Index = index;
            if (Item.Equals(item) && m_Model.Shown != null) return;
            Item = item;
            m_Model.Show(transform, visuals, item.Shape, item.Color);
            // on the floor it stands as on a room's floor (WorldItem): its lowest point on the floor; in the shredder's mouth
            // it stays as it is (the shredder turns it itself)
            if (index >= 0) Settle();
        }

        /// <summary>
        /// The thing in the car the look passes nearest to, within the hands' reach,
        /// or null: they lie close together, on the van's shelves one over the other, and the one looked at is meant, not the
        /// one nearest to the player.
        /// </summary>
        public static CargoPiece LookedAt(Aim look)
        {
            CargoPiece best = null;
            float bestMiss = float.MaxValue;
            foreach (var zone in ReachSearch.Under(look))
            {
                if (zone.Of is not CargoPiece piece || piece.Index < 0 || (piece.Point - look.Eye).sqrMagnitude > Mathf.Pow(piece.Reach + 0.8f, 2f)) continue;
                float miss = look.Miss(piece.Point, piece.Point);
                if (miss < bestMiss) (best, bestMiss) = (piece, miss);
            }
            return best;
        }

        /// <summary>How far over the floor the piece's origin stands so the shown model's lowest point is on it, metres.</summary>
        public float Lift { get; private set; }

        /// <summary>The shown model at rest, as on a room's floor: <see cref="Lift"/> from its lowest point.</summary>
        void Settle()
        {
            Lift = 0f;
            if (m_Model.Shown == null) return;
            m_Model.Shown.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            float low = float.MaxValue;
            foreach (var r in m_Model.Shown.GetComponentsInChildren<Renderer>())
                low = Mathf.Min(low, r.bounds.min.y - transform.position.y);
            if (low < float.MaxValue) Lift = -low;
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            available = true;
            return Loc.T("use.cargo");
        }
    }
}
