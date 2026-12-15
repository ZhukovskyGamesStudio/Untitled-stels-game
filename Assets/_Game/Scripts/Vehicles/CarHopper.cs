using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The engine's hopper on the car's hood (the van's: under its bonnet, open it first): it eats anything. Hold E: the loot from your backpack becomes fuel (with an
    /// empty backpack — everything heaped in the bed). The drive to the next house burns the house's "quota" of it.
    /// </summary>
    public class CarHopper : Interactable
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static Cargo RunCargo => Run.Cargo;

        public override UseKind Kind => UseKind.CarHopper;
        public override float HoldTime => 0.5f;
        public override float Reach => 2.3f;
        public override Vector3 Point => transform.position;
        public override float AimRadius => 0.5f; // its mouth
        public override Transform ReachRoot => GetComponentInParent<Car>() is Car car ? car.transform : transform; // on the car's own hood

        void Awake() => Index = 0;

        /// <summary>Under the van's bonnet it takes things only with the bonnet open (the pickup's stands open).</summary>
        public override bool Usable(PlayerController player) => !(GetComponentInParent<Car>() is Car car) || car.DoorOpen(CarDoors.Bonnet);

        /// <summary>Fuel the loot in this backpack gives.</summary>
        public static int BackpackFuel(PlayerInventory inventory)
        {
            int v = 0;
            if (inventory != null) foreach (var e in inventory.Items) if (!ItemCatalog.IsTool(e.Shape)) v += e.Value;
            return v;
        }

        public static int BedFuel(Cargo cargo)
        {
            int v = 0;
            foreach (var e in cargo.Items) if (!ItemCatalog.IsTool(e.Shape)) v += e.Value;
            return v;
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            int pack = BackpackFuel(player.GetComponent<PlayerInventory>());
            int bed = InRun ? BedFuel(RunCargo) : 0;
            available = pack > 0 || bed > 0;
            if (pack > 0) return Loc.F("use.hopper", pack);
            if (bed > 0) return Loc.F("use.hopper.bed", bed);
            return Loc.T("use.hopper.empty");
        }
    }
}
