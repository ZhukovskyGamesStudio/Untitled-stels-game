using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A lock panel of the vault, on a wall next to it (<see cref="LevelLayout.VaultConsoles"/>; its index is the
    /// <see cref="VaultGame"/>): E starts on it — no screen, everything on its own face (<see cref="PlayerController.AtConsole"/>,
    /// the dial is the safe's minigame): the dial's knob turns, the switch lock's toggles flip and its lamps light, the
    /// sequence lock's keys play and take presses, LEDs count the numbers found and the steps repeated, a wrong press
    /// flashes it red. What it shows comes from the player at it (<see cref="PlayerController.ConsolePacked"/>, the same on
    /// every peer); left alone it keeps the last of it. Solved, it reports to the server (<see cref="Game.GameManager.UseServer"/>).
    /// Its lamp over the face glows red until solved, then green; all three — the vault's door opens.
    /// </summary>
    public class VaultConsole : Interactable
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [Tooltip("The panel's screen: red while locked, green once solved.")]
        [SerializeField] internal Renderer Screen;
        [Tooltip("Pictures on the status strip: a shut padlock (red) until solved, an open one (green) after.")]
        [SerializeField] internal Texture2D LockedPicture, OpenPicture;
        [Tooltip("The panel's face per minigame (Dial, Switches, Sequence): only its own shows.")]
        [SerializeField] internal GameObject[] Faces;

        [Header("On the face (AssetBuilder.BuildVaultConsole: parts of the models)")]
        [Tooltip("The dial lock's knob: turns about its +Z (out of the wall).")]
        [SerializeField] internal Transform Knob;
        [Tooltip("A row of LEDs under the face: the dial's numbers found, the sequence's steps repeated.")]
        [SerializeField] internal Renderer[] Leds;
        [Tooltip("The switch lock's levers, left to right as the player sees them: each pivots about its X at its base.")]
        [SerializeField] internal Transform[] Toggles;
        [Tooltip("The lamp over each toggle, the same order.")]
        [SerializeField] internal Renderer[] ToggleLamps;
        [Tooltip("The sequence lock's keypad: 9 keys by rows from the top left as the player sees it (VaultConsoleRules.SequenceKeys).")]
        [SerializeField] internal Renderer[] Keys;

        public override UseKind Kind => UseKind.VaultConsole;
        public override float Reach => 2.0f;
        public override Vector3 Point => transform.position + transform.forward * 0.08f;
        public override float AimRadius => 0.4f;
        public VaultGame Game => (VaultGame)Mathf.Clamp(Index, 0, 2);
        public bool Solved => Index >= 0 && World.IsOpened(OpenKeys.Console(Index));

        /// <summary>Where the dial's knob is (the eyes go there).</summary>
        public Vector3 KnobPoint => Knob != null ? Knob.position : Point;
        /// <summary>The knob's half width, metres (Tools/Blender/vault_console.py).</summary>
        internal const float KnobRadius = 0.1f;
        /// <summary>Where the hands work on it: its knob, or the middle of its face.</summary>
        internal Vector3 WorkedAt => Game == VaultGame.Dial ? KnobPoint : Point;

        /// <summary>
        /// Where a fingertip goes on a toggle (on the tip of its lever, from above and before) or a key (on its face) — the
        /// <paramref name="element"/> under the pointer, <see cref="VaultConsoleRules.Face.Hover"/>; false: there is none.
        /// </summary>
        internal bool FingerOn(int element, out Vector3 at, out Vector3 outward)
        {
            (at, outward) = (default, transform.forward);
            if (Game == VaultGame.Switches)
            {
                if (element < 0 || element >= SwitchCount || Toggles[element] == null) return false;
                at = Toggles[element].TransformPoint(s_LeverRest * LeverLong);
                outward = (transform.forward + Vector3.up).normalized;
                return true;
            }
            if (Game != VaultGame.Sequence || Keys == null || element < 0 || element >= Keys.Length || Keys[element] == null) return false;
            at = Keys[element].bounds.center + transform.forward * KeyHalf;
            return true;
        }

        /// <summary>A toggle's lever at rest, in its pivot's space (out of the face and a little up, as the asset builder stands it), and its length; a key's half depth, metres.</summary>
        static readonly Vector3 s_LeverRest = new(0f, Mathf.Sin(25f * Mathf.Deg2Rad), Mathf.Cos(25f * Mathf.Deg2Rad));
        const float LeverLong = 0.1f, KeyHalf = 0.012f;

        /// <summary>The dial's turn as the panel shows it (0..1).</summary>
        public float ShownTurn => m_Turn;
        /// <summary>The switch lock's lamps as the panel shows them (a bit each).</summary>
        public int ShownLit => m_Face.Lit;
        /// <summary>The switch lock's size on this panel (its toggles: <see cref="VaultConsoleRules.SwitchCount"/>).</summary>
        public int SwitchCount => VaultConsoleRules.SwitchCount(Tuning.Items.Objectives.Switches, Toggles != null ? Toggles.Length : 0);
        /// <summary>The sequence lock's lamps on this panel's keypad.</summary>
        public static int SequenceLamps => VaultConsoleRules.SequenceLamps(Tuning.Items.Objectives.SequenceLamps);

        /// <summary>The seed of panel <paramref name="index"/>'s lock in the house standing now (every peer, the same).</summary>
        public static int SeedOf(int index) => LevelRandom.Mix(ActiveLevel.Layout != null ? ActiveLevel.Layout.Seed : 0, Salt.VaultConsoleCode, index);

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor"),
            BaseMapId = Shader.PropertyToID("_BaseMap"), EmissionMapId = Shader.PropertyToID("_EmissionMap");
        static readonly Color Locked = new(1f, 0.15f, 0.08f), Open = new(0.2f, 1f, 0.35f);
        // the face's glows: a lamp off, lit, a step done, a wrong press; a key of the keypad that plays no part
        static readonly Color LampOff = new(0.08f, 0.07f, 0.05f), LampLit = new(1f, 0.78f, 0.25f), KeyIdle = new(0.25f, 0.3f, 0.38f),
            KeyLit = new(0.55f, 0.85f, 1f), KeyDark = new(0.03f, 0.03f, 0.04f), Red = new(1f, 0.12f, 0.06f);
        MaterialPropertyBlock m_Block;
        int m_Shown = -1;

        VaultConsoleRules.Face m_Face;
        bool m_FaceKnown, m_EventSeen;
        int m_LastSerial = -1;
        float m_Turn, m_WrongAt = -10f;
        readonly float[] m_PressedAt = new float[VaultConsoleRules.Keys];
        Quaternion m_KnobRest = Quaternion.identity;
        Quaternion[] m_ToggleRest;
        Vector3[] m_KeyRest;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = !Solved;
            return available ? Loc.T("use.vault_console") : null;
        }

        void Awake()
        {
            for (int i = 0; i < m_PressedAt.Length; i++) m_PressedAt[i] = -10f;
            if (Knob != null) m_KnobRest = Knob.localRotation;
            if (Toggles != null)
            {
                m_ToggleRest = new Quaternion[Toggles.Length];
                for (int i = 0; i < Toggles.Length; i++) m_ToggleRest[i] = Toggles[i] != null ? Toggles[i].localRotation : Quaternion.identity;
            }
            if (Keys != null)
            {
                m_KeyRest = new Vector3[Keys.Length];
                for (int i = 0; i < Keys.Length; i++) m_KeyRest[i] = Keys[i] != null ? Keys[i].transform.localPosition : Vector3.zero;
            }
        }

        /// <summary>Where the pointer can rest, as the player sees the face (metres, x right, y up): the toggles in use, or the keys of the sequence's lamps.</summary>
        public void Spots(List<Vector2> into)
        {
            into.Clear();
            if (Game == VaultGame.Switches && Toggles != null)
            {
                for (int i = 0; i < Mathf.Min(SwitchCount, Toggles.Length); i++)
                    if (Toggles[i] != null) into.Add(Seen(Toggles[i].position));
            }
            else if (Game == VaultGame.Sequence && Keys != null)
                foreach (int k in VaultConsoleRules.SequenceKeys(SequenceLamps))
                    if (k < Keys.Length && Keys[k] != null) into.Add(Seen(Keys[k].bounds.center));
        }

        /// <summary>A point on the face as the player sees it (they look along −Z of the panel: its −X is their right).</summary>
        Vector2 Seen(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            return new Vector2(-local.x, local.y);
        }

        KeyWatch m_Watch;
        WhileMoving m_Worked;

        protected override void OnEnable()
        {
            base.OnEnable();
            Look();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_Watch?.Stop();
            m_Worked?.Stop();
        }

        protected override void OnConfigured()
        {
            if (Faces != null)
                for (int i = 0; i < Faces.Length; i++)
                    if (Faces[i] != null && Faces[i].activeSelf != (i == (int)Game)) Faces[i].SetActive(i == (int)Game);
            Look();
        }

        void Look()
        {
            if (Index < 0) return;
            (m_Watch ??= new KeyWatch(this, Follow)).Set(OpenKeys.Console(Index));
            Follow();
        }

        /// <summary>Solved or not, as the house's state has it (told when it changes).</summary>
        void Follow()
        {
            ShowSolved();
            Wake();
        }

        /// <summary>Its face is shown from the next frame on, until the player at it has left and its parts are at rest.</summary>
        void Wake() => (m_Worked ??= new WhileMoving(this, ShowFace)).Wake();

        /// <summary>Somebody came to panel <paramref name="index"/>, does something at it or leaves it (<see cref="PlayerController.ConsolePacked"/>).</summary>
        internal static void Touched(int index)
        {
            if (index >= 0 && Find(UseKind.VaultConsole, index) is VaultConsole console) console.Wake();
        }

        void ShowSolved()
        {
            int state = Solved ? 1 : 0;
            if (state == m_Shown || Screen == null) return;
            if (m_Shown == 0 && state == 1)
            {
                // solved just now (not on the first look at a house already played): its latch — and, if it was the last
                // one, the vault's bolts drawn at the door
                var bank = Audio.Sfx.Bank;
                Audio.Sfx.At(bank == null ? null : bank.ConsoleSolved, Point, 1f, Audio.Sfx.Group.Items);
                var door = AutoDoor.VaultDoor;
                if (door != null && ActiveLevel.Layout != null && World.State.VaultSolved >= ActiveLevel.Layout.VaultConsoles.Count)
                    Audio.Sfx.At(bank == null ? null : bank.VaultUnlocked, door.transform.position + Vector3.up * 1.2f, 1f, Audio.Sfx.Group.Items);
            }
            m_Shown = state;
            m_Block ??= new MaterialPropertyBlock();
            var c = state == 1 ? Open : Locked;
            Screen.GetPropertyBlock(m_Block);
            var picture = state == 1 ? OpenPicture : LockedPicture;
            if (picture != null)
            {
                m_Block.SetTexture(BaseMapId, picture);
                m_Block.SetTexture(EmissionMapId, picture);
            }
            m_Block.SetColor(BaseColorId, c);
            m_Block.SetColor(EmissionId, c * 2.2f);
            Screen.SetPropertyBlock(m_Block);
        }

        /// <summary>How long after the player has left the last of its parts still moves (the knob eases to where it was turned), seconds.</summary>
        const float RestTime = 2f;
        float m_RestAt = -1f;

        /// <summary>
        /// The face as the player at the panel shows it (anyone's, from the wire), or as it was left; solved — every lamp
        /// green. Each peer moves the knob, the toggles and the keys itself, and hears a teammate's presses. False once
        /// nobody is at it and all of it is at rest.
        /// </summary>
        bool ShowFace()
        {
            if (Index < 0) return false;
            bool dial = Game == VaultGame.Dial;
            PlayerController at = null;
            foreach (var p in PlayerController.All)
                if (p != null && p.ConsoleIndex == Index) { at = p; break; }
            float now = Time.time;
            // (its knob, toggles and keys move while somebody works at it, and come to rest right after)
            if (at != null) m_RestAt = now + RestTime;
            if (now < m_RestAt) ShadowRests.StirParts(this);
            if (at != null)
            {
                var face = VaultConsoleRules.Unpack(at.ConsolePacked, dial);
                if (m_EventSeen && face.Serial != m_LastSerial) Happened(face.Event, at == LocalPlayer, now);
                m_LastSerial = face.Serial;
                m_EventSeen = true;
                m_Face = face;
                m_FaceKnown = true;
            }
            else
            {
                m_EventSeen = false; // (the next player's count starts anew)
                m_Face.Hover = VaultConsoleRules.None;
                if (!m_FaceKnown && ActiveLevel.Layout != null)
                {
                    // nobody has touched it yet: the switch lock as it was scrambled (the same on every peer)
                    m_FaceKnown = true;
                    if (Game == VaultGame.Switches) m_Face.Lit = new Items.SwitchPuzzle(SeedOf(Index), Tuning.Items.Objectives, SwitchCount).Mask;
                }
            }
            m_Block ??= new MaterialPropertyBlock();
            bool solved = Solved, wrong = now - m_WrongAt < 0.45f;
            switch (Game)
            {
                case VaultGame.Dial:
                {
                    if (Knob != null)
                    {
                        float d = Mathf.Repeat(m_Face.Turn - m_Turn + 0.5f, 1f) - 0.5f;
                        m_Turn = Mathf.Repeat(m_Turn + d * Mathf.Min(1f, Time.deltaTime * 20f), 1f);
                        Knob.localRotation = m_KnobRest * Quaternion.AngleAxis(-m_Turn * 360f, Vector3.forward);
                    }
                    int digits = Mathf.Max(1, Tuning.Items.Objectives.DialDigits);
                    ShowLeds(digits, solved ? digits : m_Face.Done, wrong);
                    break;
                }
                case VaultGame.Switches:
                    for (int i = 0; Toggles != null && i < Toggles.Length; i++)
                    {
                        bool used = i < SwitchCount;
                        if (Toggles[i] != null)
                        {
                            if (Toggles[i].gameObject.activeSelf != used) Toggles[i].gameObject.SetActive(used);
                            // pressed: the lever snaps down and springs back; under the pointer it stands a little proud
                            float t = (now - m_PressedAt[Mathf.Min(i, m_PressedAt.Length - 1)]) / 0.3f;
                            float swing = t is >= 0f and < 1f ? Mathf.Sin(t * Mathf.PI) * 55f : 0f;
                            Toggles[i].localRotation = m_ToggleRest[i] * Quaternion.Euler(swing, 0f, 0f);
                            Toggles[i].localScale = Vector3.one * (m_Face.Hover == i && !solved ? 1.18f : 1f);
                        }
                        if (ToggleLamps == null || i >= ToggleLamps.Length || ToggleLamps[i] == null) continue;
                        if (ToggleLamps[i].gameObject.activeSelf != used) ToggleLamps[i].gameObject.SetActive(used);
                        bool lit = (m_Face.Lit & (1 << i)) != 0;
                        Glow(ToggleLamps[i], solved ? Open : wrong ? Red : lit ? LampLit : LampOff, solved || lit ? 2.4f : 0.3f);
                    }
                    break;
                default:
                {
                    var keys = VaultConsoleRules.SequenceKeys(SequenceLamps);
                    for (int k = 0; Keys != null && k < Keys.Length; k++)
                    {
                        if (Keys[k] == null) continue;
                        bool part = false;
                        foreach (int key in keys) if (key == k) part = true;
                        bool lit = (m_Face.Lit & (1 << k)) != 0, hover = m_Face.Hover == k && !solved;
                        var c = solved ? (part ? Open : KeyDark) : wrong && part ? Red : !part ? KeyDark : lit ? KeyLit : KeyIdle;
                        Glow(Keys[k], c, lit || solved || wrong ? 2.6f : hover ? 1.4f : 0.6f);
                        float t = (now - m_PressedAt[k]) / 0.18f;
                        float press = t is >= 0f and < 1f ? Mathf.Sin(t * Mathf.PI) * 0.005f : 0f;
                        if (m_KeyRest != null && k < m_KeyRest.Length && Keys[k].transform.parent != null)
                            Keys[k].transform.localPosition = m_KeyRest[k] + Keys[k].transform.parent.InverseTransformDirection(transform.forward) * ((hover ? 0.002f : 0f) - press);
                    }
                    int length = Mathf.Max(2, Tuning.Items.Objectives.SequenceLength);
                    ShowLeds(length, solved ? length : m_Face.Done, wrong);
                    break;
                }
            }
            return now < m_RestAt || !m_FaceKnown;
        }

        /// <summary>The row of LEDs: <paramref name="count"/> of them in use, <paramref name="on"/> lit green, red all at once on a wrong press.</summary>
        void ShowLeds(int count, int on, bool wrong)
        {
            for (int i = 0; Leds != null && i < Leds.Length; i++)
            {
                if (Leds[i] == null) continue;
                bool used = i < count;
                if (Leds[i].gameObject.activeSelf != used) Leds[i].gameObject.SetActive(used);
                if (!used) continue;
                bool lit = i < on;
                Glow(Leds[i], wrong ? Red : lit ? Open : LampOff, wrong || lit ? 2.2f : 0.3f);
            }
        }

        void Glow(Renderer r, Color c, float glow)
        {
            r.GetPropertyBlock(m_Block);
            m_Block.SetColor(BaseColorId, c);
            m_Block.SetColor(EmissionId, c * glow);
            r.SetPropertyBlock(m_Block);
        }

        /// <summary>Something happened on the face (a press, a wrong one, a number found): the toggle or key moves; a teammate's is heard here too.</summary>
        void Happened(int evt, bool mine, float now)
        {
            if (evt == VaultConsoleRules.Wrong) m_WrongAt = now;
            else if (evt is >= 0 and < VaultConsoleRules.Keys) m_PressedAt[evt] = now;
            if (mine) return; // (the player at it heard it already)
            var bank = Audio.Sfx.Bank;
            var clip = bank == null ? null : evt == VaultConsoleRules.Wrong ? bank.Clank : evt == VaultConsoleRules.Found ? bank.Latch : bank.TerminalKey;
            Audio.Sfx.At(clip, Point, evt == VaultConsoleRules.Wrong ? 1f : 0.8f, Audio.Sfx.Group.Items);
        }
    }
}
