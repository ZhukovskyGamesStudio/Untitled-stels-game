using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The stack of the team's crates in the car (the van: on the floor behind the rear row, before Linus's cushion,
    /// across from the workbench; van_upgrades.py crates): E opens them — the backpack opens as with Tab and the grid of
    /// every fitted crate shows beside it (<see cref="UI.InventoryUI"/>), as the workbench opens them too. A crate is a
    /// plain store, <see cref="CarCrates.Columns"/> × <see cref="CarCrates.Rows"/> cells; the trunk's upgrade stacks
    /// another one on top (<see cref="CarCrates.Fitted"/>); their things are the team's (<see cref="Game.GameManager.Crates"/>).
    /// </summary>
    public class CarCrateStack : Interactable
    {
        public override UseKind Kind => UseKind.CarCrates;
        public override float Reach => 2.4f;
        public override Vector3 Point => transform.position;
        public override float AimRadius => 0.45f;
        public override Transform ReachRoot => m_Root != null ? m_Root : m_Root = GetComponentInParent<Car>() is Car car ? car.transform : transform;
        Transform m_Root;

        void Awake() => Index = 0;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = true;
            return Loc.T("use.crates");
        }
    }
}
