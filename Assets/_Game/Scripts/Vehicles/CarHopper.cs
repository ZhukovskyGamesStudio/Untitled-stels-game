using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The engine's hopper on the car's hood (the van's: under its bonnet, open it first): it eats anything. Hold E: the loot from your backpack becomes fuel — not what is
    /// in the hand, worn or in a quick slot (with no such loot — everything heaped in the bed). The drive to the next house burns the house's "quota" of it.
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

        /// <summary>Fuel all the loot on this player gives (the held, the worn and the quick slots' too: by hand it burns as well).</summary>
        public static int BackpackFuel(PlayerInventory inventory)
        {
            int v = 0;
            if (inventory != null) foreach (var e in inventory.Items) if (!ItemCatalog.IsTool(e.Shape)) v += e.Value;
            return v;
        }

        /// <summary>Fuel the loot E puts in gives: what lies in the grids (<see cref="PlayerInventory.TakeLootServer"/>).</summary>
        public static int LooseFuel(PlayerInventory inventory)
        {
            int v = 0;
            if (inventory != null) foreach (var e in inventory.Items) if (!ItemCatalog.IsTool(e.Shape) && !Backpack.Equipped(e)) v += e.Value;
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
            int pack = LooseFuel(player.Inventory);
            int bed = InRun ? BedFuel(RunCargo) : 0;
            available = pack > 0 || bed > 0;
            // asked every frame while aimed at: the words are put together again only when the fuel or the language changes
            int fuel = pack > 0 ? pack : bed > 0 ? -bed : 0;
            if (m_Prompt != null && fuel == m_PromptFuel && Loc.Version == m_PromptLoc) return m_Prompt;
            m_PromptFuel = fuel;
            m_PromptLoc = Loc.Version;
            return m_Prompt = pack > 0 ? Loc.F("use.hopper", pack) : bed > 0 ? Loc.F("use.hopper.bed", bed) : Loc.T("use.hopper.empty");
        }

        string m_Prompt;
        int m_PromptFuel, m_PromptLoc; // what it was put together for (fuel: + the backpack's, − the bed's)
    }
}
