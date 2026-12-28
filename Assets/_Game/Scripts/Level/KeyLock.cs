using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The lock of a key door (on the AutoDoor prefab; active only on doors of <see cref="LevelLayout.KeyDoors"/>): a
    /// player with a key block in the backpack opens it with E, the key is used up (<see cref="Game.GameManager.UseServer"/>).
    /// </summary>
    public class KeyLock : DoorPart
    {
        [Tooltip("The lock panels beside the frame: shown only on key doors.")]
        [SerializeField] internal GameObject[] Panels;

        public override UseKind Kind => UseKind.KeyDoor;
        public override float Reach => 2.0f;
        public override Vector3 Point => transform.position + Vector3.up * 1.1f;

        /// <summary>The key works only from the hand.</summary>
        public static bool HasKey(PlayerController player) => player.Inventory is var inventory && inventory != null && inventory.Backpack.Holds(ItemCatalog.Key);

        static bool Carries(PlayerController player) => player.Inventory is var inventory && inventory != null && inventory.Backpack.Has(ItemCatalog.Key);

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Door != null && Door.Locked && HasKey(player);
            if (Door == null || !Door.Locked) return null;
            return available ? Loc.T("use.keydoor") : Carries(player) ? Loc.T("use.keydoor.hand") : Loc.T("use.keydoor.nokey");
        }

        /// <summary>The key in the hand goes into the lock on the face the person stands at, and turns.</summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = -1;
            for (int i = 0; Panels != null && i < Panels.Length; i++)
                if (Panels[i] != null && Vector3.Dot(from - Panels[i].transform.position, Panels[i].transform.forward) > 0f) side = i;
            return side < 0 ? HandJob.None : HandJob.Turn;
        }

        public override HandPlace HandOn(HandJob job, int side) => side < 0 || Panels == null || side >= Panels.Length || Panels[side] == null ? default
            : new HandPlace { Job = job, Point = Panels[side].transform.TransformPoint(s_Keyhole), Normal = Panels[side].transform.forward };

        /// <summary>The keyhole's mouth on a panel (Tools/Blender/poi.py model_key_lock).</summary>
        static readonly Vector3 s_Keyhole = new(0f, 0.002f, 0.06f);

        protected override void Follow()
        {
            // (open doors need no hint)
            Index = Door.NeedsKey && !Door.Vault && Door.Locked ? Door.Index : -1;
            bool show = Door.NeedsKey && !Door.Vault; // the vault's door has its panels instead
            if (Panels != null)
                foreach (var p in Panels)
                    if (p != null && p.activeSelf != show) p.SetActive(show);
        }
    }
}
