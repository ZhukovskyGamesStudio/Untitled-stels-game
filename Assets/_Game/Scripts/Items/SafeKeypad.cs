using Stealth.Level;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Items
{
    /// <summary>
    /// The keypad on a code safe's door (prefab Props/Safe, hidden on a safe with a dial): ten symbol keys and enter
    /// (<see cref="SafeKey"/>), a little screen over them. It only shows the server's entry (<see cref="World"/>,
    /// <see cref="CodeEntry"/>): the symbols typed on the screen and as amber lamps over it, a click and the key's ring
    /// flashing at each press, a clank and red lamps at a wrong try (the entry is wiped), the lock's sound once it opens.
    /// </summary>
    public class SafeKeypad : MonoBehaviour
    {
        [Tooltip("The keys by id: 0 … 9 the symbols, 10 enter.")]
        [SerializeField] internal SafeKey[] Keys;
        [Tooltip("The symbol printed on each symbol key, by key id.")]
        [SerializeField] internal Text[] Glyphs;
        [Tooltip("The little screen over the keys: what has been typed.")]
        [SerializeField] internal Text Screen;

        /// <summary>How long a pressed key's ring and a wrong try's red stay lit, seconds.</summary>
        const float FlashTime = 0.25f, WrongTime = 0.8f;

        ICodePad m_Safe;
        CodeEntry m_Seen;
        bool m_Started, m_WasOpen;
        float m_WrongUntil = -1f;
        readonly float[] m_LitUntil = new float[CodeLock.Symbols + 1];
        string m_Shown;

        /// <summary>The safe has a code: its keys take their indices and their symbols (<see cref="SafeBox.SetCode"/>).</summary>
        public void Setup(ICodePad safe)
        {
            m_Safe = safe;
            m_Started = false;
            if (Keys != null)
                foreach (var k in Keys)
                {
                    if (k == null) continue;
                    k.Pad = safe;
                    k.Configure(CodeLock.KeyIndex(safe.Index, k.Key));
                    if (k.Lamp != null) k.Lamp.enabled = false;
                }
            if (Glyphs != null)
                for (int i = 0; i < Glyphs.Length; i++)
                    if (Glyphs[i] != null) Glyphs[i].text = CodeLock.Glyph(safe.Alphabet, i).ToString();
            m_Shown = null;
            Listen();
        }

        KeyWatch m_Opened, m_Typed;
        WhileMoving m_Lit;

        void OnEnable() => Listen();

        void OnDisable()
        {
            m_Opened?.Stop();
            m_Typed?.Stop();
            m_Lit?.Stop();
        }

        /// <summary>It hears of its own safe from here: something typed on it, its lock opened.</summary>
        void Listen()
        {
            if (m_Safe == null || m_Safe.Index < 0) return;
            (m_Opened ??= new KeyWatch(this, Follow)).Set(OpenKeys.Safe(m_Safe.Index));
            (m_Typed ??= new KeyWatch(this, Follow, World.EntryChanged)).Set(m_Safe.Index);
            Follow();
        }

        /// <summary>What has been typed and whether it is open: the sound of what changed since the last time (not the first), then how it looks.</summary>
        void Follow()
        {
            var e = World.State.SafeEntry(m_Safe.Index);
            bool open = m_Safe.Opened;
            var at = transform.position;
            if (m_Started)
            {
                if (e.Fails != m_Seen.Fails)
                {
                    m_WrongUntil = Time.time + WrongTime;
                    Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Clank : null, at, 0.9f, Audio.Sfx.Group.Items);
                    Flash(CodeLock.Enter);
                }
                else if (e.Count > m_Seen.Count)
                {
                    Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.TerminalKey : null, at, 0.6f, Audio.Sfx.Group.Items);
                    Flash(e.Key(e.Count - 1));
                }
                if (open && !m_WasOpen)
                {
                    Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Unlock : null, at, 1f, Audio.Sfx.Group.Items);
                    Flash(CodeLock.Enter);
                }
            }
            m_Started = true;
            m_Seen = e;
            m_WasOpen = open;
            if (Light()) (m_Lit ??= new WhileMoving(this, Light)).Wake(); // (until the last of its flashes is out)
        }

        /// <summary>Its lamps, rings and screen as they are now; false once nothing on it flashes any more.</summary>
        bool Light()
        {
            var e = m_Seen;
            bool open = m_WasOpen;
            bool wrong = Time.time < m_WrongUntil, flashes = wrong;
            // the lamps over the keypad: amber for each symbol typed, red at a wrong try (the safe's own green once open)
            if (!open) m_Safe.ShowEntry(e.Count, wrong);
            ShowScreen(open ? "" : wrong ? "- - -" : CodeLock.Shown(m_Safe.Alphabet, e), wrong);
            if (Keys == null) return flashes;
            foreach (var k in Keys)
                if (k != null && k.Lamp != null && k.Key >= 0 && k.Key < m_LitUntil.Length)
                {
                    bool lit = Time.time < m_LitUntil[k.Key];
                    if (k.Lamp.enabled != lit) k.Lamp.enabled = lit;
                    flashes |= lit;
                }
            return flashes;
        }

        void Flash(int key)
        {
            if (key >= 0 && key < m_LitUntil.Length) m_LitUntil[key] = Time.time + FlashTime;
        }

        void ShowScreen(string text, bool wrong)
        {
            if (Screen == null || text == m_Shown) return;
            m_Shown = text;
            Screen.text = text;
            Screen.color = wrong ? UI.UiPalette.Danger : UI.UiPalette.Caution;
        }
    }
}
