using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// One of the two code locks on the conspiracy theorist's hatch (prefab Level/SealedHatch, <see cref="ConspiracyRoom"/>):
    /// a lock bolted on the lid by its free edge (it opens with the lid), a keypad on its slope, letters on one, digits on the other. Typed like a code safe's
    /// (<see cref="SafeKeypad"/>, the server: GameCodeSafes); the right code opens it for good (<see cref="OpenKeys.Safe"/> of
    /// its index). With both open the hatch's lid can be lifted.
    /// </summary>
    public class HatchLock : MonoBehaviour, ICodePad
    {
        [Tooltip("Its keypad.")]
        [SerializeField] internal SafeKeypad Pad;
        [Tooltip("The lamp over the keypad: red while locked, green once open.")]
        [SerializeField] internal Renderer Lamp;
        [Tooltip("Which of the hatch's locks: 0 the letters, 1 the digits.")]
        [SerializeField] internal int Part;

        static readonly List<HatchLock> s_All = new();

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_ByIndex.Clear();
        }

        static readonly Numbered<HatchLock> s_ByIndex = new();

        public int Index { get; private set; } = -1;
        public bool HasCode => Index >= 0;
        public CodeAlphabet Alphabet => ConspiracyRoom.Alphabets[Mathf.Clamp(Part, 0, 1)];
        public int Code { get; private set; }
        public bool Opened => Index >= 0 && World.IsOpened(OpenKeys.Safe(Index));
        public Transform Root => transform;

        /// <summary>The lock of this code-lock index now in the house, or null.</summary>
        public static HatchLock Find(int index) => s_ByIndex.Of(index);

        /// <summary>Both of the hatch's locks are open (no hatch: false).</summary>
        public static bool BothOpen()
        {
            int open = 0;
            foreach (var l in s_All) if (l != null && l.Opened) open++;
            return open >= 2;
        }

        /// <summary>The house's code for this lock (every peer, with the level).</summary>
        public void Setup(int code)
        {
            s_ByIndex.Drop(Index, this);
            Index = ConspiracyRoom.LockIndex(Mathf.Clamp(Part, 0, 1));
            if (isActiveAndEnabled) s_ByIndex.Put(Index, this);
            Code = code;
            if (Pad != null)
            {
                Pad.gameObject.SetActive(true);
                Pad.Setup(this);
            }
            Look();
        }

        void OnEnable()
        {
            s_All.Add(this);
            s_ByIndex.Put(Index, this);
            Look();
        }

        void OnDisable()
        {
            s_All.Remove(this);
            s_ByIndex.Drop(Index, this);
            m_Watch?.Stop();
        }

        Level.KeyWatch m_Watch;

        void Look()
        {
            if (Index < 0) return;
            (m_Watch ??= new Level.KeyWatch(this, Follow)).Set(OpenKeys.Safe(Index));
            Follow();
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock m_Block;
        int m_Shown = int.MinValue;

        public void ShowEntry(int typed, bool wrong)
        {
            int state = Opened ? -1 : wrong ? -2 : typed;
            if (Lamp == null || state == m_Shown) return;
            m_Shown = state;
            var c = state == -1 ? UI.UiPalette.Exit : state == -2 ? UI.UiPalette.Danger : state > 0 ? UI.UiPalette.Caution : UI.UiPalette.Stamp;
            m_Block ??= new MaterialPropertyBlock();
            Lamp.GetPropertyBlock(m_Block);
            m_Block.SetColor(BaseColorId, c);
            m_Block.SetColor(EmissionId, c * 2f);
            Lamp.SetPropertyBlock(m_Block);
        }

        void Follow()
        {
            if (Opened) ShowEntry(0, false);
        }
    }
}
