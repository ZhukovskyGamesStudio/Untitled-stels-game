using Stealth.Configs;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The hospital's point of interest (prefab Props/MedTable): lie on it (hold E) and every trauma is cured
    /// (<see cref="Cure.All"/>), once per player per house.
    /// </summary>
    public class MedTable : Interactable
    {

        public override UseKind Kind => UseKind.MedTable;
        public override float HoldTime => 1.2f;
        public override float Reach => 2.0f;
        public override float AimRadius => 0.7f; // a whole table

        public override string Prompt(PlayerController player, out bool available)
        {
            available = false;
            if (World.IsOpened(OpenKeys.Med(player.ClientId))) return Loc.T("use.med.used");
            if (player.Traumas == Trauma.None) return Loc.T("use.med.full");
            available = true;
            return Loc.T("use.med");
        }
    }
}
