using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// A key of a code safe's keypad on its door (prefab Props/Safe, <see cref="SafeKeypad"/>): pressed with E like a lift's
    /// button — the server takes the key (<see cref="Game.GameManager.UseServer"/>, <see cref="CodeLock.Press"/>) and every
    /// peer sees what was typed. <see cref="Interactable.Index"/> is the safe and the key (<see cref="CodeLock.KeyIndex"/>).
    /// </summary>
    public class SafeKey : Interactable
    {
        [Tooltip("The key's id: 0 … 9 a symbol (CodeLock.Glyph), 10 enter.")]
        [SerializeField] internal int Key;
        [Tooltip("The lamp ring round the key: it flashes when the key is pressed.")]
        [SerializeField] internal Renderer Lamp;
        [Tooltip("The safe it is on: its own body does not stand between the hands and the key.")]
        [SerializeField] internal SafeBox Safe;

        [Tooltip("The key's cap: it goes in under a finger.")]
        [SerializeField] internal Transform Cap;

        /// <summary>What it types into (its keypad's <see cref="SafeKeypad.Setup"/>): the safe, or a lock of the conspiracy hatch.</summary>
        internal ICodePad Pad;

        public override UseKind Kind => UseKind.SafeKey;
        public override Vector3 Point => transform.position + transform.forward * 0.014f;
        public override float AimRadius => 0.026f;
        public override float Reach => 1.5f;
        public override Transform ReachRoot => Pad != null ? Pad.Root : transform;

        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = 0;
            return HandJob.Press;
        }

        public override HandPlace HandOn(HandJob job, int side) => new() { Job = job, Point = Point, Normal = transform.forward };

        /// <summary>How far the cap goes in, metres.</summary>
        const float CapTravel = 0.003f;

        SpringPart m_Cap;
        Vector3 m_CapAt;

        public override void HandWorks(int side, float amount)
        {
            if (Cap == null) return;
            if (m_Cap == null)
            {
                m_CapAt = Cap.localPosition;
                m_Cap = new SpringPart(this, k => Cap.position = Cap.parent.TransformPoint(m_CapAt) - transform.forward * (CapTravel * k));
            }
            m_Cap.Hold(amount);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_Cap?.Stop();
        }

        public override bool Usable(PlayerController player) => Pad != null && Pad.HasCode && !Pad.Opened;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Usable(player);
            if (Key == CodeLock.Enter || Pad == null) return Loc.T("use.safe_enter");
            // asked every frame while aimed at: put together again only for another alphabet or language
            var alphabet = Pad.Alphabet;
            if (m_Prompt != null && alphabet == m_PromptAlphabet && Loc.Version == m_PromptLoc) return m_Prompt;
            m_PromptAlphabet = alphabet;
            m_PromptLoc = Loc.Version;
            return m_Prompt = Loc.F("use.safe_key", CodeLock.Glyph(alphabet, Key).ToString());
        }

        string m_Prompt;
        CodeAlphabet m_PromptAlphabet;
        int m_PromptLoc;
    }
}
