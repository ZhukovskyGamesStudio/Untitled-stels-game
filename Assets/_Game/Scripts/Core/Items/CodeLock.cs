namespace Stealth.Items
{
    /// <summary>The keys of a code safe's keypad: digits 1 2 3 … 9 0 or letters A … J (append only: the byte travels).</summary>
    public enum CodeAlphabet : byte { Digits, Letters }

    /// <summary>
    /// What has been typed on a code safe's keypad so far (the server's, replicated): up to <see cref="CodeLock.Length"/>
    /// keys and a count of wrong tries (mod 4) — every peer sees a new wrong try as a change of it.
    /// </summary>
    public struct CodeEntry : System.IEquatable<CodeEntry>
    {
        /// <summary>Keys typed, 0 … <see cref="CodeLock.Length"/>.</summary>
        public int Count;
        /// <summary>The keys typed, 4 bits each, the first in the lowest bits.</summary>
        public int Keys;
        /// <summary>Wrong tries so far, mod 4.</summary>
        public int Fails;

        /// <summary>The i-th key typed (0-based).</summary>
        public int Key(int i) => (Keys >> (4 * i)) & 0xF;

        public bool Equals(CodeEntry o) => Count == o.Count && Keys == o.Keys && Fails == o.Fails;
        public override bool Equals(object obj) => obj is CodeEntry o && Equals(o);
        public override int GetHashCode() => CodeLock.Pack(this);
    }

    /// <summary>
    /// The rules of a code safe (pure, unit tested): its keypad has ten symbol keys and an enter key; three symbols and
    /// enter open it if they are its code, else the entry is wiped (a wrong try). A fourth symbol is not taken. The code is
    /// three keys (a digit safe — three digits, a letter safe — three letters), written on a note somewhere in the house.
    /// </summary>
    public static class CodeLock
    {
        /// <summary>Symbols in a code.</summary>
        public const int Length = 3;
        /// <summary>Symbol keys on the keypad (key ids 0 … 9).</summary>
        public const int Symbols = 10;
        /// <summary>The enter key's id.</summary>
        public const int Enter = Symbols;
        /// <summary>Key ids a safe takes in <see cref="KeyIndex"/> (room for more keys).</summary>
        public const int KeySlots = 16;

        const string DigitGlyphs = "1234567890", LetterGlyphs = "ABCDEFGHIJ";

        /// <summary>What a press did.</summary>
        public enum Result { Typed, Ignored, Wrong, Opened }

        /// <summary>The symbol on a key (key 0 is «1», key 9 is «0»; letters A … J); the enter key has none.</summary>
        public static char Glyph(CodeAlphabet alphabet, int key) =>
            key < 0 || key >= Symbols ? ' ' : (alphabet == CodeAlphabet.Letters ? LetterGlyphs : DigitGlyphs)[key];

        /// <summary>A new code: three keys drawn from <paramref name="rng"/>, as a number k0·100 + k1·10 + k2.</summary>
        public static int RandomCode(System.Random rng)
        {
            int code = 0;
            for (int i = 0; i < Length; i++) code = code * Symbols + rng.Next(Symbols);
            return code;
        }

        /// <summary>The i-th key of a code (0-based, from the left).</summary>
        public static int KeyOfCode(int code, int i)
        {
            for (int k = Length - 1; k > i; k--) code /= Symbols;
            return ((code % Symbols) + Symbols) % Symbols;
        }

        /// <summary>The code as written on its note («471», «CHB»).</summary>
        public static string Text(CodeAlphabet alphabet, int code)
        {
            var s = new char[Length];
            for (int i = 0; i < Length; i++) s[i] = Glyph(alphabet, KeyOfCode(code, i));
            return new string(s);
        }

        /// <summary>The keypad's little screen: the symbols typed and a dash for each still to come («4 7 _»).</summary>
        public static string Shown(CodeAlphabet alphabet, CodeEntry e)
        {
            var s = new System.Text.StringBuilder(Length * 2);
            for (int i = 0; i < Length; i++)
            {
                if (i > 0) s.Append(' ');
                s.Append(i < e.Count ? Glyph(alphabet, e.Key(i)) : '_');
            }
            return s.ToString();
        }

        /// <summary>
        /// A key pressed on a safe whose code is <paramref name="code"/>: a symbol is typed while there is room for it;
        /// enter opens it if the three typed are the code, otherwise wipes the entry and counts a wrong try (enter with
        /// fewer than three typed is wrong too). Opening wipes the entry as well.
        /// </summary>
        public static Result Press(ref CodeEntry e, int key, int code)
        {
            if (key >= 0 && key < Symbols)
            {
                if (e.Count >= Length) return Result.Ignored;
                e.Keys = (e.Keys & ~(0xF << (4 * e.Count))) | (key << (4 * e.Count));
                e.Count++;
                return Result.Typed;
            }
            if (key != Enter) return Result.Ignored;
            bool right = e.Count == Length;
            for (int i = 0; right && i < Length; i++) right = e.Key(i) == KeyOfCode(code, i);
            e.Count = 0;
            e.Keys = 0;
            if (right) return Result.Opened;
            e.Fails = (e.Fails + 1) & 3;
            return Result.Wrong;
        }

        /// <summary>An entry in 16 bits: the count (2), the keys (12), the wrong tries (2).</summary>
        public static int Pack(CodeEntry e) => (e.Count & 3) | ((e.Keys & 0xFFF) << 2) | ((e.Fails & 3) << 14);

        public static CodeEntry Unpack(int packed) => new() { Count = packed & 3, Keys = (packed >> 2) & 0xFFF, Fails = (packed >> 14) & 3 };

        /// <summary>A safe's entry for the wire: its index in the house's props in the high 16 bits, the entry in the low.</summary>
        public static int Wire(int safe, CodeEntry e) => (int)(((uint)safe << 16) | (uint)Pack(e));

        public static (int safe, CodeEntry entry) FromWire(int wire) => ((int)((uint)wire >> 16), Unpack(wire & 0xFFFF));

        /// <summary>A key of a safe as a use's index (<c>UseKind.SafeKey</c>): the safe's prop index and the key id.</summary>
        public static int KeyIndex(int safe, int key) => safe * KeySlots + key;

        public static (int safe, int key) OfKeyIndex(int index) => index < 0 ? (-1, -1) : (index / KeySlots, index % KeySlots);
    }
}
