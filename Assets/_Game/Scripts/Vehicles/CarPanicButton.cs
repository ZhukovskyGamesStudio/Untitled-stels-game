using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The teleport's big red button (shown once the unique upgrade is fitted, CarUpgradeLook): on the glovebox for the driver
    /// and the passenger, in the van also over the windscreen for whoever stands in it. One looks at it and presses E —
    /// everyone is brought to the car (<see cref="GameManager.TeleportServer"/>).
    /// Then it recharges: fuel put into the shredder over what the drive needs (<see cref="CarUpgradeSettings.TeleportRecharge"/>).
    /// </summary>
    public class CarPanicButton : Interactable
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        [SerializeField] internal Car Car;
        [Tooltip("Which of the car's buttons: 0 the glovebox's, 1 the one over the van's windscreen.")]
        [SerializeField] internal int Number;
        [Tooltip("The little lamps under it, lit from the first as the teleport charges (none: no lamps).")]
        [SerializeField] internal Renderer[] Charge = System.Array.Empty<Renderer>();

        public override UseKind Kind => UseKind.CarPanic;
        public override bool WorksFrom(bool seat) => true;
        public override float Reach => 1.5f;
        public override float AimRadius => 0.14f;
        public override Vector3 Point => transform.position;
        public override Transform ReachRoot => Car != null ? Car.transform : transform;

        /// <summary>A slap of the palm on its red mushroom (its pivot is the mushroom's middle, its forward out of it: the asset builder).</summary>
        protected override HandJob PressedBy => HandJob.Shove;
        protected override (Vector3 at, Vector3 outward) Face => (transform.position + transform.forward * DomeHalf, transform.forward);

        /// <summary>Half the mushroom's height, metres.</summary>
        const float DomeHalf = 0.02f;

        void Awake() => Index = Number;

        int m_Lit = -1;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarPanicButton.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Charge.Length == 0) return;
            int lit = InRun ? View.TeleportChargePercent * Charge.Length / 100 : 0;
            if (lit == m_Lit) return;
            m_Lit = lit;
            for (int i = 0; i < Charge.Length; i++) if (Charge[i] != null) Charge[i].enabled = i < lit;
        }

        /// <summary>From the front seats, or standing in the car (<see cref="Car.ReachesPanic"/>).</summary>
        public override bool Usable(PlayerController player) => Car != null && Car.ReachesPanic(player);

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Usable(player) && InRun && View.TeleportReady;
            if (!Usable(player)) return null;
            if (available) return Loc.T("use.teleport");
            // asked every frame while aimed at: put together again only when the charge or the language changes
            int percent = InRun ? View.TeleportChargePercent : 0;
            if (m_Charging != null && percent == m_ChargingPercent && Loc.Version == m_ChargingLoc) return m_Charging;
            m_ChargingPercent = percent;
            m_ChargingLoc = Loc.Version;
            return m_Charging = Loc.F("use.teleport.charging", percent);
        }

        string m_Charging;
        int m_ChargingPercent, m_ChargingLoc;
    }
}
