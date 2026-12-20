using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// A safe on the level (prefab Props/Safe, Tools/Blender/safe.py): it is cracked at its own dial (<see cref="SafeLock"/>)
    /// — the knob with its line turns on the door, everyone sees it turn (the player at it reports where:
    /// <see cref="TurnDial"/>) — then its door unlocks (<see cref="Storage.Locked"/>) and the valuables lie inside. Its lamp is
    /// red while locked and green once open. The server keeps the opened safes (<see cref="World"/>); every peer only shows them.
    /// A code safe (<see cref="SetCode"/>, <see cref="LevelLayout.CodeSafes"/>) has a keypad on its door instead of the dial
    /// (<see cref="SafeKeypad"/>): its code is typed there, key by key, nobody listens to a dial.
    /// </summary>
    public class SafeBox : MonoBehaviour, IReachTarget, ICodePad
    {
        static readonly List<SafeBox> s_All = new();
        public static readonly Registry<SafeBox> All = new(s_All);

        /// <summary>The safe with this index in the house, or null (none, or a negative index).</summary>
        public static SafeBox ByIndex(int index)
        {
            if (index < 0) return null;
            foreach (var x in s_All)
                if (x != null && x.Index == index) return x;
            return null;
        }

        /// <summary>Stand this close to start cracking.</summary>
        public const float Reach = 1.8f;

        [Tooltip("The glowing keypad: red locked, green open.")]
        [SerializeField] internal Renderer Keypad;
        [Tooltip("A small lamp per number of the code, left to right: lit for each number the player at the dial has found, all green once open.")]
        [SerializeField] internal Renderer[] Digits;
        [Tooltip("The keypad that takes the dial's place on a code safe (hidden on a safe with a dial).")]
        [SerializeField] internal SafeKeypad CodePad;


        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color LockedColor = new(1f, 0.15f, 0.1f), OpenColor = new(0.25f, 1f, 0.4f);

        /// <summary>Index in <see cref="LevelLayout.Props"/>: the same on every peer, names the safe in requests.</summary>
        public int Index { get; private set; } = -1;
        public bool Opened => Index >= 0 && World.IsOpened(OpenKeys.Safe(Index));
        /// <summary>Seed of the combination (from the house seed and the index: the same on every peer).</summary>
        public int Seed { get; private set; }
        /// <summary>A code safe: opened by its code on the keypad (<see cref="Code"/>), not by the dial.</summary>
        public bool HasCode { get; private set; }
        /// <summary>A code safe's keys: digits or letters.</summary>
        public CodeAlphabet Alphabet { get; private set; }
        /// <summary>A code safe's code (<see cref="CodeLock"/>; the same on every peer, from the house's layout).</summary>
        public int Code { get; private set; }

        MaterialPropertyBlock m_Block;
        int m_Shown = -1;

        KeyWatch m_Watch;
        WhileMoving m_Moving;

        void OnEnable()
        {
            s_All.Add(this);
            Look(); // (switched on again: whatever changed meanwhile)
        }

        void OnDisable()
        {
            s_All.Remove(this);
            m_Watch?.Stop();
            m_Moving?.Stop();
        }

        void Look()
        {
            if (Index < 0) return;
            (m_Watch ??= new KeyWatch(this, Follow)).Set(OpenKeys.Safe(Index));
            Follow();
        }

        /// <summary>Open or not, as the house's state has it: the keypad's lamp and the digits' (told when it changes).</summary>
        void Follow()
        {
            Show(Opened);
            ShowDigits(Opened ? -1 : HasCode ? m_Entry : Found);
        }

        public void Configure(int index, int houseSeed)
        {
            Index = index;
            Seed = LevelRandom.Mix(houseSeed, Salt.SafeCode, index);
            Look(); // (a property block now also keeps the keypad out of the merged furniture: it changes colour)
            BindDial();
        }

        /// <summary>
        /// It opens with a code (after <see cref="Configure"/>): the dial and its ticks go, the keypad shows in their place
        /// and its keys take this safe's index and symbols.
        /// </summary>
        public void SetCode(CodeAlphabet alphabet, int code)
        {
            HasCode = true;
            Alphabet = alphabet;
            Code = code;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("Dial") || r.name.StartsWith("AccentTicks")) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.name.Contains("Dial")) c.enabled = false;
            m_Dial.Clear();
            if (CodePad == null) return;
            CodePad.gameObject.SetActive(true);
            CodePad.Setup(this);
        }

        /// <summary>A frame at the dial: it turns on to where it is going, its lamps show the numbers found; false once it stands and nobody is at it.</summary>
        bool Step()
        {
            bool turns = PoseDial();
            bool worked = Time.frameCount - m_FoundAt <= 2;
            ShowDigits(Opened ? -1 : HasCode ? m_Entry : Found);
            return turns || worked;
        }

        void Wake() => (m_Moving ??= new WhileMoving(this, Step)).Wake();

        int m_Found, m_FoundAt = -10, m_Entry, m_DigitsShown = -3;

        /// <summary>The numbers found by the player at the dial now (nobody there: none).</summary>
        int Found => Time.frameCount - m_FoundAt <= 1 ? m_Found : 0;
        static readonly Color DigitOff = new(0.08f, 0.07f, 0.06f), DigitFound = new(1f, 0.72f, 0.2f);

        /// <summary>A player at the dial has found this many numbers (every frame while there; nobody — the lamps go dark).</summary>
        public void ShowFound(int found)
        {
            m_Found = found;
            m_FoundAt = Time.frameCount;
            Wake();
        }

        /// <summary>A code safe's keypad: this many symbols typed (the lamps light amber), or a wrong try (all red).</summary>
        public void ShowEntry(int typed, bool wrong)
        {
            m_Entry = wrong ? -2 : typed;
            Follow();
        }

        Transform ICodePad.Root => transform;

        /// <summary>The digit lamps: <paramref name="found"/> lit amber, the rest dark; −1 — all green (open), −2 — all red (a wrong code).</summary>
        void ShowDigits(int found)
        {
            if (found == m_DigitsShown || Digits == null || Digits.Length == 0) return;
            m_DigitsShown = found;
            m_Block ??= new MaterialPropertyBlock();
            for (int i = 0; i < Digits.Length; i++)
            {
                if (Digits[i] == null) continue;
                var c = found == -2 ? LockedColor : found < 0 ? OpenColor : i < found ? DigitFound : DigitOff;
                float glow = found < 0 || i < found ? 2f : 0f;
                Digits[i].GetPropertyBlock(m_Block);
                m_Block.SetColor(BaseColorId, c);
                m_Block.SetColor(EmissionId, c * glow);
                Digits[i].SetPropertyBlock(m_Block);
            }
        }

        // ------------------------------------------------------------------ the dial on the door

        /// <summary>The dial's parts (the knob, its line: every part named …Dial…), each as it sits at number 0.</summary>
        readonly List<(Transform t, Vector3 pos, Quaternion rot)> m_Dial = new();
        Transform m_DialParent;
        Vector3 m_Pivot, m_Axis;    // in the dial parent's space: the knob's middle, its axis out of the door
        float m_DialRadius = 0.07f;
        float m_DialShown, m_DialTarget;    // the dial's turn now and where it is going, 0..1 (a whole turn)
        float m_PosedAt = -1f;

        /// <summary>Where the dial stands as shown here, a share of a whole turn (0..1; number = this × the dial's size).</summary>
        public float ShownTurn => m_DialShown;

        /// <summary>A player at the dial: it turns to here (a share of a whole turn), smoothly on every peer.</summary>
        public void TurnDial(float turn)
        {
            m_DialTarget = Mathf.Repeat(turn, 1f);
            if (m_DialTarget != m_DialShown) Wake();
        }

        /// <summary>The middle of the knob's face (world): where the hand grips it, what the eyes look at.</summary>
        public Vector3 KnobPoint => m_DialParent != null ? m_DialParent.TransformPoint(m_Pivot) + Outward * 0.035f : transform.position + Vector3.up * 0.64f + transform.forward * 0.45f;
        /// <summary>The dial's axis out of the door (world).</summary>
        public Vector3 Outward => m_DialParent != null ? m_DialParent.TransformDirection(m_Axis).normalized : transform.forward;
        /// <summary>The knob's radius, metres.</summary>
        public float DialRadius => m_DialRadius;

        void BindDial()
        {
            m_Dial.Clear();
            bool any = false;
            var b = new Bounds();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.Contains("Dial")) continue;
                m_DialParent ??= r.transform.parent;
                m_Dial.Add((r.transform, r.transform.localPosition, r.transform.localRotation));
                if (!r.name.StartsWith("Body")) continue; // (the knob, not its line, gives the middle)
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (m_DialParent == null || !any) return;
            m_Pivot = m_DialParent.InverseTransformPoint(b.center);
            m_Axis = m_DialParent.InverseTransformDirection(transform.forward);
            m_DialRadius = Mathf.Max(b.extents.x, b.extents.y);
            m_DialShown = m_DialTarget = 0f;
            m_PosedAt = -1f;
        }

        /// <summary>The dial a frame nearer to its target; false — it stands there.</summary>
        bool PoseDial()
        {
            if (m_Dial.Count == 0) return false;
            float was = m_DialShown;
            // the shorter way round, quickly (a remote player's turns come a tick at a time)
            float d = Mathf.Repeat(m_DialTarget - m_DialShown + 0.5f, 1f) - 0.5f;
            m_DialShown = Mathf.Repeat(m_DialShown + d * Mathf.Min(1f, Time.deltaTime * 20f), 1f);
            if (Mathf.Abs(d) < 1e-4f) m_DialShown = m_DialTarget;
            if (m_PosedAt >= 0f && Mathf.Approximately(was, m_DialShown)) return m_DialShown != m_DialTarget;
            m_PosedAt = Time.time;
            // clockwise seen from the front: about the axis pointing out of the door, a turn the other way round
            var turn = Quaternion.AngleAxis(-m_DialShown * 360f, m_Axis);
            foreach (var (t, pos, rot) in m_Dial)
                if (t != null) t.SetLocalPositionAndRotation(m_Pivot + turn * (pos - m_Pivot), turn * rot);
            return true;
        }

        /// <summary>The safe with this index in the house's props, or null.</summary>
        public static SafeBox Find(int index)
        {
            if (index < 0) return null;
            foreach (var s in All) if (s.Index == index) return s;
            return null;
        }

        void Show(bool open)
        {
            int state = open ? 1 : 0;
            if (state == m_Shown || Keypad == null) return;
            m_Shown = state;
            m_Block ??= new MaterialPropertyBlock();
            var c = open ? OpenColor : LockedColor;
            Keypad.GetPropertyBlock(m_Block);
            m_Block.SetColor(BaseColorId, c);
            m_Block.SetColor(EmissionId, c * 2f);
            Keypad.SetPropertyBlock(m_Block);
        }

        /// <summary>The closed safe a player can crack from here (same floor), or null.</summary>
        public static SafeBox ClosedNear(Vector3 player, Vector3 hands, float reach = Reach, Player.Aim? aim = null)
            => ReachSearch.Nearest(All, player, hands, reach, aim);

        bool IReachTarget.CanReach(Vector3 player) => Index >= 0 && !Opened && !HasCode; // (a code safe: its keys are pressed, SafeKey)
        (Vector3, Vector3, float) IReachTarget.AimSpan => (transform.position + Vector3.up * 0.15f, transform.position + Vector3.up * 0.9f, 0.45f);
        Vector3 IReachTarget.ReachPoint => transform.position + Vector3.up * ReachSearch.Middle;
        float IReachTarget.MaxReach => float.PositiveInfinity;
        Transform IReachTarget.ReachRoot => transform;
        Vector3? IReachTarget.HandsTo => transform.position + Vector3.up * 0.5f;

        /// <summary>The height of the safe's shelf and of its floor inside (Tools/Blender/safe.py), metres over its feet.</summary>
        public static readonly float[] Floors = { 0.13f, 0.565f };

        /// <summary>A thing this big (ItemCatalog.ModelSize) lies inside: its length across the inside, its height under the shelf.</summary>
        public static bool FitsInside(Vector3 size) => Mathf.Max(size.x, size.z) <= 0.62f && Mathf.Min(size.x, size.z) <= 0.5f && size.y <= 0.36f;

        /// <summary>Where the i-th valuable lies inside (it stays there, behind the door, till someone opens it): on the floor, then the shelf.</summary>
        public Vector3 LootSpot(int i)
        {
            // two a level, side by side (the model's +Z is the door: a little behind the middle)
            var local = new Vector3((i % 2 == 0 ? -1f : 1f) * 0.14f, Floors[i / 2 % Floors.Length] + 0.03f, -0.03f);
            return transform.TransformPoint(local);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
        }
    }
}
