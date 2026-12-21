using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The clothes hanging on the wall of the conspiracy theorist's room (prefab Level/ClothesHanger, <see cref="ConspiracyRoom"/>):
    /// a hook and a hanger with a top or a pair of trousers on it, in the item's colour. E takes them (the server keeps it,
    /// <see cref="JobStage.ClothesTaken"/>); every peer of the team then unlocks the item for good (<see cref="ClothesUnlocks"/>)
    /// and the hanger is left empty.
    /// </summary>
    public class ClothesHanger : StateInteractable
    {
        [Tooltip("The top on the hanger (shown for a top).")]
        [SerializeField] internal GameObject Top;
        [Tooltip("The trousers on the hanger (shown for trousers).")]
        [SerializeField] internal GameObject Bottom;
        [Tooltip("The clothes' renderers, tinted the item's colour.")]
        [SerializeField] internal Renderer[] Cloth = new Renderer[0];

        public override UseKind Kind => UseKind.Clothes;
        public override Vector3 Point => transform.position + Vector3.up * 1.35f + transform.forward * 0.1f;
        public override float AimRadius => 0.4f;

        string m_Item;
        bool m_Taken;

        protected override int Key => OpenKeys.Stage(JobStage.ClothesTaken);

        /// <summary>The house's clothes (every peer, with the level).</summary>
        public void Setup(string item)
        {
            m_Item = item;
            Configure(0);
            bool top = ClothesUnlocks.IsTop(item);
            if (Top != null) Top.SetActive(top);
            if (Bottom != null) Bottom.SetActive(!top);
            var c = ColourOf(item);
            var block = new MaterialPropertyBlock();
            foreach (var r in Cloth)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                r.SetPropertyBlock(block);
            }
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>The hanging clothes' colour: what each found item is made of.</summary>
        static Color ColourOf(string item) => item switch
        {
            "parka" => new Color(0.28f, 0.33f, 0.2f),
            "tracksuit" => new Color(0.14f, 0.2f, 0.42f),
            "trench" => new Color(0.6f, 0.5f, 0.34f),
            "joggers" => new Color(0.3f, 0.3f, 0.31f),
            _ => new Color(0.2f, 0.27f, 0.38f),
        };

        public override bool Usable(PlayerController player) => m_Item != null && !World.IsOpened(Key);

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Usable(player);
            return available ? Loc.T("use.clothes_take") : null;
        }

        protected override void Follow()
        {
            if (m_Item == null || m_Taken || !World.IsOpened(Key)) return;
            m_Taken = true;
            ClothesUnlocks.Unlock(m_Item); // (this computer's player: whoever is in the house when the team takes them)
            if (Top != null) Top.SetActive(false);
            if (Bottom != null) Bottom.SetActive(false);
        }
    }
}
