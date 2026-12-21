using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The camp's courier in a sewer under a house (prefab Level/Sewer/Courier, put by <see cref="SewerLocation"/> where
    /// <see cref="SewerPlan.Courier"/> says; M11): a person of the camp who waits by the hall's wall while a reactor part that
    /// lay in an earlier house is about (<see cref="MetaRules.CourierHere"/> with the host's <see cref="GameManager.PartHouse"/>);
    /// E with the part in the backpack hands it over and it goes to the camp (GameManager.CourierServer). Always the same person.
    /// </summary>
    public class ReactorCourier : Interactable
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        [Tooltip("The courier (a person living down here): shown only while it waits.")]
        public Resident Body;

        int m_Depth = -1;
        bool m_Shown, m_Dressed;

        public override UseKind Kind => UseKind.Courier;
        public override float Reach => 2.2f;
        public override float AimRadius => 0.6f;
        public override Vector3 Point => transform.position + Vector3.up * 1.1f;

        /// <summary>The courier's look: the same person in every sewer (the camp sends one; index −1 of the camp's people stream, the residents are 0…).</summary>
        public static HumanLook Look()
        {
            var rng = new System.Random(LevelRandom.Mix(Salt.CampPeople, -1, 0));
            var look = HumanLookRules.Random(() => (float)rng.NextDouble());
            look.Person = (byte)(1 + rng.Next(PlayerLooks.Slots));
            return look;
        }

        /// <summary>Sets the courier up in the sewer under house <paramref name="depth"/>.</summary>
        public void Setup(int depth)
        {
            m_Depth = depth;
            Configure(depth);
            Refresh();
        }

        /// <summary>Whether the courier waits here now.</summary>
        bool Waiting => m_Depth >= 0 && InRun && MetaRules.CourierHere(View.PartHouse, m_Depth);

        public override bool Usable(PlayerController player) => Waiting;

        public override string Prompt(PlayerController player, out bool available)
        {
            var inv = player != null ? player.GetComponent<PlayerInventory>() : null;
            available = Waiting && inv != null && inv.Backpack.Carries(ItemCatalog.Reactor);
            return Waiting ? Loc.T(available ? "use.courier" : "use.courier.none") : null;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("ReactorCourier.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            Refresh();
        }

        void Refresh()
        {
            bool show = Waiting;
            if (show == m_Shown || Body == null) return;
            m_Shown = show;
            if (show && !m_Dressed)
            {
                Body.Dress(Look(), 2);
                m_Dressed = true;
            }
            Body.gameObject.SetActive(show);
        }
    }
}
