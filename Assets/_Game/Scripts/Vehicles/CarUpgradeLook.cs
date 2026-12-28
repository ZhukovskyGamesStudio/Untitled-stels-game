using Stealth.Game;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The car's upgrades as they look (every peer, by the replicated levels: <see cref="GameManager.Upgrades"/>): the
    /// shredder grows with the engine (the pickup's on its hood — Tools/Blender/car_upgrades.py car_shredder: a riveted
    /// funnel, an extra motor, a heavy housing with stacks; the van's under its bonnet — van_upgrades.py: a zinc funnel on the
    /// hopper, orange machinery beside it, a striped hydraulic press over it and gold teeth on the drums), the crates in the
    /// van's rack by the trunk's level (CarCrates.Fitted: one, then one more per level, four in all; van_crates; an empty bay
    /// has a net over it), the radio in the dash (with it the loudspeakers over the windscreen) and the teleport's red button
    /// over the glovebox (with it the one over the windscreen) once they are fitted, and Linus asleep in the trunk (the van: on
    /// his bed under the crates) whenever he is not out in a house — from the run's very start.
    /// </summary>
    public class CarUpgradeLook : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static CarUpgrades Upgrades => Run.Upgrades;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static StorageBot TheStorageBot => StorageBot.Active;

        [Tooltip("The four crates by number (the first always, then one per trunk level — CarCrates.Fitted).")]
        [SerializeField] internal GameObject[] Crates;
        [Tooltip("The nets over the bays of the second, third and fourth crate, each while its crate is not fitted (the first crate is always there).")]
        [SerializeField] internal GameObject[] Nets;
        [Tooltip("What the engine adds to the shredder, level 1, 2 and 3 (each shown from its level up).")]
        [SerializeField] internal GameObject[] Shredder;
        [Tooltip("What the engine's last level puts on the drums, turning with them (the van's gold caps on the cutters' teeth); the pickup has none.")]
        [SerializeField] internal GameObject[] Teeth;
        [Tooltip("The teleport's red button on the glovebox.")]
        [SerializeField] internal GameObject PanicButton;
        [Tooltip("The car radio in the dash (its songs: CarRadio).")]
        [SerializeField] internal GameObject Radio;
        [Tooltip("Linus's model curled up asleep in the trunk where the real one sleeps (shown while the real one is not out in a house).")]
        [SerializeField] internal GameObject KennelMule;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarUpgradeLook.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var up = InRun ? Upgrades : null;
            int version = up != null ? up.Version : -1;
            bool mule = TheStorageBot == null;
            // only when the levels or Linus's whereabouts have changed (a client's levels bump the version too: CarUpgrades.Apply)
            if (m_Shown && up == m_ShownOf && version == m_ShownVersion && mule == m_ShownMule) return;
            m_Shown = true;
            m_ShownOf = up;
            m_ShownVersion = version;
            m_ShownMule = mule;
            Show(up, mule);
        }

        /// <summary>The car as these levels make it look (null: nothing bought), Linus asleep in it or not. The editor's pictures ask for a stage of their own.</summary>
        internal void Show(CarUpgrades up, bool mule)
        {
            int trunk = up != null ? up.Level(CarUpgrade.Trunk) : 0;
            int engine = up != null ? up.Level(CarUpgrade.Engine) : 0;
            for (int i = 0; Crates != null && i < Crates.Length; i++) Show(Crates[i], CarCrates.Fitted(i, trunk));
            for (int i = 0; Nets != null && i < Nets.Length; i++) Show(Nets[i], !CarCrates.Fitted(i + 1, trunk));
            for (int i = 0; Shredder != null && i < Shredder.Length; i++) Show(Shredder[i], i < engine);
            for (int i = 0; Teeth != null && i < Teeth.Length; i++) Show(Teeth[i], Shredder != null && engine >= Shredder.Length);
            Show(PanicButton, up != null && up.Level(CarUpgrade.Teleport) > 0);
            Show(Radio, up != null && up.Level(CarUpgrade.Radio) > 0);
            Show(KennelMule, mule);
        }

        bool m_Shown, m_ShownMule;
        CarUpgrades m_ShownOf;
        int m_ShownVersion;

        static void Show(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
