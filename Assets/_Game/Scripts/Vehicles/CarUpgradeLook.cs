using Stealth.Game;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The car's upgrades as they look (every peer, by the replicated levels: <see cref="GameManager.Upgrades"/>): the
    /// shredder grows with the engine (the pickup's on its hood — Tools/Blender/car_upgrades.py car_shredder: a riveted
    /// funnel, an extra motor, a heavy housing with stacks; the van's under its bonnet — van_upgrades.py), the stack of
    /// crates growing with the trunk (CarCrates.Fitted: one, then one more per level, four in all; van_crates), the radio
    /// in the dash and the red
    /// panic button over the glovebox once they are fitted, and Linus asleep in the trunk (the van: on his cushion)
    /// whenever he is not out in a house — from the run's very start.
    /// </summary>
    public class CarUpgradeLook : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static CarUpgrades Upgrades => Run.Upgrades;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static StorageBot TheStorageBot => StorageBot.Active;

        [Tooltip("The stack's four crates from the bottom (the first always, then one per trunk level — CarCrates.Fitted).")]
        [SerializeField] internal GameObject[] Crates;
        [Tooltip("What the engine adds to the shredder, level 1, 2 and 3 (each shown from its level up).")]
        [SerializeField] internal GameObject[] Shredder;
        [Tooltip("The teleport's red button on the glovebox.")]
        [SerializeField] internal GameObject PanicButton;
        [Tooltip("The car radio in the dash (its songs: CarRadio).")]
        [SerializeField] internal GameObject Radio;
        [Tooltip("Linus's model curled up asleep in the trunk where the real one sleeps (shown while the real one is not out in a house).")]
        [SerializeField] internal GameObject KennelMule;

        void Update()
        {
            var up = InRun ? Upgrades : null;
            int trunk = up != null ? up.Level(CarUpgrade.Trunk) : 0;
            int engine = up != null ? up.Level(CarUpgrade.Engine) : 0;
            for (int i = 0; Crates != null && i < Crates.Length; i++) Show(Crates[i], CarCrates.Fitted(i, trunk));
            if (m_Car == null) m_Car = GetComponent<Car>();
            if (m_Car != null && m_Car.Shell != null) m_Car.Shell.ShowCrates(CarCrates.CountAt(trunk));
            for (int i = 0; Shredder != null && i < Shredder.Length; i++) Show(Shredder[i], i < engine);
            Show(PanicButton, up != null && up.Level(CarUpgrade.Teleport) > 0);
            Show(Radio, up != null && up.Level(CarUpgrade.Radio) > 0);
            Show(KennelMule, TheStorageBot == null);
        }

        Car m_Car;

        static void Show(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
