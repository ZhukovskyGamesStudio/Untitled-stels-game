using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The hostage's cage (Prefabs/Props/Cage, <see cref="LevelLayout.Cage"/>): a player carrying its key
    /// (<see cref="ItemCatalog.CageKey"/>, which one of the guards carries) opens it with E; the hostage slips away and
    /// leaves the team a reward (<see cref="Game.GameManager.UseServer"/>). Its door bars and the hostage are hidden once freed.
    /// </summary>
    public class Cage : Interactable
    {
        /// <summary>Where the person stands in the cage (its space): at the back, facing the door (+Z).</summary>
        static readonly Vector3 HostageAt = new(0f, 0.06f, -0.42f);

        [Tooltip("The bars of the door (hidden once open) and their collider.")]
        public GameObject Door;
        public Collider DoorCollider;
        [Tooltip("The person inside (gone once freed): a player's rigged human with a random look and outfit is put here.")]
        public GameObject Hostage;

        /// <summary>The person in the cage: made like a player's character — by the house's seed, the same on every peer.</summary>
        public HumanLook Look { get; private set; }
        /// <summary>Its voice's pitch (<see cref="Audio.PeopleSounds.HostagePitch"/>): higher for a woman, deeper for a man.</summary>
        public float VoicePitch { get; private set; } = 1f;

        HumanRig m_Rig;

        /// <summary>
        /// Every peer, once the house is built: who sits in this cage — a random person of the character editor (looks and
        /// outfit, <see cref="HumanLookRules.Random"/>) on a player's rigged human, standing at the back facing the door.
        /// </summary>
        protected override void OnConfigured()
        {
            var rng = new System.Random(LevelRandom.Mix(LevelRandom.Seed, Salt.HostageLook, Index));
            var look = HumanLookRules.Random(() => (float)rng.NextDouble());
            look.Person = (byte)(1 + rng.Next(PlayerLooks.Slots));
            Look = look;
            VoicePitch = Audio.PeopleSounds.HostagePitch(look, (float)rng.NextDouble());
            if (m_Rig != null) Destroy(m_Rig.gameObject);
            m_Rig = null;
            var person = HumanLookRules.PersonOf(look, 0);
            var prefab = VisualStyles.PlayerRigFor(person);
            if (prefab == null || Hostage == null) return;
            var go = Instantiate(prefab, Hostage.transform);
            go.transform.SetLocalPositionAndRotation(HostageAt, Quaternion.identity);
            m_Rig = go.GetComponent<HumanRig>();
            if (go.TryGetComponent<HumanWardrobe>(out var wardrobe))
            {
                wardrobe.Dress(HumanLookRules.Outfit(look, VisualStyles.OutfitFor(person)), VisualStyles.Wardrobe);
                wardrobe.WearHair(HumanLookRules.HairItem(look), VisualStyles.Wardrobe);
            }
            PlayerLooks.Paint(go.transform, Index, PlayerLooks.ClothesColor(wardrobe != null ? wardrobe.ItemIn("top") : HumanLookRules.WornIn(look, 0, null)));
            if (m_Rig != null) m_Rig.ApplyLook(look);
        }

        void Update()
        {
            // standing in its Idle: nothing held, nowhere to go
            if (m_Rig != null && m_Rig.isActiveAndEnabled) m_Rig.Pose(0f, false, false, 0f);
        }


        public override UseKind Kind => UseKind.Cage;
        public override float Reach => 2.2f;
        public override Vector3 Point => transform.position + transform.forward * (HouseFeatures.CageSize / 2f + 0.05f) + Vector3.up * 1.1f;
        public override float AimRadius => 0.8f;
        public bool Freed => Index >= 0 && World.IsOpened(OpenKeys.CageOpen(Index));

        /// <summary>The key works only from the hand.</summary>
        public static bool HasKey(PlayerController player) =>
            player.TryGetComponent<PlayerInventory>(out var inventory) && inventory.Holds(ItemCatalog.CageKey);

        static bool Carries(PlayerController player) =>
            player.TryGetComponent<PlayerInventory>(out var inventory) && inventory.Has(ItemCatalog.CageKey);

        public override string Prompt(PlayerController player, out bool available)
        {
            // with the key: free the hostage; without: ask where it is (the hostage points out the guard who carries it)
            available = !Freed;
            if (Freed) return null;
            return HasKey(player) ? Loc.T("use.cage") : Carries(player) ? Loc.T("use.cage.hand") : Loc.T("use.cage.ask");
        }

        void LateUpdate()
        {
            bool closed = !Freed;
            if (Door != null && Door.activeSelf != closed) Door.SetActive(closed);
            if (DoorCollider != null && DoorCollider.enabled != closed) DoorCollider.enabled = closed;
            if (Hostage != null && Hostage.activeSelf != closed) Hostage.SetActive(closed);
        }
    }
}
