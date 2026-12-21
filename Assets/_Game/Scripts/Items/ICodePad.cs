using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// What a keypad (<see cref="SafeKeypad"/>) types into: a code safe (<see cref="SafeBox"/>) or one of the locks on the
    /// conspiracy theorist's hatch (<see cref="HatchLock"/>). Its index names its entry and its keys (<see cref="CodeLock.KeyIndex"/>).
    /// </summary>
    public interface ICodePad
    {
        int Index { get; }
        bool HasCode { get; }
        CodeAlphabet Alphabet { get; }
        int Code { get; }
        bool Opened { get; }
        /// <summary>This many symbols typed (−2: a wrong try), shown on whatever lamps it has until the next call.</summary>
        void ShowEntry(int typed, bool wrong);
        /// <summary>What the hands reach for (its own body does not stand between them and its keys).</summary>
        Transform Root { get; }
    }
}
