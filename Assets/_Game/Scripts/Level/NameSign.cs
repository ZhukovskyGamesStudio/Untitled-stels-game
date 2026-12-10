using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A little sign on the floor of the cheat panel's furniture showroom and robot zoo (prefab Level/NameSign): the exact
    /// name of the piece of furniture or the robot it stands by (its <see cref="PropKind"/> / <see cref="RobotKind"/>, as
    /// the code calls it). E on it copies that name to the clipboard of this player — to paste into a list of fixes. Nothing
    /// goes to the server.
    /// </summary>
    public class NameSign : Interactable
    {
        [Tooltip("The name written on the sign.")]
        [SerializeField] internal Text Label;

        /// <summary>The name it shows and copies.</summary>
        public string Name { get; private set; } = "";

        public override UseKind Kind => UseKind.NameSign;
        public override Vector3 Point => transform.position + Vector3.up * 0.14f;
        public override float AimRadius => 0.3f;
        public override float Reach => 2.6f;

        public void Setup(int index, string name)
        {
            Name = name ?? "";
            if (Label != null) Label.text = Name;
            Configure(index);
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Name.Length > 0;
            return Loc.T("hint.copy_name");
        }

        /// <summary>This player's clipboard gets the name.</summary>
        public void Copy()
        {
            if (Name.Length > 0) GUIUtility.systemCopyBuffer = Name;
        }
    }
}
